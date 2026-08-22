using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using url_shortener.Data;
using url_shortener.DTOs;

namespace url_shortener.Tests;

public class ApiIntegrationTests : IClassFixture<WebApplicationFactory<Program>>, IDisposable
{
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;
    private readonly SqliteConnection _connection;

    public ApiIntegrationTests(WebApplicationFactory<Program> factory)
    {
        // Create and open the SQLite in-memory connection.
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        _factory = factory.WithWebHostBuilder(builder =>
        {
            // Inject test configuration values
            builder.ConfigureAppConfiguration((context, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["JwtSettings:Secret"] = "IniAdalahKunciRahasiaJwtYangSangatPanjangDanAman123!",
                    ["JwtSettings:Issuer"] = "UrlShortenerApi",
                    ["JwtSettings:Audience"] = "UrlShortenerUsers",
                    ["JwtSettings:ExpiryMinutes"] = "60"
                });
            });

            builder.ConfigureServices(services =>
            {
                // Remove existing AppDbContext registration
                var descriptor = services.SingleOrDefault(
                    d => d.ServiceType == typeof(DbContextOptions<AppDbContext>));
                if (descriptor != null)
                {
                    services.Remove(descriptor);
                }

                // Register DbContext using the active SqliteConnection
                services.AddDbContext<AppDbContext>(options =>
                {
                    options.UseSqlite(_connection);
                });
            });
        });

        // Ensure database schema is created
        using (var scope = _factory.Services.CreateScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            dbContext.Database.EnsureCreated();
        }

        _client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });
    }

    [Fact]
    public async Task Auth_RegisterAndLogin_Flow_Succeeds()
    {
        var registerRequest = new RegisterRequest
        {
            Email = $"test_{Guid.NewGuid()}@example.com",
            Password = "password123"
        };

        var registerResponse = await _client.PostAsJsonAsync("/api/auth/register", registerRequest);
        
        // Let's output response body if failure to make debugging easy
        if (registerResponse.StatusCode != HttpStatusCode.OK)
        {
            var errorBody = await registerResponse.Content.ReadAsStringAsync();
            Assert.Fail($"Registration failed with status {registerResponse.StatusCode}. Error: {errorBody}");
        }

        Assert.Equal(HttpStatusCode.OK, registerResponse.StatusCode);

        var registerData = await registerResponse.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.NotNull(registerData);
        Assert.NotEmpty(registerData.Token);
        Assert.Equal(registerRequest.Email, registerData.Email);

        var loginRequest = new LoginRequest
        {
            Email = registerRequest.Email,
            Password = registerRequest.Password
        };

        var loginResponse = await _client.PostAsJsonAsync("/api/auth/login", loginRequest);
        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);

        var loginData = await loginResponse.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.NotNull(loginData);
        Assert.NotEmpty(loginData.Token);
    }

    [Fact]
    public async Task ShortUrl_CreateAndRedirect_Flow_Succeeds()
    {
        var createRequest = new CreateShortUrlRequest
        {
            OriginalUrl = "https://www.google.com",
            CustomAlias = $"g_{Guid.NewGuid().ToString()[..6]}"
        };

        var createResponse = await _client.PostAsJsonAsync("/api/urls", createRequest);
        
        if (createResponse.StatusCode != HttpStatusCode.Created)
        {
            var errorBody = await createResponse.Content.ReadAsStringAsync();
            Assert.Fail($"Short URL creation failed with status {createResponse.StatusCode}. Error: {errorBody}");
        }

        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);

        var createData = await createResponse.Content.ReadFromJsonAsync<ShortUrlResponse>();
        Assert.NotNull(createData);
        Assert.Equal(createRequest.CustomAlias, createData.ShortCode);
        Assert.Equal(createRequest.OriginalUrl, createData.OriginalUrl);

        var redirectResponse = await _client.GetAsync($"/{createData.ShortCode}");
        Assert.Equal(HttpStatusCode.Redirect, redirectResponse.StatusCode);
        Assert.Equal(createRequest.OriginalUrl.TrimEnd('/'), redirectResponse.Headers.Location?.ToString().TrimEnd('/'));
    }

    [Fact]
    public async Task DeleteShortUrl_WithoutOwnership_ReturnsForbidden()
    {
        var userAEmail = $"usera_{Guid.NewGuid()}@example.com";
        var registerA = await _client.PostAsJsonAsync("/api/auth/register", new RegisterRequest { Email = userAEmail, Password = "password123" });
        var authA = await registerA.Content.ReadFromJsonAsync<AuthResponse>();

        var createRequest = new CreateShortUrlRequest { OriginalUrl = "https://example.com" };
        var requestMessage = new HttpRequestMessage(HttpMethod.Post, "/api/urls")
        {
            Content = JsonContent.Create(createRequest)
        };
        requestMessage.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", authA!.Token);
        var createResponse = await _client.SendAsync(requestMessage);
        var urlData = await createResponse.Content.ReadFromJsonAsync<ShortUrlResponse>();

        var userBEmail = $"userb_{Guid.NewGuid()}@example.com";
        var registerB = await _client.PostAsJsonAsync("/api/auth/register", new RegisterRequest { Email = userBEmail, Password = "password123" });
        var authB = await registerB.Content.ReadFromJsonAsync<AuthResponse>();

        var deleteMessage = new HttpRequestMessage(HttpMethod.Delete, $"/api/urls/{urlData!.ShortCode}");
        deleteMessage.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", authB!.Token);
        var deleteResponse = await _client.SendAsync(deleteMessage);

        Assert.Equal(HttpStatusCode.Forbidden, deleteResponse.StatusCode);
    }

    public void Dispose()
    {
        _connection.Close();
        _connection.Dispose();
    }
}
