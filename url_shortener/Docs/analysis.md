# Analisis Proyek .NET URL Shortener (Perspektif Go & Laravel Developer)

Proyek ini adalah implementasi REST API URL Shortener yang dibangun menggunakan **.NET 8 (ASP.NET Core)** dan **Entity Framework Core (EF Core)**. Semua milestone dan kriteria penerimaan (acceptance criteria) yang tercantum di PRD ([agent.md](file:///home/raygbrn/project/.NET/urls_shortener/url_shortener/Docs/agent.md)) telah diimplementasikan sepenuhnya dan seluruh unit/integration tests lulus dengan sukses.

---

## 1. Pemetaan Struktur & Konsep (.NET vs. Go vs. Laravel)

Bagi developer yang biasa dengan Go dan Laravel, berikut adalah tabel perbandingan konsep-konsep kunci yang digunakan dalam proyek ini:

| Konsep | Go (Standard/Fiber/Gin) | Laravel (PHP) | .NET (ASP.NET Core) | Cara Kerja di Proyek Ini |
| :--- | :--- | :--- | :--- | :--- |
| **Pintu Masuk & Setup** | `main.go` | `public/index.php` + Service Providers | `Program.cs` | [`Program.cs`](file:///home/raygbrn/project/.NET/urls_shortener/url_shortener/Program.cs) melakukan registrasi service (DI), middleware pipeline, auth, rate limiting, dan migrasi otomatis. |
| **Routing & Handler** | `r.POST("/api/urls", CreateUrl)` | `routes/api.php` -> Controller | Controller-based Routing (`[ApiController]`) | Menggunakan routing berbasis atribut seperti `[HttpPost]` dan `[HttpGet("{shortCode}")]` pada Controller di folder [`Controllers/`](file:///home/raygbrn/project/.NET/urls_shortener/url_shortener/Controllers/). |
| **Database & ORM** | `gorm.DB` / `sqlx` / SQL manual | Eloquent ORM | Entity Framework Core (EF Core) | Class [`AppDbContext`](file:///home/raygbrn/project/.NET/urls_shortener/url_shortener/Data/AppDbContext.cs) bertindak sebagai Gateway Database (Unit of Work). Models dipetakan sebagai `DbSet<T>`. |
| **Dependency Injection** | Manual wiring / Uber FX / Wire | Laravel Service Container (`app()`) | Built-in IoC Container | Menggunakan `builder.Services.AddScoped<IUrlShortenerService, EfUrlShortenerService>()` di [`Program.cs`](file:///home/raygbrn/project/.NET/urls_shortener/url_shortener/Program.cs). |
| **Background Job** | Goroutine + Channel / Asynq | Queue (Redis/Database) | `IHostedService` / `BackgroundService` | Menggunakan [`ClickQueue`](file:///home/raygbrn/project/.NET/urls_shortener/url_shortener/Services/ClickQueue.cs) (sebagai channel) & [`ClickTrackingBackgroundWorker`](file:///home/raygbrn/project/.NET/urls_shortener/url_shortener/Services/ClickTrackingBackgroundWorker.cs) (sebagai worker). |
| **Data Validation** | `go-playground/validator` | `$request->validate()` / FormRequest | DataAnnotations / FluentValidation | Menggunakan built-in Validation Attributes pada DTOs (e.g. `[Required]`, `[Url]`). |

---

## 2. Bedah Arsitektur & Kode Proyek

### A. Registrasi Service & Pipeline Middleware ([`Program.cs`](file:///home/raygbrn/project/.NET/urls_shortener/url_shortener/Program.cs))
- **Laravel Equivalency:** Seperti gabungan dari `config/app.php` (providers) dan `app/Http/Kernel.php` (middleware stack).
- **Go Equivalency:** Seperti setup router Gin/Fiber di `main.go` disertai inisialisasi koneksi database dan penambahan middleware.
- **Fitur Khusus .NET:** 
  - `builder.Services` digunakan untuk mendaftarkan dependensi (Dependency Injection).
  - `app.Use...` mendefinisikan urutan eksekusi HTTP Middleware. Urutan di .NET sangat penting: `UseAuthentication()` harus dipanggil sebelum `UseAuthorization()`, dan keduanya harus sebelum `UseRateLimiter()`.

### B. Database & ORM ([`AppDbContext.cs`](file:///home/raygbrn/project/.NET/urls_shortener/url_shortener/Data/AppDbContext.cs))
- **Laravel Equivalency:** Seperti konfigurasi migrasi database Eloquent.
- **Go Equivalency:** Seperti inisialisasi GORM DB struct dan pemetaan tabel.
- **Poin Belajar .NET:** 
  - EF Core menggunakan pendekatan **Code-First**. Class `AppDbContext` mendefinisikan tabel-tabel (`DbSet`) dan relasi/constraint via `OnModelCreating` (fluent API).
  - Query database dilakukan menggunakan **LINQ** (Language Integrated Query) yang dikompilasi ke SQL di latar belakang (misal `_context.ShortUrls.AnyAsync(s => s.ShortCode == code)`).

### C. Background Task / Asynchronous Queue ([`ClickTrackingBackgroundWorker.cs`](file:///home/raygbrn/project/.NET/urls_shortener/url_shortener/Services/ClickTrackingBackgroundWorker.cs))
- **Go Equivalency:** Pola ini sangat mirip dengan penggunaan Go Channels:
  - [`ClickQueue`](file:///home/raygbrn/project/.NET/urls_shortener/url_shortener/Services/ClickQueue.cs) bertindak seperti buffered channel `chan ClickEvent`.
  - [`ClickTrackingBackgroundWorker`](file:///home/raygbrn/project/.NET/urls_shortener/url_shortener/Services/ClickTrackingBackgroundWorker.cs) bertindak seperti loop goroutine tak berujung (`for range ch`) yang berjalan di background untuk memproses event.
- **Laravel Equivalency:** Mirip dengan `Queue::push()` dan `php artisan queue:work` yang berjalan terpisah, namun ini berjalan di dalam proses aplikasi web yang sama (In-Memory).

---

## 3. Analisis Kesiapan Fitur Sesuai PRD

Proyek ini telah memenuhi seluruh milestone di PRD:
1. **Setup & Skeleton** (Sudah siap, terstruktur dengan rapi).
2. **In-Memory & EF Core Storage** (Tersedia dua opsi service: `InMemoryUrlShortenerService` dan `EfUrlShortenerService` yang aktif).
3. **EF Core Migrations** (Telah menggunakan SQLite `url_shortener.db` dengan migrasi otomatis saat startup).
4. **Auth (JWT)** (Registrasi dan login user dengan hashing password serta JWT validation sudah terimplementasi).
5. **Koneksi ShortUrl ke User** (Menyimpan `UserId` jika user terautentikasi dan membatasi operasi hapus milik user lain).
6. **Pencatatan Klik Non-blocking** (Queueing click event dengan Channel in-memory lalu diproses worker background service).
7. **Rate Limiting** (Menggunakan `Microsoft.AspNetCore.RateLimiting` di endpoint create link).
8. **Caching** (Menggunakan `IMemoryCache` untuk mempercepat lookup `shortCode` saat redirect).
9. **Testing** (Terdapat 3 API Integration tests lengkap menggunakan `WebApplicationFactory` dan SQLite database in-memory).
