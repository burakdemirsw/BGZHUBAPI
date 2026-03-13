# AI Message – Proje Rehberi

## Genel Bakış

AI Message, .NET 10 üzerinde çalışan bir **multi-tenant mesajlaşma ve bildirim platformu** API'sidir.
Uygulamalar (Applications) altında kullanıcılar, ürünler, faturalar, destek talepleri, SMS ve e-posta
bildirimleri yönetilir. Proje **Clean Architecture** + **Repository Pattern** ile yapılandırılmıştır.

---

## Katman Mimarisi

```
Solution: AıMessage.sln
│
├── Core/
│   ├── Domain          → Entity'ler, BaseEntity, AppException, AppErrors
│   └── Application     → Repository interface'leri, Service interface'leri, DTO'lar
│
├── Infrastructure/
│   └── Persistance     → EF Core DbContext, Repository/Service implementasyonları, DI kaydı
│
└── Presentation/
    └── Api             → Controller'lar, Middleware'ler, Auth servisleri, Program.cs
```

### Bağımlılık Yönü (içe doğru)
```
Api → Application ← Persistance
        ↓
      Domain
```
- **Domain**: Hiçbir katmana bağımlı değil.
- **Application**: Sadece Domain'e bağımlı.
- **Persistance**: Application + Domain'e bağımlı.
- **Api**: Tüm katmanlara referans verir (DI composition root).

---

## Teknoloji Yığını

| Bileşen              | Teknoloji                                   |
|----------------------|---------------------------------------------|
| Framework            | .NET 10, C# 14                              |
| ORM                  | Entity Framework Core 10                    |
| Veritabanı           | SQL Server                                  |
| Auth                 | JWT Bearer (HMAC-SHA256)                    |
| API Docs             | OpenAPI + Scalar                            |
| Loglama              | ILogger + AppLogs tablosu (DB)              |

---

## Proje Akışı

### 1. Başlangıç (Program.cs)
```
AddControllers → AddPersistanceServices(connStr) → AddScoped<TokenService, AuthService>
→ AddAuthentication(JWT "Admin" scheme) → Middleware pipeline → Run
```

### 2. Middleware Pipeline
```
Request → ExceptionHandlingMiddleware → RequestLoggingMiddleware → Auth → Controller → Response
```
- **ExceptionHandlingMiddleware**: Tüm unhandled exception'ları yakalar, `AppLogs` tablosuna yazar,
  `ApiResponse.Fail(...)` formatında hata döner.
- **RequestLoggingMiddleware**: Her isteğin method/path/duration bilgisini loglar.

### 3. Standart API Yanıt Formatı
Tüm endpoint'ler `ApiResponse<T>` wrapper'ı kullanır:
```json
{
  "isSuccess": true,
  "statusCode": 200,
  "message": "İşlem başarılı.",
  "data": { ... }
}
```
Factory metodları: `Success()`, `Created()`, `Fail()`, `NoContent()`, `NotFound()`

### 4. Hata Yönetimi
- `AppException`: ErrorCode + Message + StatusCode taşıyan merkezi hata sınıfı.
- `AppErrors`: Static property'ler ile tüm hata tanımları (`throw AppErrors.UserNotFound`).
- Middleware exception'ı yakalar → `AppException` ise ErrorCode/StatusCode kullanır,
  değilse 500 döner.

---

## Yeni Özellik Ekleme Rehberi

Yeni bir entity/CRUD eklerken aşağıdaki sırayı takip et:

### Adım 1 – Entity (Domain)
```
Core/Domain/Entities/YeniEntity.cs
```
- `BaseEntity`'den türet (Id, CreatedDate, UpdatedDate otomatik gelir).
- Navigation property'ler `virtual` olsun.

### Adım 2 – Repository Interface (Application)
```
Core/Application/Repositories/IYeniEntityRepository.cs
```
- `IRepository<YeniEntity>` extend et.

### Adım 3 – DTO'lar (Application)
```
Core/Application/DTOs/YeniEntity/
  ├── YeniEntityResponse.cs         (record)
  ├── CreateYeniEntityRequest.cs    (record)
  └── UpdateYeniEntityRequest.cs    (record)
```

### Adım 4 – Service Interface (Application)
```
Core/Application/Services/IYeniEntityService.cs
```
- DTO'lar ile çalış, entity döndürme.

### Adım 5 – Repository Implementation (Persistance)
```
Infrastructure/Persistance/Concretes/Repositories/YeniEntityRepository.cs
```
- `Repository<YeniEntity>` + `IYeniEntityRepository` implement et.

### Adım 6 – Service Implementation (Persistance)
```
Infrastructure/Persistance/Concretes/Services/YeniEntityService.cs
```
- Repository inject et, DTO↔Entity mapping yap, `AppErrors` ile hata fırlat.

### Adım 7 – DbContext Kaydı
`AIMessageDbContext.cs`:
- DbSet ekle
- `OnModelCreating` içinde `.ToTable("...")` + FK ilişkileri tanımla

### Adım 8 – DI Kaydı
`ServiceRegistration.cs`:
```csharp
services.AddScoped<IYeniEntityRepository, YeniEntityRepository>();
services.AddScoped<IYeniEntityService, YeniEntityService>();
```

### Adım 9 – AppErrors
`AppErrors.cs`:
```csharp
public static AppException YeniEntityNotFound => new("KODU", "Mesaj", 404);
```

