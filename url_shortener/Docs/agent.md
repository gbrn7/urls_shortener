# PRD: URL Shortener API (.NET Learning Project)

## 1. Ringkasan

Bangun REST API URL shortener menggunakan **.NET 8 (ASP.NET Core Web API)** dan **Entity Framework Core**. Proyek ini dibuat sebagai media belajar developer backend yang sudah berpengalaman dengan Go, sehingga setiap fitur harus diimplementasikan dengan cara yang idiomatik terhadap ekosistem .NET (bukan sekadar port logic dari Go).

Tujuan akhir: aplikasi yang bisa membuat short URL, redirect ke URL asli, mencatat statistik klik, punya autentikasi, dan berjalan production-ready secara sederhana (rate limit, caching, background job).

## 2. Tech Stack (wajib)

| Layer | Teknologi |
|---|---|
| Framework | ASP.NET Core 8 Web API (minimal API, boleh campur controller-based untuk endpoint kompleks) |
| ORM | Entity Framework Core (code-first) |
| Database | PostgreSQL (dev boleh SQLite) |
| Auth | JWT Bearer (`Microsoft.AspNetCore.Authentication.JwtBearer`) |
| Validation | FluentValidation |
| Caching | `IMemoryCache` (opsional lanjut ke Redis di fase akhir) |
| Background job | `BackgroundService` / `IHostedService` |
| Testing | xUnit + `WebApplicationFactory` |
| Dokumentasi API | Swagger / OpenAPI (`Swashbuckle.AspNetCore`) |

## 3. Scope Fitur

### 3.1 Must Have
- Membuat short URL dari long URL
- Redirect short URL ke URL asli
- Autentikasi user (register/login) dengan JWT
- Short URL terasosiasi dengan user pemilik (nullable untuk anonymous)
- Statistik klik per short URL (jumlah klik, timestamp klik terakhir)
- Expiry short URL (opsional per link, ada default)
- List & delete short URL milik user sendiri
- Rate limiting untuk endpoint create URL

### 3.2 Should Have
- Custom alias (user bisa tentukan sendiri kode short URL-nya)
- Pencatatan klik detail (IP, user agent) via background job, tidak blocking redirect
- Caching short code yang sering diakses

### 3.3 Nice to Have (boleh diabaikan di awal)
- QR code generator untuk short URL
- Multi-domain support

## 4. Data Model

```
User
- Id: Guid (PK)
- Email: string (unique)
- PasswordHash: string
- CreatedAt: DateTime

ShortUrl
- Id: Guid (PK)
- ShortCode: string (unique, indexed)
- OriginalUrl: string
- UserId: Guid? (FK ke User, nullable)
- CreatedAt: DateTime
- ExpiresAt: DateTime?
- ClickCount: int (denormalized counter, update via background job)

ClickLog
- Id: Guid (PK)
- ShortUrlId: Guid (FK)
- ClickedAt: DateTime
- IpAddress: string?
- UserAgent: string?
```

Catatan untuk agent: gunakan EF Core migrations (`dotnet ef migrations add`) untuk semua perubahan schema. Jangan tulis SQL manual kecuali untuk index/constraint yang tidak bisa di-generate dari model.

## 5. API Endpoints

| Method | Endpoint | Auth | Deskripsi |
|---|---|---|---|
| POST | `/api/auth/register` | - | Daftar user baru |
| POST | `/api/auth/login` | - | Login, return JWT |
| POST | `/api/urls` | Optional | Buat short URL baru (anonymous atau login) |
| GET | `/{shortCode}` | - | Redirect ke URL asli, trigger pencatatan klik |
| GET | `/api/urls` | Required | List short URL milik user login |
| GET | `/api/urls/{code}/stats` | Required | Detail statistik klik |
| DELETE | `/api/urls/{code}` | Required | Hapus short URL (hanya pemilik) |

### Contoh request/response

**POST /api/urls**
```json
// Request
{
  "originalUrl": "https://example.com/artikel-panjang-sekali",
  "customAlias": "promo2026",   // optional
  "expiresAt": "2026-12-31T00:00:00Z"  // optional
}

// Response 201
{
  "shortCode": "promo2026",
  "shortUrl": "https://short.ly/promo2026",
  "originalUrl": "https://example.com/artikel-panjang-sekali",
  "expiresAt": "2026-12-31T00:00:00Z"
}
```

**GET /api/urls/{code}/stats**
```json
{
  "shortCode": "promo2026",
  "clickCount": 142,
  "createdAt": "2026-08-01T10:00:00Z",
  "lastClickedAt": "2026-08-20T15:32:00Z"
}
```

## 6. Requirement Non-Fungsional

- Redirect endpoint (`GET /{shortCode}`) harus tetap cepat walau pencatatan klik gagal — pencatatan klik **tidak boleh blocking** proses redirect (pakai queue in-memory + `BackgroundService`, atau minimal `Task.Run` dengan proper error handling).
- Rate limit endpoint `POST /api/urls`: maksimal 20 request/menit per IP untuk anonymous, lebih longgar untuk user login.
- Short code generation harus collision-safe (retry jika collision, atau gunakan base62 dari auto-increment/Guid).
- Semua endpoint yang butuh auth harus return 401 jika token invalid/expired, 403 jika bukan pemilik resource.
- Password wajib di-hash (gunakan `BCrypt.Net` atau `ASP.NET Core Identity` hasher).
- Connection string dan JWT secret harus dari `appsettings.json` + environment variable override, **jangan hardcode**.

## 7. Milestone Implementasi (untuk agent, kerjakan berurutan)

1. **Setup & skeleton** — `dotnet new webapi`, struktur folder (`Models/`, `Data/`, `Endpoints/` atau `Controllers/`, `Services/`), Swagger jalan.
2. **In-memory CRUD** — endpoint create + redirect pakai `Dictionary` dulu, tanpa DB. Validasi flow benar dulu.
3. **EF Core + migrations** — ganti storage ke `AppDbContext` + PostgreSQL/SQLite, jalankan migration pertama.
4. **Auth (register/login/JWT)** — tambahkan `User` model, hashing password, JWT issuing & validation middleware.
5. **Kaitkan ShortUrl ke User** — endpoint create URL menerima current user dari JWT claims, list/delete hanya untuk pemilik.
6. **Click tracking async** — redirect endpoint kirim event ke queue, `BackgroundService` yang update `ClickLog` + `ClickCount`.
7. **Rate limiting** — pasang `Microsoft.AspNetCore.RateLimiting` di endpoint create.
8. **Caching** — `IMemoryCache` untuk lookup short code di redirect endpoint, invalidate saat delete.
9. **Testing** — xUnit test untuk create, redirect, auth flow, minimal happy path + 1-2 edge case per endpoint.
10. **(Opsional) Custom alias & QR code**

Agent harus **berhenti dan menjelaskan hasil di setiap milestone** sebelum lanjut ke milestone berikutnya, agar bisa direview.

## 8. Acceptance Criteria

- Semua endpoint di section 5 berfungsi dan terdokumentasi di Swagger.
- Redirect ke URL yang tidak ada / expired mengembalikan 404 dengan pesan jelas.
- Migration bisa dijalankan dari clean database tanpa error (`dotnet ef database update`).
- Test suite jalan lewat `dotnet test` tanpa gagal.
- Tidak ada secret (connection string, JWT key) yang ter-commit di source code.

## 9. Di Luar Scope

- Frontend/UI
- Multi-tenant / organization
- Payment/billing
- Deployment ke cloud (fokus proyek ini local development)