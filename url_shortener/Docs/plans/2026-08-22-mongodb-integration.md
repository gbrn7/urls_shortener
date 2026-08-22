# MongoDB Integration Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Change the database provider of the URL Shortener API from PostgreSQL to MongoDB.

**Architecture:** Use the official `MongoDB.EntityFrameworkCore` provider. Update the `DbContext` registration in `Program.cs`, configure MongoDB connection string in `appsettings.json`, and modify the click log tracking worker to use standard state tracking instead of Relational-specific `ExecuteUpdateAsync` which is not supported by the EF Core MongoDB provider.

**Tech Stack:** .NET 8.0, MongoDB.EntityFrameworkCore 8.1.1, MongoDB.Driver

## Global Constraints

- Keep existing models intact (User, ShortUrl, ClickLog).
- Ensure integration tests still run using SQLite in-memory, meaning no relational-specific SQLite configurations should be broken in the test assembly.
- Target port: MongoDB default (usually 27017) or configurable via appsettings.

---

### Task 1: Package Management and Connection String Configuration

**Files:**
- Modify: `url_shortener/url_shortener.csproj`
- Modify: `url_shortener/appsettings.json`

**Interfaces:**
- Consumes: None
- Produces: MongoDB NuGet Package dependencies and MongoDB connection string configurations.

- [ ] **Step 1: Install MongoDB EF Core package**
  Run command to add package:
  `dotnet add url_shortener/url_shortener.csproj package MongoDB.EntityFrameworkCore -v 8.1.1`
  Expected: Package reference added successfully.

- [ ] **Step 2: Remove PostgreSQL package**
  Run command to remove Npgsql:
  `dotnet remove url_shortener/url_shortener.csproj package Npgsql.EntityFrameworkCore.PostgreSQL`
  Expected: Npgsql package reference removed.

- [ ] **Step 3: Update `appsettings.json`**
  Modify: `url_shortener/appsettings.json`
  Change connection string from PostgreSQL to MongoDB:
  ```json
  "ConnectionStrings": {
    "DefaultConnection": "mongodb://localhost:27017"
  },
  "DatabaseSettings": {
    "DatabaseName": "url_shortener"
  }
  ```

- [ ] **Step 4: Commit**
  ```bash
  git add url_shortener/url_shortener.csproj url_shortener/appsettings.json
  git commit -m "chore: add mongodb package and configure connection string"
  ```

---

### Task 2: Configure DbContext and Program.cs for MongoDB

**Files:**
- Modify: `url_shortener/Data/AppDbContext.cs`
- Modify: `url_shortener/Program.cs`

**Interfaces:**
- Consumes: MongoDB Connection String and Database name configurations.
- Produces: AppDbContext configured for MongoDB during normal application run.

- [ ] **Step 1: Update `AppDbContext.cs` to map collections**
  Modify: `url_shortener/Data/AppDbContext.cs`
  Using `modelBuilder.Entity<T>().ToCollection("name")` for MongoDB collection mapping.
  ```csharp
  using Microsoft.EntityFrameworkCore;
  using MongoDB.EntityFrameworkCore.Extensions;
  using url_shortener.Models;

  namespace url_shortener.Data;

  public class AppDbContext : DbContext
  {
      public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
      {
      }

      public DbSet<User> Users => Set<User>();
      public DbSet<ShortUrl> ShortUrls => Set<ShortUrl>();
      public DbSet<ClickLog> ClickLogs => Set<ClickLog>();

      protected override void OnModelCreating(ModelBuilder modelBuilder)
      {
          base.OnModelCreating(modelBuilder);

          modelBuilder.Entity<User>().ToCollection("users");
          modelBuilder.Entity<ShortUrl>().ToCollection("short_urls");
          modelBuilder.Entity<ClickLog>().ToCollection("click_logs");

          modelBuilder.Entity<User>(entity =>
          {
              entity.HasIndex(u => u.Email).IsUnique();
          });

          modelBuilder.Entity<ShortUrl>(entity =>
          {
              entity.HasIndex(s => s.ShortCode).IsUnique();
          });
      }
  }
  ```

- [ ] **Step 2: Update `Program.cs` DbContext configuration**
  Modify: `url_shortener/Program.cs`
  Register DbContext with `UseMongoDB`:
  ```csharp
  // Register DbContext
  builder.Services.AddDbContext<AppDbContext>(options =>
  {
      var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
      var dbName = builder.Configuration.GetValue<string>("DatabaseSettings:DatabaseName") ?? "url_shortener";
      options.UseMongoDB(connectionString!, dbName);
  });
  ```
  Also remove the `dbContext.Database.Migrate();` block around line 80-85, replacing it with `dbContext.Database.EnsureCreated();` (as MongoDB does not use relational migrations).
  ```csharp
  // Auto-migrate database on startup
  using (var scope = app.Services.CreateScope())
  {
      var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
      dbContext.Database.EnsureCreated();
  }
  ```

- [ ] **Step 3: Commit**
  ```bash
  git add url_shortener/Data/AppDbContext.cs url_shortener/Program.cs
  git commit -m "feat: configure DbContext and startup for MongoDB"
  ```

---

### Task 3: Refactor ClickTrackingBackgroundWorker for NoSQL Compatibility

**Files:**
- Modify: `url_shortener/Services/ClickTrackingBackgroundWorker.cs`

**Interfaces:**
- Consumes: AppDbContext
- Produces: Saved click logs and incremented counters using standard EF Core state tracking (supported by MongoDB provider).

- [ ] **Step 1: Replace `ExecuteUpdateAsync` with state tracking**
  Modify: `url_shortener/Services/ClickTrackingBackgroundWorker.cs:46-53`
  ```csharp
                    context.ClickLogs.Add(clickLog);

                    // Fetch short URL and update counter using standard state tracking
                    var shortUrl = await context.ShortUrls
                        .FirstOrDefaultAsync(s => s.Id == clickEvent.ShortUrlId, stoppingToken);
                    if (shortUrl != null)
                    {
                        shortUrl.ClickCount++;
                    }

                    await context.SaveChangesAsync(stoppingToken);
  ```

- [ ] **Step 2: Verify compilation and tests**
  Run: `dotnet test url_shortener.Tests/url_shortener.Tests.csproj`
  Expected: Tests pass (they use SQLite which is unaffected by MongoDB modifications and supports both methods).

- [ ] **Step 3: Commit**
  ```bash
  git add url_shortener/Services/ClickTrackingBackgroundWorker.cs
  git commit -m "refactor: use standard state tracking update for click count to support MongoDB"
  ```