### Adım 10 – Controller (Api)
```
Presentation/Api/Controllers/YeniEntitiesController.cs
```
- `[Authorize(AuthenticationSchemes = "Admin")]`
- Service inject et, `ApiResponse<T>` ile sararak dön.
- `CreatedAtAction` kullanırken action adından `Async` suffix'i kaldır:
  ```csharp
  return CreatedAtAction("GetById", new { id = data.Id }, response);
  ```

---

## Mimari Kurallar

### Controller Kuralları
- Controller'da **iş mantığı yok**. Sadece service çağır + `ApiResponse` sar.
- Entity oluşturma, DTO mapping, null check → hepsi **service katmanında**.
- `[Authorize(AuthenticationSchemes = "Admin")]` tüm CRUD controller'larda var.
- `AuthController` hariç — o public (login/register/refresh-token).

### Service Kuralları
- DTO alır, DTO döner. Entity dışarı sızmaz.
- Her service kendi repository'sini inject eder.
- Bulunamayan kayıtlarda `throw AppErrors.XxxNotFound`.
- `MapToResponse()` private static metodu ile entity→DTO dönüşümü.

### Repository Kuralları
- `IRepository<T>` generic interface'i tüm CRUD'u sağlar.
- Özel sorgular gerekirse repository interface'ine metod ekle.
- Read işlemlerde `tracking: false` kullan.

### Birleşik Servis Paterni
İlişkili entity'ler tek servis/controller altında toplanabilir:
- `IAppService` → Application + ApplicationUser + ApplicationProperty
- `IAddressService` → Country + City + District

---

## Authentication Akışı

```
POST /api/auth/register  →  Kullanıcı oluştur → Token dön → Hoş geldin maili at
POST /api/auth/login     →  Email/Password doğrula → Token dön
POST /api/auth/refresh-token → RefreshToken ile yeni AccessToken al
```
- Şifreler HMAC-SHA256 ile hash'lenir (`Token:SecurityKey` config'den).
- AccessToken JWT formatında, RefreshToken random string.
- Register sonrası `IsFirst=true` olan MailSetting ile hoş geldin maili gönderilir
  (başarısız olursa register engellenmez).

---

## Mevcut Servis Haritası

| Controller              | Service              | Entity'ler                                    |
|-------------------------|----------------------|-----------------------------------------------|
| `AuthController`        | `AuthService`        | User, Token                                   |
| `UsersController`       | `UserService`        | User                                          |
| `RolesController`       | `RoleService`        | Role                                          |
| `MenusController`       | `MenuService`        | Menu                                          |
| `RoleMenusController`   | `RoleMenuService`    | RoleMenu                                      |
| `RoleUsersController`   | `RoleUserService`    | RoleUser                                      |
| `ItemsController`       | `ItemService`        | Item                                          |
| `UserCompaniesController` | `UserCompanyService` | UserCompany                                 |
| `AddressesController`   | `AddressService`     | Country, City, District                       |
| `AppsController`        | `AppService`         | Application, ApplicationUser, ApplicationProperty |
| `MailSettingsController` | `MailSettingService` | MailSetting (+ mail gönderme)                 |
| `NetGsmSettingsController` | `NetGsmSettingService` | NetGsmSetting                            |

---

## Klasör Yapısı

```
Core/
├── Domain/
│   ├── Entities/
│   │   ├── Common/BaseEntity.cs
│   │   ├── User.cs, Role.cs, Menu.cs, ...
│   │   └── Token.cs
│   └── Exceptions/
│       ├── AppException.cs
│       └── AppErrors.cs
│
├── Application/
│   ├── Repositories/
│   │   ├── IRepository.cs (generic base)
│   │   └── IUserRepository.cs, IRoleRepository.cs, ...
│   ├── Services/
│   │   ├── IAuthService.cs, ITokenService.cs
│   │   └── IUserService.cs, IRoleService.cs, ...
│   └── DTOs/
│       ├── Role/  (RoleResponse, CreateRoleRequest, UpdateRoleRequest)
│       ├── User/  (UserResponse, CreateUserRequest, UpdateUserRequest)
│       ├── App/   (ApplicationDtos, ApplicationUserDtos, ApplicationPropertyDtos)
│       └── ...

Infrastructure/
└── Persistance/
    ├── Context/AIMessageDbContext.cs
    ├── Concretes/
    │   ├── Repositories/  (Repository.cs base + tüm XxxRepository.cs)
    │   └── Services/      (tüm XxxService.cs)
    └── ServiceRegistration.cs

Presentation/
└── Api/
    ├── Program.cs
    ├── Controllers/   (AuthController, UsersController, ...)
    ├── Middlewares/    (ExceptionHandling, RequestLogging)
    ├── Models/        (ApiResponse.cs)
    ├── Services/      (AuthService.cs, TokenService.cs)
    └── DTOs/Auth/     (LoginRequest, RegisterRequest, ...)
```

---

## Geliştirme Notları

- **TFM**: `net10.0` — değiştirme.
- **Nullable**: Tüm projelerde `enable`.
- **ImplicitUsings**: Api projesinde `enable`.
- **DB bağlantısı**: `appsettings.json` → `ConnectionStrings:DefaultConnection`
- **JWT ayarları**: `appsettings.json` → `Token:Audience`, `Token:Issuer`, `Token:SecurityKey`,
  `Token:AccessTokenExpirationMinutes`, `Token:RefreshTokenExpirationMinutes`
- **API dokümantasyonu**: Development'ta `/scalar/v1` adresinde Scalar UI aktif.
