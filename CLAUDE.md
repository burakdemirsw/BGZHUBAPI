# AI Message – Proje Rehberi & Kodlama Kuralları

---

## 1. Clean Kod Prensipleri

Bu projede aşağıdaki clean code kurallarına **kesinlikle** uyulur:

### Adlandırma
- Sınıf/metod/property adları amacını açıkça ifade eder.
- `bool` property'ler `Is`, `Has`, `Can` prefix'i taşır: `IsBlocked`, `IsFirst`.
- Async metodlar `Async` suffix'i ile biter: `GetByIdAsync`, `CreateAsync`.
- DTO'lar record olarak tanımlanır: `record XxxResponse(...)`, `record CreateXxxRequest(...)`.

### Tek Sorumluluk (Single Responsibility)
- Her sınıf **tek bir iş** yapar.
- Controller → sadece HTTP request/response yönetimi.
- Service → iş mantığı + DTO↔Entity dönüşümü.
- Repository → veri erişimi.
- Middleware → cross-cutting concern (loglama, hata yakalama).

### DRY (Don't Repeat Yourself)
- `IRepository<T>` generic base → tüm CRUD tek yerde: `GetAll`, `GetWhere`, `GetByIdAsync`, `GetSingleAsync`, `AddAsync`, `Update`, `Remove`, `SaveChangesAsync`.
- `ApiResponse<T>` → tüm API yanıtları tek format.
- `AppErrors` → tüm hata tanımları tek merkez.
- `BaseEntity` → `Id`, `CreatedDate`, `UpdatedDate` tekrar yazılmaz.

### KISS (Keep It Simple)
- Gereksiz soyutlama katmanı yok — repository zaten generic.
- DTO'lar basit record: constructor-only, validation yok (controller/middleware seviyesinde).
- Mapping elle yapılır (`MapToResponse` static metod): AutoMapper gibi ek bağımlılık yok.

### Kod Okunabilirliği
- Her public metoda XML summary eklenir.
- Comment **neden** açıklar, **ne** yaptığını değil.
- Birleşik servislerde (AppService, AddressService) bölüm ayracı olarak `// ══════...` kullanılır.

---

## 2. Dependency Injection (DI) Yapısı

### Registrasyon Merkezi
Tüm DI kayıtları `ServiceRegistration.cs` (Persistance katmanı) içinde yapılır:
```csharp
// ServiceRegistration.cs
services.AddScoped<IXxxRepository, XxxRepository>();
services.AddScoped<IXxxService, XxxService>();
```

AI/sohbet ve extension kayitlari ayri merkezlerdedir (ikisi de `AddPersistanceServices()`'ten sonra cagrilir):
```csharp
// Ai.Persistance/ServiceRegistration.cs
services.AddAiServices(configuration);
// Extension.Persistance/ServiceRegistration.cs
services.AddExtensionServices();
```

Api katmanındaki servisler `Program.cs` içinde kayıt edilir:
```csharp
// Program.cs
services.AddScoped<ITokenService, TokenService>();
services.AddScoped<IAuthService, AuthService>();
```

### Yaşam Döngüsü
- **Scoped** → Tüm repository ve service'ler (request başına bir instance).
- **DbContext** → Scoped (EF Core varsayılanı).

### DI Kuralları
| Kural | Açıklama |
|-------|----------|
| Interface-first | Somut sınıf asla doğrudan inject edilmez |
| Constructor injection | Property injection kullanılmaz |
| Composition root | DI kaydı sadece `ServiceRegistration.cs` (Persistance + Ai.Persistance + Extension.Persistance) ve `Program.cs`'de |
| Sıralama | Repository → Service şeklinde çiftler halinde kayıt |
| Birleşik servisler | Birden fazla repository tek service'e inject edilebilir (AppService, AddressService) |

### Inject Zinciri
```
Controller ← IXxxService ← IXxxRepository ← AIMessageDbContext
```
Controller'a **asla** repository inject edilmez. Daima service üzerinden geçilir.

---

## 3. Onion Architecture Kuralları

```
┌────────────────────────────────────────────────────────┐
│                    Presentation (Api)                   │
│   Controllers, Middlewares, Program.cs, AuthService     │
├────────────────────────────────────────────────────────┤
│                 Infrastructure (Persistance)            │
│   DbContext, Repository impl, Service impl, DI kaydı   │
├────────────────────────────────────────────────────────┤
│                    Core (Application)                   │
│   IRepository, IService, DTOs                          │
├────────────────────────────────────────────────────────┤
│                      Core (Domain)                      │
│   Entities, BaseEntity, AppException, AppErrors         │
└────────────────────────────────────────────────────────┘
```

### Katman Bağımlılık Kuralları

| Katman | Bağımlı Olduğu | Asla Bağımlı Olmayacağı |
|--------|-----------------|------------------------|
| **Domain** | Hiçbir şey | Application, Persistance, Api, Ai.*, Extension.* |
| **Application** | Domain | Persistance, Api, Ai.*, Extension.* |
| **Ai.Domain** | Domain | Application, Persistance, Api, Extension.* |
| **Ai.Application** | Ai.Domain, Application, Domain | Persistance, Ai.Persistance, Api, Extension.* |
| **Extension.Domain** | Ai.Domain, Domain | Application, Ai.Application, Persistance, Api |
| **Extension.Application** | Extension.Domain, Ai.Application, Ai.Domain, Application, Domain | Persistance, Extension.Persistance, Ai.Persistance, Api |
| **Persistance** | Application, Domain, Ai.Application, Ai.Domain, Extension.Application, Extension.Domain | Api, Ai.Persistance, Extension.Persistance |
| **Ai.Persistance** | Ai.Application, Ai.Domain, Extension.Application, Persistance, Application, Domain | Api, Extension.Persistance |
| **Extension.Persistance** | Extension.Application, Extension.Domain, Ai.Application, Persistance, Application, Domain | Api, Ai.Persistance, OrderTracking.* |
| **OrderTracking.Domain** | Extension.Domain, Domain | Application, Persistance, Api |
| **OrderTracking.Application** | OrderTracking.Domain, Extension.Application, Wms.Application, Application, Domain | Persistance, OrderTracking.Persistance, Wms.Persistance, Api |
| **OrderTracking.Persistance** | OrderTracking.Application, OrderTracking.Domain, Extension.Persistance, Extension.Application, Wms.Persistance, Persistance | Api |
| **Api** | Application, Domain, Persistance*, Ai.Persistance*, Extension.Persistance*, OrderTracking.Persistance* | — |

> *Api → Persistance / Ai.Persistance / Extension.Persistance / OrderTracking.Persistance referansları sadece
> `AddPersistanceServices()`, `AddAiServices()`, `AddExtensionServices()` ve `AddOrderTrackingServices()` DI çağrıları içindir.
>
> Tüm tablolar tek `AIMessageDbContext` içinde map'lendiği için `Persistance`, Ai/Extension
> **Domain ve Application** projelerine referans verir; implementasyon projelerine (`*.Persistance`) **vermez**.
> `Ai.Persistance` ↔ `Extension.Persistance` arasında referans yoktur: ikisi de birbirinin
> **Application** sözleşmelerini kullanır, bu yüzden graf döngüsüzdür.

### Katman Sorumlulukları

**Domain** — Kalp:
- Entity'ler (`BaseEntity` → `Id`, `CreatedDate`, `UpdatedDate`)
- `Token` value object'i
- `AppException` hata sınıfı + `AppErrors` merkezi hata tanımları
- **Hiçbir** framework bağımlılığı yok (EF Core, ASP.NET referansı **yasak**)
- **Hiçbir** iş mantığı yok — saf veri modeli

**Application** — Kontrat:
- `IRepository<T>` generic repository interface'i
- `IXxxRepository` entity-specific repository interface'leri
- `IXxxService` service interface'leri → DTO alır, DTO döner
- DTO'lar (record): `XxxResponse`, `CreateXxxRequest`, `UpdateXxxRequest`
- **Implementation yok** — sadece sözleşme tanımı
- Persistance'a bağımlı **değil** (EF Core using'i **yasak**)

**Persistance** — Altyapı:
- `AIMessageDbContext`: DbSet'ler + `OnModelCreating` (tablo mapping, FK ilişkileri)
- `Repository<T>`: Generic CRUD implementasyonu (EF Core kullanır)
- `XxxRepository`: Entity-specific repository (çoğu boş, sadece base'i extend eder)
- `XxxService`: İş mantığı → repository çağırır, entity↔DTO dönüşümü yapar, `AppErrors` fırlatır
- `ServiceRegistration.cs`: Tüm repository + service DI kaydı
- Concretes klasör yapısı: `Concretes/Repositories/` ve `Concretes/Services/`

**Api** — Giriş noktası:
- `Program.cs`: DI composition root, JWT config, middleware pipeline
- Controller'lar: HTTP → Service → `ApiResponse<T>` → HTTP
- Middleware'ler: Exception handling, request logging
- `AuthService` + `TokenService`: Presentation'a özel auth mantığı (Application'daki interface'leri implement eder)
- `ApiResponse<T>`: Standart yanıt wrapper'ı

---

## 4. Authentication Yapısı

### Token Mimarisi
```
┌─────────────────────────────────────────────┐
│                 JWT (Admin scheme)           │
│  Algorithm: HMAC-SHA256                     │
│  Claims: NameIdentifier, Email, Name        │
│  Config: Token:SecurityKey, Audience, Issuer│
├─────────────────────────────────────────────┤
│  AccessToken  → JWT, kısa ömürlü           │
│  RefreshToken → Random 32-byte Base64       │
│               → User tablosunda saklanır    │
│               → RefreshTokenEndDate ile     │
└─────────────────────────────────────────────┘
```

### Auth Akışı

**Register:**
```
POST /api/auth/register (Public)
  ↓
AuthService.RegisterAsync()
  ├── Email zaten var mı? → throw EmailAlreadyExists (409)
  ├── ApplicationCode gönderildiyse (opsiyonel) aktif uygulama mı? → değilse throw InvalidApplication (400)
  ├── "Şirket Yöneticisi" rolü var mı? → yoksa throw DefaultRoleNotFound (500; rolsüz kullanıcı açılmaz)
  ├── Password → HMAC-SHA256 hash
  ├── Token oluştur (AccessToken + RefreshToken)
  ├── User kaydet (RefreshToken + RefreshTokenEndDate ile)
  ├── GrantDefaultAccessAsync: Şirket Yöneticisi rolü + aktif bütün uygulamalara ApplicationUsers bağı
  │     (kayıt, davet, şirkete kullanıcı ekleme ve Sistem Yöneticisi'nin eklemesi aynı yoldan geçer; şirketin ilk
  │      kullanıcısı da alt kullanıcısı da aynı erişimi alır, kısıtlamayı Sistem Yöneticisi sonradan yapar.
  │      Var olan kullanıcılar: Migrations/2026-12-12/GrantCompanyAdminAndApps.sql)
  ├── Hoş geldin maili at (IsFirst=true MailSetting ile, hata olsa bile register engellenmez)
  └── Token dön
```

**Login:**
```
POST /api/auth/login (Public)
  ↓
AuthService.LoginAsync()
  ├── Adreste yanlış şifre beklemesi sürüyor mu? (ILoginAttemptGuard) → evet: throw LoginAttemptsExceeded (429, retryAfterSeconds)
  │     (yanlış şifreyle ilk bekleme başlarsa hesap sahibine mail: IUserMailer.LoginAttemptsExceededAsync)
  ├── Email ile user bul → bulunamadı? → throw InvalidCredentials (401)
  ├── Password hash karşılaştır → eşleşmedi? → throw InvalidCredentials (401)
  ├── IsBlocked? → throw UserBlocked (403)
  ├── ApplicationCode gönderildiyse (opsiyonel; boşsa yalnızca e-posta/şifre):
  │     ├── aktif uygulama mı? → değilse throw InvalidApplication (400)
  │     └── kullanıcının aktif ApplicationUsers bağı var mı? → yoksa throw ApplicationAccessDenied (403)
  ├── Şirket ayarı two_factor_auth_enabled açık mı? → evet: ITwoFactorLoginService.StartAsync e-postaya 6 haneli kod atar,
  │     token VERİLMEZ, yanıtta yalnız `twoFactor` (challengeId, maskedEmail, süreler) dolu gelir
  ├── Token oluştur
  ├── RefreshToken güncelle + LastLoginDate set et
  └── Token dön

POST /api/auth/two-factor/verify (Public; challengeId + code)  → kod doğruysa oturum açılır, login ile aynı yanıt
POST /api/auth/two-factor/resend (Public; challengeId)         → yeni kod + yeni challengeId, eski kod geçersiz olur
```
İki adımlı giriş kodları `dbo.UserLoginCodes`'tadır (`Migrations/2026-12-13/AddTwoFactorLogin.sql`): kodun yalnız HMAC özeti
saklanır; 10 dk geçerli, bir kez kullanılır, kod başına 5 / kullanıcı başına saatte 15 hatalı deneme, yeniden gönderme 60 sn
(`TwoFactorLoginService` sabitleri). Deneme sayısı kod karşılaştırılmadan önce atomik artırılır. Mail varsayılan hesaptan
(`MailSettings.IsFirst`) gider; gidemezse giriş tamamlanamaz (503). Süresi dolan giriş 410 döner. Şifreyle oturum açan yeni bir uç
yazılırsa bu adımı atlamaz.

**Tek cihaz (hesap aynı anda bir yerde açık olur):** son giriş geçerlidir. Her giriş yeni bir oturum kimliği üretir; kimlik
token'da (`TokenClaimNames.SessionId`) ve kullanıcı başına tek satırlık `dbo.UserSessions`'tadır (`IUserSessionService`,
`Migrations/2026-12-15/AddUserSessions.sql`, gömülü, `AppSchemaInstaller` kurar). İmzası geçerli her token'da ikisi
karşılaştırılır (`Api.Common.SingleSessionValidation`; `/hubs` dahil, değer 30 sn önbellekli, "geçersiz" demeden önce
veritabanından yeniden okunur); tutmuyorsa 401 `AUTH_017`. Önceki cihazın açık sayfasına haber `PresenceHub` →
`SessionStarted` ile gider. Aynı tarayıcının sekmeleri tek oturumdur; token yenileme oturumu değiştirmez. Oturum kimliği
taşımayan eski token, kullanıcı yeniden giriş yapana kadar geçerlidir. Tablo okunamazsa istek engellenmez. Oturum açan yeni
bir uç yazılırsa `AuthService.OpenSessionAsync`'ten geçer. Şifre değişince (Şifremi Unuttum, yöneticinin şifre sıfırlaması)
`CloseAllAsync` satırdaki kimliği `Guid.Empty` yapar: yeniden giriş yapılana kadar eskiler dahil hiçbir token geçmez (401
`AUTH_018`), açık sayfalara `SessionsClosed` gider. Şifre değiştiren yeni bir yol `AuthService.SetNewPasswordAsync`'ten geçer. **Kural şu an kapalıdır:** yalnız
`Token:SingleSession` `true` ise çalışır (sunucunun `appsettings.json`'u), yazılmamışsa kimsenin oturumu kapanmaz (şifre değişince de).
Eski WMS'in bu API'ye girdiği ortak hesap ayrılmadan açılmaz: o hesapla panele girilince WMS bağlantısı kopardı. Yerelde
(`appsettings.Development.json`) hep `false`'tur, çünkü veritabanı canlıyla ortaktır ve yereldeki giriş canlıdaki oturumu kapatırdı.

**Şifremi Unuttum:**
```
POST /api/auth/password-reset/request (Public; email)                   → adres kayıtlı olsa da olmasa da aynı yanıt
POST /api/auth/password-reset/confirm (Public; email + code + newPassword) → şifre değişir, oturum AÇILMAZ
```
Kodlar `dbo.UserPasswordResetCodes`'tadır (`Migrations/2026-12-13/AddPasswordReset.sql`, API'den önce). Giriş kodlarından
ayrı tablodur: şifre bilinmeden istenen kod girişte kabul edilmez. İstek kuyruğa alınır (`PasswordResetQueue` →
`PasswordResetSender`, tek tek), kullanıcının var olup olmadığı yanıttan ya da süresinden anlaşılmaz; kodla ilgili her hata
aynıdır (`AUTH_015`). Kod 8 hanelidir, 15 dk geçerli ve tek kullanımlıktır; kod başına 5 deneme, 60 sn arayla, saatte 5 /
günde 10 kod (`PasswordResetCodeService` sabitleri), IP başına dakikada 10 istek. Şifre değişince kullanıcı
bütün cihazlarda çıkarılır (bkz. "Tek cihaz"), refresh token ve telefon bildirimi kayıtları silinir. Client: `/auth/reset-pw`, `/auth/new-pw`.

**Refresh Token:**
```
POST /api/auth/refresh-token (Public)
  ↓
AuthService.RefreshTokenLoginAsync()
  ├── RefreshToken ile user bul → bulunamadı veya süresi dolmuş? → throw InvalidRefreshToken (401)
  ├── Yeni token oluştur
  ├── RefreshToken güncelle
  └── Token dön
```

### Auth Kuralları
| Kural | Detay |
|-------|-------|
| Şifre saklama | Düz metin **asla** saklanmaz; `HMAC-SHA256` hash'i `PasswordHashed`'e yazılır |
| `Password` alanı | Entity'de var ama her zaman `string.Empty` set edilir |
| Token config | `appsettings.json` → `Token:SecurityKey`, `Audience`, `Issuer`, `AccessTokenExpirationMinutes`, `RefreshTokenExpirationMinutes` |
| Authorization | Tüm CRUD controller'larda `[Authorize(AuthenticationSchemes = "Admin")]` |
| İstekteki şirket | `companyId` istekten geliyorsa token'daki kullanıcıya göre doğrulanır: `[CompanyAccessRequired]` (gövdedeki `CompanyId` / `companyId` parametresi; başka şirket 403, Sistem Yöneticisi geçer) ya da serviste `ICompanyAccessService`. `ExtensionController` ve WMS aktarım controller'ları attribute'u taşır |
| Ekranın menüsüne bağlı kayıt | `[MenuAccessRequired(MenuUrls.…)]` (`Api.Common`): rollerinden birinde ekranın menüsü olmayan kullanıcı 403 (`AUTH_016`) alır; yalnız değiştiren uca konur, okuma uçlarını başka ekranlar da kullanır. Sipariş Takip & İade → Ayarlar'ın (`/otp/settings`) kayıt uçları taşır: `panel-settings/save`, `return-claims/policy/save`, `api/wms/return-claim-reasons`, `before-return-claim-instructions`, `return-claim-cargo-companies`, `order-tracking-settings` (üretilenlerde `generate-api.py` → `WRITE_MENU`). Kurulum Sihirbazı da son uca yazar: `/otp/setup` verilen role `/otp/settings` de verilir. Ayarlar'a yeni kayıt ucu eklenirse o da işaretlenir. İstisna: okuması da gizli bilgi olan ekranlarda attribute sınıfa konur (AI Sohbet → Özel Sorgular `NebimCustomQueriesController`: SQL metinleri; Nebim hazırlığı `NebimProcedureSetupController`: `/ai-chat/extensions` ya da `/ai-chat/setup`) |
| Genel Nebim uçları | `Extension/nebim/run-proc` ve `nebim/post` adı verilen her prosedürü çalıştırır / Nebim'e yazar; ekran çağırmaz, yalnız Sistem Yöneticisi'ne açıktır (`[SystemAdminRequired]`). Ekranın Nebim işi kendi ucuyla yazılır |
| Rol ve menü değiştirme | Bütün şirketlerde ortak tanımlar (`Roles`, `Menus`, `RoleMenus`) yalnız Sistem Yöneticisi'ne açık (`[SystemAdminRequired]`; okuma oturumlu herkese). Kullanıcıya rol verme / kaldırma (`RoleUsers`) `IRoleAssignmentAccessService`'ten geçer: Sistem Yöneticisi herkese her rolü; Şirket Yöneticisi yalnız kendi şirketinin kullanıcılarına, Sistem Yöneticisi rolü dışındakileri (`ROLEUSER_002/003`, `COMPANY_002`); diğerleri rol değiştiremez. Rol yazan yeni uç da bu denetimi çağırır |
| Public endpoint'ler | Sadece `AuthController` → login, two-factor/verify, two-factor/resend, password-reset/request, password-reset/confirm, register, refresh-token |
| Herkese açık uçların sınırı | Giriş istemeyen her uç `[EnableRateLimiting(…)]` taşır (politikalar `Program.cs`'te, adları controller sabitinde). Yeni politika `LimitPerClient(httpContext, ipBaşına, ortak)` ile yazılır: istemcinin IP'si görünüyorsa IP başına sayılır, görünmüyorsa (iç ağ adresi; 2026-12-22'de API bütün istekleri ağ geçidinden `192.168.2.1` görüyordu) bütün istemciler tek ortak sayaçtadır. IP'den bağımsız sınırlar serviste durur: hesap başına yanlış şifre (`ILoginAttemptGuard`, bellekte: 5. yanlışta 1 dk, 6.'da 5 dk, 7.'de 15 dk, sonrakilerde 30 dk bekleme; sayaç doğru girişte, şifre değişince ya da 24 saat sonra sıfırlanır; bekleme sürerken şifreye bakılmaz; ilk bekleme başlayınca hesap sahibine bir kez mail gider (`LOGIN_ATTEMPTS_EXCEEDED`); 429 `AUTH_019` + `retryAfterSeconds` / `Retry-After`, client geri sayım gösterir; son 2 hakta `AUTH_001` mesajı kalan hakkı söyler), sipariş başına yanlış SMS kodu (`OrderTrackingService`, 15 dk'da 5, `ORDERTRACK_022`), sipariş başına SMS (`VerificationCodeService`, saatte 5, `VERIFICATION_007`). Giriş, iki adımlı giriş, kayıt, refresh-token ve sipariş takibin müşteri uçları (sorgulama, kod, doğrulama, iade) sınırlıdır |
| JWT Claims | `NameIdentifier` (UserId), `Email`, `Name` (Ad Soyad) |

### Servis Konumu
`AuthService` ve `TokenService` **Api katmanında** yaşar (`Presentation/Api/Services/`),
ancak **Application katmanındaki** `IAuthService` ve `ITokenService` interface'lerini implement eder.
Bu, Onion Architecture'a uygun: interface içeride, implementasyon dışarıda.

---

## 5. Katman Detayları

### 5.1 Domain Katmanı

**Amacı**: Uygulamanın iş alanını (domain model) temsil eder. Tüm entity'ler ve hata tanımları burada yaşar.

**İçeriği:**
- `Entities/Common/BaseEntity.cs` → `Id (Guid)`, `CreatedDate`, `UpdatedDate`
- Entity'ler → `BaseEntity`'den türer, navigation property'ler `virtual`
- `Token` → Value object (AccessToken, RefreshToken, Expiration) — BaseEntity'den **türemez**
- `AppLog` → Log entity'si (BaseEntity'den **türemez**, kendi Id'si var)
- `Exceptions/AppException.cs` → `ErrorCode`, `Message`, `StatusCode`
- `Exceptions/AppErrors.cs` → Merkezi hata kataloğu

**Kuralları:**
- NuGet bağımlılığı **yok** (saf C# kütüphane)
- Hiçbir katmana referans vermez
- İş mantığı **yok** — entity'ler anemic model (POCO)

### 5.2 Application Katmanı

**Amacı**: Uygulama sözleşmelerini (kontrat) tanımlar. Dış dünya bu interface'ler üzerinden konuşur.

**İçeriği:**
- `IRepository<T>` — Generic repository sözleşmesi:
  - `GetAll(tracking)`, `GetWhere(predicate, tracking)`, `GetByIdAsync(id)`, `GetSingleAsync(predicate, tracking)`
  - `AddAsync(entity)`, `AddRangeAsync(entities)`, `Update(entity)`, `Remove(entity)`, `RemoveRange(entities)`
  - `SaveChangesAsync()`
- `IXxxRepository` — Entity-specific (genellikle boş, sadece generic'i extend eder)
- `IXxxService` — DTO tabanlı CRUD sözleşmesi
- DTO'lar — `record` tipi, klasör yapısı: `DTOs/EntityAdı/`

**Kuralları:**
- Sadece Domain'e bağımlı
- Implementation kodu **yok**
- EF Core referansı **yok** (`IQueryable` kullanır, bu `System.Linq`'ten gelir)

### 5.3 Persistance Katmanı

**Amacı**: Application katmanındaki sözleşmelerin altyapı implementasyonlarını sağlar.

**İçeriği:**
- `AIMessageDbContext` → EF Core DbContext, tüm DbSet'ler + `OnModelCreating`
- `Repository<T>` → `IRepository<T>` generic implementasyonu
- Entity-specific repository'ler → `Concretes/Repositories/`
- Service implementasyonları → `Concretes/Services/`
- `ServiceRegistration.cs` → Extension method ile DI kaydı

**Service İmplementasyon Deseni:**
```csharp
public class XxxService : IXxxService
{
    private readonly IXxxRepository _xxxRepository;

    // 1. Constructor injection
    public XxxService(IXxxRepository xxxRepository) { ... }

    // 2. GetAll → repository.GetAll(tracking: false) → MapToResponse
    // 3. GetById → repository.GetByIdAsync → null check → throw AppErrors.XxxNotFound → MapToResponse
    // 4. Create → request'ten entity oluştur → AddAsync → SaveChanges → MapToResponse
    // 5. Update → GetByIdAsync → null check → entity güncelle → Update → SaveChanges
    // 6. Delete → GetByIdAsync → null check → Remove → SaveChanges
    // 7. MapToResponse → private static, entity → DTO dönüşümü
}
```

**Kuralları:**
- Api katmanına **asla** referans vermez
- EF Core **sadece bu katmanda** kullanılır
- Service'ler entity **döndürmez** — her zaman DTO

### 5.4 Api Katmanı

**Amacı**: HTTP giriş noktası. Controller'lar, middleware'ler ve auth servisleri burada yaşar.

**Controller Deseni:**
```csharp
[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class XxxsController : ControllerBase
{
    private readonly IXxxService _xxxService;

    // GET    → service.GetAllAsync()  → Ok(ApiResponse.Success(data))
    // GET/id → service.GetByIdAsync() → Ok(ApiResponse.Success(data))
    // POST   → service.CreateAsync()  → CreatedAtAction("GetById", ...)
    // PUT/id → service.UpdateAsync()  → Ok(ApiResponse.NoContent("..."))
    // DELETE/id → service.DeleteAsync() → Ok(ApiResponse.NoContent("..."))
}
```

**Controller Kuralları:**
| Yapılacak | Yapılmayacak |
|-----------|-------------|
| Service çağır | Entity oluşturma |
| `ApiResponse<T>` ile sar | DTO↔Entity mapping |
| `CreatedAtAction("GetById", ...)` | Null check / iş mantığı |
| XML summary her metoda | Repository inject etme |
| Parametreleri istek modelinden al | Rota/query parametresi tanımlama |

**Parametreler daima istek modelinde** — bu kuralın istisnası yoktur:
- `companyId`, `extensionId`, sipariş/belge numarası ve benzeri hiçbir değer **rota segmentinden**
  (`{companyId:guid}`) veya **query string'den** (`[FromQuery] Guid companyId`) alınmaz.
  Hepsi `record` bir istek modelinde toplanır ve `[FromBody]` ile bağlanır.
- Bu yüzden **okuma uçları da `POST`**'tur; rotalar yalnızca sabit segmentlerden oluşur
  (`POST order-tracking/order`, `POST api/wms/orders/paged`).
- Metot imzasında yalnızca istek modeli ve `CancellationToken` bulunur.
- Gerekçe: yeni bir filtre eklemek rota/imza değiştirmez, model alanı eklemektir; tüm uçlar tek
  biçimde çağrılır (istemci tarafında tek `post(url, body)` sarmalayıcısı yeter) ve kimlik
  bilgileri URL'de/erişim loglarında görünmez.

```csharp
// ✅ Doğru
[HttpPost("order/detail")]
public async Task<ActionResult<ApiResponse<OrderTrackingDetailResponse>>> GetOrderDetailAsync(
    [FromBody] OrderTrackingOrderRequest request,
    CancellationToken cancellationToken)

// ❌ Yanlış — rota ve query parametresi
[HttpGet("{companyId:guid}/{extensionId:guid}/{orderNo}/detail")]
public async Task<...> GetOrderDetailAsync(Guid companyId, Guid extensionId, string orderNo, ...)
```

Tek istisna: **hiç parametresi olmayan** uç (ör. şirketten bağımsız kod tablosu listesi) model almaz.

### 5.5 AI ve Sohbet Katmanları (Ai.Domain / Ai.Application / Ai.Persistance)

**Amacı**: Sohbet (conversation/message) ve AI (asistan, model, sağlayıcı, chat akışı, tool yetersizliği,
prompt) alanı çekirdek katmanlardan ayrı üç projede yaşar.

| Proje | Konum | İçeriği |
|-------|-------|---------|
| `Ai.Domain` | `Core/Ai.Domain/` | 23 entity: `AiAppModelSetting`, `KnowledgeBase(Entry/Type)`, `AiMessage`, `AiModel(+Setting/Definition)`, `AiProvider(+Setting/Definition)`, `AiRequestLog`, `AiToolGap(+Reason)`, `Conversation(+List/ListDescription/Note/Segment/Tag/Type)`, `Message`, `MessageReactionReason`, `Tag` |
| `Ai.Application` | `Core/Ai.Application/` | `DTOs/{Ai,AiAppModel,AiModel…,Chat,Conversation*,KnowledgeBase,Message,Tag}`, `Repositories/{Ai,Communication}`, `Services/{Ai,Chat,Communication}`. LLM/chat konfigürasyonu (`AiChatLlmOptions`, `AiChatProcessingOptions`) da buradadır |
| `Ai.Persistance` | `Infrastructure/Ai.Persistance/` | `Concretes/Repositories/{Ai,Communication}`, `Concretes/Services/` (AI CRUD servisleri), `Concretes/Services/AiChatServices/` (chat akışı + `Validators/`), `Concretes/Services/Communication/` (conversation/message servisleri), `ServiceRegistration.cs` (`AddAiServices`) |

**Kuralları:**
- `Ai.Domain` yalnızca `Domain`'e bağımlıdır. Ters yön **yasak**: `Company` ve `Segment` artık
  `Conversations` / `ConversationSegments` gibi navigation tutmaz; ilişki
  `OnModelCreating` içinde `WithMany()` ile FK üzerinden kurulur.
- AI chat, extension'lara **yalnızca `Extension.Application` sözleşmeleri** üzerinden erişir
  (`IMarketplaceToolRouter`, `INebimToolRouter`, `IExtensionRequestLogService` …).
  `Ai.Persistance` → `Extension.Persistance` referansı **yasak**.
- Sohbet dışı kalanlar çekirdek `Persistance`'ta kalır: `Notification*`, `Shortcut*`, `Segment`,
  `Dashboard`, `Presence`. Bunlar AI tiplerine `Ai.Domain` / `Ai.Application` üzerinden erişir.
- `IChatNotificationService` sözleşmesi `Ai.Application`'da, SignalR implementasyonu Api katmanındadır.

---

### 5.6 Extension Katmanları (Extension.Domain / Extension.Application / Extension.Persistance)

**Amacı**: Pazaryeri, website, kargo ve ERP (Nebim) entegrasyonları çekirdek katmanlardan
ayrı üç projede yaşar. Yeni bir sağlayıcı eklemek çekirdek Domain/Application/Persistance'a dokunmaz.

| Proje | Konum | İçeriği |
|-------|-------|---------|
| `Extension.Domain` | `Core/Extension.Domain/` | `ExtensionCategory`, `ExtensionType`, `ExtensionDefinitionType`, `ExtensionDefinition`, `ExtensionSettingDefinition`, `ExtensionFunctionTool`, `CompanyExtension`, `CompanyExtensionSetting`, `ExtensionRequestLog`, `NebimCustomQuery`, `NebimProcedureSetup` |
| `Extension.Application` | `Core/Extension.Application/` | `IXxxService` / `IXxxRepository` sözleşmeleri ve DTO'lar: `DTOs/{Marketplace,Nebim,ExtensionRequestLog,Company}`, `Services/{Marketplace,Nebim}`, `Repositories/{Extension,Nebim}` |
| `Extension.Persistance` | `Infrastructure/Extension.Persistance/` | `Concretes/Repositories/`, `Concretes/Services/{Marketplace,Website,Cargo,Erp/Nebim}`, `ServiceRegistration.cs` (`AddExtensionServices`) |

**Kuralları:**
- `Extension.Domain`, `Domain` ve `Ai.Domain`'e bağımlıdır (`BaseEntity` + `Company`/`User`/`Conversation`/`Message` navigation'ları).
  Ters yön **yasak**: `Domain` entity'leri extension tiplerine navigation tutmaz, yalnızca FK (`ExtensionId`) taşır
  (`AiToolGap`, `Company`, `Message`). İlişki `OnModelCreating` içinde
  `HasOne<ExtensionDefinition>()` / `WithMany()` ile kurulur.
- Extension tabloları **aynı veritabanında** ve **tek `AIMessageDbContext`** içinde map'lenir; ayrı DbContext yoktur.
  Bu yüzden `Persistance` → `Extension.Domain` + `Extension.Application` referansı verir.
- `Extension.Persistance` repository implementasyonları `Persistance`'taki `Repository<T>` ve `AIMessageDbContext`'i kullanır.
- AI chat (`Ai.Persistance`) extension'lara **yalnızca `Extension.Application` interface'leri üzerinden** erişir
  (`IMarketplaceToolRouter`, `INebimToolRouter`, `IExtensionRequestLogService` …); somut sınıf kullanımı **yasak**.
- Extension cevaplarını AI chat kartına çeviren `MarketplaceOrderCardMapper` / `CargoTrackingCardMapper`
  `Ai.Persistance/Concretes/Services/AiChatServices/` altındadır (kart DTO'ları `Ai.Application.DTOs.Ai`),
  çünkü bunları çağıran `AiChatRenderPayloadBuilder` AI chat akışındadır.
- Extension kategorisi metin değil kod tablosudur: `dbo.ExtensionCategories (Code UNIQUE)` ve
  `ExtensionDefinitions.CategoryCode` → FK. Kategori adı extension tanımında tekrar edilmez; kategori CRUD'u
  `CompanyExtensionService` içinde (`api/CompanyExtensions/categories*`), kategori kodu güncellenmez
  (bağlı tanımlar koda FK verir), bağlı tanımı olan kategori silinmez. Migration: `Migrations/Extension/2026-09-20/AddExtensionCategories.sql`.
- Eklentinin bağlantı tipi (API, Webhook, MCP ...) kategoriden ayrı bir eksendir: kategori eklentinin ne olduğunu, tip nasıl
  bağlandığını söyler ve bir eklentinin birden çok tipi olabilir (Ticimax: API + Webhook). Bu yüzden tip kolon değil çapraz
  tablodur: `dbo.ExtensionTypes (Code UNIQUE)` ← `dbo.ExtensionDefinitionTypes (ExtensionId, TypeCode)` (eklenti silinince bağ
  cascade silinir, bağlı eklentisi olan tip silinmez). Tip CRUD'u `CompanyExtensionService` içinde (`api/CompanyExtensions/types*`,
  kod güncellenmez); tanım yanıtında `TypeCodes` (tip sırasıyla), tanım ekleme / güncellemede `TypeCodes` opsiyonel
  (güncellemede null = kayıttaki tipler korunur, boş liste hepsini kaldırır; bilinmeyen kod `EXTENSION_027`). Tip
  sınıflandırmadır; webhook alma aşağıdaki "Eklenti bildirimleri" maddesindedir, MCP aracı çağırma yalnız İkas'ta vardır (bkz. "İkas MCP"). Migration:
  `Migrations/Extension/2026-12-12/AddExtensionTypes.sql` (API'den önce; ilk çalıştırmada bütün eklentilere `api`), menü:
  `Migrations/2026-12-12/AddExtensionTypesMenu.sql` (yalnız Sistem Yöneticisi). Client: `/admin/extension-types`.
- **Eklenti bildirimleri (webhook)** (`Migrations/Extension/2026-12-12/AddExtensionWebhooks.sql`): adres
  `POST api/integrations/{provider}/webhook/{resource}/{token}` (`IntegrationWebhooksController`, `[AllowAnonymous]`), ör.
  `ticimax/webhook/order/…`, `ticimax/webhook/product/…`. Desteklenen sağlayıcı / tür `ExtensionWebhookCodes.SupportedResources`
  (bugün ticimax: order, order-created, product, payment, transfer-notice; ikas: order, product, stock; shopify: order, order-created, product, stock); yeni tür = koda eklemek + işleyen. Bildirim kimliği **şirketin eklenti bağlantısına**
  aittir, uygulamaya değil: `dbo.CompanyExtensionWebhooks` (bağlantı başına tek; `Token` 40 karakter ve `UserName` bütün
  şirketlerde tekil, şifrenin yalnız SHA-256 özeti; bağlantı silinince cascade). Bağlantı adresteki anahtardan bulunur;
  gövdede `user` / `pass` gelirse onlar da tutmalıdır (Ticimax'in gövde biçimi belgelenmemiş). Gövde
  `WebhookRequestReader` (Api) ile okunur: JSON ya da form, `data` nesne / liste / JSON metni / yoksa kök (liste `ExtensionWebhookData.Records` ile okunur); kayda giden veriden
  şifre ve kişisel alanlar (e-posta, telefon, adres) her derinlikte çıkarılır. Her bildirim `dbo.ExtensionWebhookEvents`'e
  yazılır (1 uygulama aldı, 2 alan yok, 3 iletilemedi, 4 reddedildi: adres doğru ama kullanıcı adı / şifre hatalı, hangisinin tutmadığı ve uzunluğu `ResultMessage`'da, değerler yazılmaz —
  `Migrations/Extension/2026-12-13/AddExtensionWebhookRejectedStatus.sql`, API'den önce; adres anahtarı bilinmeyen istek
  şirketi bulunamadığı için kaydedilmez; 30 günden eskiler en fazla saatte bir silinir) ve o sağlayıcı + türü
  işleyen `IExtensionWebhookHandler`'lara verilir: uygulama kendi katmanında uygular ve DI'a ekler (Otomasyonlar: `TicimaxSmartAlertWebhookHandler` / `IkasSmartAlertWebhookHandler` / `ShopifySmartAlertWebhookHandler`; E-Ticaret SMS:
  `TicimaxOrderSmsWebhookHandler` / `IkasOrderSmsWebhookHandler` / `ShopifyOrderSmsWebhookHandler`; Web Sitesi AI Asistanı ürün: `TicimaxStorefrontProductWebhookHandler`, ödeme / havale: `TicimaxStorefrontPaymentWebhookHandler`; WMS sipariş: `TicimaxWmsOrderWebhookHandler` / `IkasWmsOrderWebhookHandler` / `ShopifyWmsOrderWebhookHandler`, WMS ürün: `TicimaxWmsItemWebhookHandler` / `IkasWmsItemWebhookHandler`; yalnız firma veritabanı olan ve o mağazanın aktarımı açık, yöntemi Webhook olan şirkette (`WmsTransferWebhookGate`); yöntemi şirket RAFTAKİP → Ayarlar'dan seçer). Bir uygulama hata verirse diğerleri yine alır; yanıt 200 (işleyen yoksa da),
  bilinmeyen adres 404 (`EXTENSION_033`), anahtar / kullanıcı adı / şifre hatası 401 (`EXTENSION_034`). Panel:
  `GET api/CompanyExtensions/{id}/webhook` (anahtar, kullanıcı adı, son bildirim, bugünkü sayı; bildirim gönderemeyen
  eklentide `isSupported` false) ve `POST …/{id}/webhook/generate` (anahtar ve kullanıcı adı ilk seferde oluşur ve kalır,
  her çağrı yeni şifre, şifre yalnız bu yanıtta; bildirim gönderemeyen eklentide `EXTENSION_035`). Değiştirilen her şifre 24
  saat daha kabul edilir (`ExtensionWebhookCodes.OldPasswordHours`, `dbo.CompanyExtensionWebhookOldPasswords`,
  `Migrations/Extension/2026-12-13/AddExtensionWebhookOldPasswords.sql`, API'den önce; art arda yenilemede hepsi kendi süresince):
  sitedeki satırlar güncellenene kadar bildirim kesilmez. Site eski şifreyi gönderirse kaydın `ResultMessage`'ında yazar ve
  bilgi yanıtında `oldPassword` (`validUntil`, `lastUsedDate`) döner, kart uyarır; şirket erişimi
  serviste `ICompanyAccessService` ile. Client'ta ortak kart: `app-extension-webhook-card` (adresler client'ta dış API
  adresiyle kurulur, `environment.publicApiBaseUrl`).
  - **Adresi sitenin API'sinden kendimiz kaydeden sağlayıcı (bugün ikas ve Shopify, `ExtensionWebhookCodes.AutoRegisteredProviders`;
    ikas 2026-12-16, Shopify 2026-12-21):** müşteri panelde bir şey yapmaz, kullanıcı adı / şifre yoktur (kimlik yalnız adresteki anahtar). Uygulama
    `IExtensionWebhookService.SubscribeAsync(companyId, companyExtensionId, resources)` çağırır: anahtar yoksa oluşur, adresler
    dış API adresiyle kurulur (`ExtensionWebhooks:PublicApiBaseUrl`, yoksa `https://hubapi.raftakip.com/api`; yerel API'den
    çağrılsa da canlının adresi, veritabanı ortak) ve sağlayıcının `IExtensionWebhookSubscriber`'ına verilir
    (`IkasWebhookSubscriber`: `listWebhook` ile bakar, eksik scope'ları `saveWebhook` ile ekler, sonra yeniden okuyup doğrular;
    order → `store/order/created|updated`, product → `store/product/created|updated`, stock → `store/stock/created|updated`;
    `ShopifyWebhookSubscriber`: `webhookSubscriptions` ile bakar, eksik konuyu `webhookSubscriptionCreate` ile ekler (`uri`; sürüm
    `uri`'yi tanımazsa eski `callbackUrl`), sonra yeniden okuyup doğrular; order-created → `ORDERS_CREATE`, order → `ORDERS_UPDATED`
    + `ORDERS_CANCELLED`, product → `PRODUCTS_CREATE` + `PRODUCTS_UPDATE`, stock → `INVENTORY_LEVELS_UPDATE`; özel uygulamada
    `read_orders`, `read_products`, `read_inventory` izni gerekir, ret mesajında yazılır).
    Site reddederse `EXTENSION_037` (502). Bilgi yanıtında `isAutoRegistered` true döner; kart adres / şifre göstermez.
    ikas'ın gövde biçimi belgelenmemiştir: `data` JSON metni olarak gelir, `WebhookRequestReader` açar; ikas 200 dışı yanıtta
    3 kez yeniden dener. Shopify'ın gövdesi kökte REST JSON'udur (sipariş / ürün nesnesi; stokta yalnız `inventory_item_id`);
    kayda yazılırken `contact_email`, `address1` / `address2`, `browser_ip` de çıkarılır. Yeni sağlayıcı = `AutoRegisteredProviders` + `SupportedResources` + subscriber.
- `CompanyExtensionsController`'da bütün şirketlerde ortak olan kayıtları (kategori, tip, ayar kategorisi, tanım, ayar alanı,
  AI aracı) değiştiren uçlar `[SystemAdminRequired]`; okuma uçları oturumlu herkese açık. Şirketin kendi eklenti kaydı ve
  ayarları `EnsureCompanyAccessAsync` ile o şirketin kullanıcısına açıktır. Yeni ortak tanım ucu eklenirse attribute konur.
- Extension ayar alanları kategorilidir: `dbo.ExtensionSettingCategories (Code UNIQUE)` → `ExtensionSettingDefinitions.CategoryCode` FK
  (`connection` Bağlantı Bilgileri, `automation` Otomasyon ...; kategori tüm extension'lar için ortaktır). CRUD `CompanyExtensionService`
  içinde (`api/CompanyExtensions/setting-categories*`); kod güncellenmez, bağlı alanı olan kategori silinmez.
  Migration: `Migrations/Extension/2026-09-22/AddExtensionSettingCategories.sql`.
- Arka plan işinin şirket bazında açılıp kapanması: iş parametresi (`BackgroundJobSettingDefinitions`) extension ayar tanımına
  `dbo.BackgroundJobExtensionSettings` çapraz tablosuyla **Id üzerinden** bağlanır (kodda ayar anahtarı aranmaz). Şirketin değeri:
  bağlı ayarın `CompanyExtensionSettings` değeri → ayar tanımının varsayılanı → iş parametresi → appsettings
  (`IBackgroundJobExtensionSettingService.ResolveCompanyValuesAsync`). `MARKETPLACE_QUESTION_SYNC.IsCompanySyncEnabled`'ın bağı
  yoktur: eklentideki `question_sync_enabled` ayarı 2026-12-16'da kaldırıldı, geri eklenmez. Değeri true'dur: Soru & Cevap
  lisansı süren bütün şirketlerin soruları çekilir, otomatik cevaplama kapalı olsa da; açık olan şirkette otomatik cevaplama
  işi ayrıca cevaplamadan önce çeker (`SyncBeforeAnswer`). Bağ yönetimi: `api/background-jobs/{code}/setting-definitions/{key}/extension-settings`.
- `ExtensionDefinition.Mention` alanının okunma biçimi `Extension.Application/ExtensionMentionAliases.cs`
  içindedir; hem AI chat (`AiChatExtensionResolver`) hem de `ExtensionFunctionToolService` aynı
  çözümlemeyi kullandığı için sözleşme katmanında tutulur.

---

### 5.7 Sipariş Takip Katmanları (OrderTracking.Domain / OrderTracking.Application / OrderTracking.Persistance)

**Amacı**: Sipariş Takip & İade uygulaması (müşteriye açık sipariş takip ekranı, sipariş bağlantıları, kullanım verileri,
e-ticaret sitesi sağlayıcıları, iade talepleri, iade kuralları, takip ekranı ayarları, sipariş gönderisi) kendi üç projesindedir.
2026-12-15'te Extension'dan ve WMS'ten taşındı; uçlar, DTO'lar ve tablolar değişmedi, sınıf adlarındaki `Wms` öneki (ör.
`WmsReturnClaimService`) yanıt şemalarının adı değişmesin diye kaldı. Tablo adlarındaki önek 2026-12-22'de kaldırıldı
(`ReturnClaims`, bkz. 5.8); sınıf adları yine değişmedi.

| Proje | Konum | İçeriği |
|-------|-------|---------|
| `OrderTracking.Domain` | `Core/OrderTracking.Domain/` | `OrderTrackingLink`, `OrderTrackingUsageEvent` |
| `OrderTracking.Application` | `Core/OrderTracking.Application/` | `DTOs/` (sipariş, iade formu, değişim, hediye çeki, öneri, bağlantı, kullanım), `DTOs/Return/` (iade talebi, kargo, kural, rapor, takip ekranı ayarları), `DTOs/OrderShipment/`, `Repositories/`, `Services/` (`IOrderTracking*`, `IOrderReturn*`, `IOrderExchangeProvider`, `IOrderGiftVoucherProvider`, `IOrderRecommendation*`, `IOrderShipmentSourceService`, `IWmsReturnClaim*`, `IWmsOrderTracking*`, `IWmsReturnCatalogService`, `IWmsOrderShipmentService`) |
| `OrderTracking.Persistance` | `Infrastructure/OrderTracking.Persistance/` | `Concretes/Repositories/`, `Concretes/Services/` (+ site başına `Providers/`), `Concretes/Services/{Return,Queries,OrderShipment}/` (iade talepleri, takip ekranı ayarları, sipariş gönderisi), `OrderTrackingServiceRegistration.cs` (`AddOrderTrackingServices`) |

**Kuralları:**
- Ayrı DbContext yoktur. Bağlantı ve kullanım tabloları `AIMessageDbContext`'tedir (`Persistance` → `OrderTracking.Domain`
  bunun içindir). İade ve takip ekranı tabloları (`dbo.ReturnClaim*`, `dbo.OrderTrackingSetting*`, `dbo.OrderShipments`…)
  `WmsHubDbContext`'tedir (ana veritabanı, bkz. 5.8): entity'leri, EF konfigürasyonları ve tablo başına CRUD'ları (`api/wms/return-claims` …) WMS
  üreteçleri (`generate-entities.py`, `generate-api.py`) üretir ve `Wms.*`'ta kalır; el yazımı iş mantığı buradadır.
- `OrderTracking.*` Extension'ı kullanır (site / kargo / SMS servisleri, `ExtensionDefinition`); Extension sipariş takibi **bilmez**:
  `Extension.*` → `OrderTracking.*` referansı **yasak**. Yeni sipariş takip sözleşmesi Extension'a değil buraya yazılır.
- `OrderTracking.*` WMS'i kullanır (`WmsHubDbContext`, üretilmiş repository'ler, sıra üreteci, işlem günlüğü); WMS sipariş takibi
  **bilmez**: `Wms.*` → `OrderTracking.*` referansı **yasak**. Yeni iade / takip ekranı servisi WMS'e değil buraya yazılır.
- `AddOrderTrackingServices`, `AddPersistanceServices` / `AddWmsServices` / `AddExtensionServices`'ten sonra çağrılır.
- Uçlar `Api/Controllers/OrderTracking/`'tedir (`/order-tracking/...`).

---

### 5.8 Firma Veritabanları (WMS verisi şirket başına ayrı veritabanında)

- **Ana veritabanı (`BgzHub`) tektir:** kullanıcılar, roller, menüler, lisanslar, uygulamaların tabloları ve firma
  veritabanlarının rehberi (`dbo.CompanyDatabases`). **WMS verisi şirketin kendi veritabanındadır**
  (`BgzFirma_<Ad>_<şirket kimliğinin ilk 8 hanesi>`); bir firmanın yükü ve kilidi ötekini etkilemez.
  - **WMS verisi yalnız firma veritabanında durur, ana veritabanına düşülmez.** Rehberde aktif (`Status = 1`) kaydı olmayan
    şirkette WMS kapalıdır: API 409 (`AppErrors.CompanyDatabaseMissing`) döner; arka plan işi o şirketi atlar, işlem günlüğü
    yazılmaz. `0` hazırlanıyor, `2` bakımda: API 503 (`AppErrors.CompanyDatabaseSuspended`) döner.
  - **Tablo, anahtar ve indeks adları `Wms` öneksizdir** (`WmsItems` → `Items`): firma veritabanında ve ana veritabanındaki
    sipariş takip tablolarında (2026-12-22'den beri, kullanıcı isteği; `WmsReturnClaims` → `ReturnClaims`). Entity ve sınıf
    adları değişmez: yapılandırma (üretilmiş) `ToTable("Wms…")` yazar, iki bağlam da adı modelde çevirir
    (`WmsFirmTableNames`), araç da aynı kuralla kurar. Elle yazılan SQL'de tablo adı sabit yazılmaz, modelden alınır
    (`DbSet.EntityType.GetTableName()`, örnek `WmsCodeSequenceService`); yazılması gereken script (gömülü açılış scriptleri)
    öneksiz adı yazar.
  - Rehberi `ICompanyDatabaseDirectory` okur (60 sn bellekte). `ServerName` boşsa firma veritabanı ana sunucudadır.
- **İki bağlam vardır: `WmsDbContext` isteğin şirketinin veritabanına, `WmsHubDbContext` her zaman ana veritabanına
  bağlanır; ikisinde de adlar öneksizdir.**
  - **Ana veritabanında WMS'in firma tabloları yoktur** (2026-12-18'de kaldırıldı:
    `Migrations/Wms/2026-12-18/DropFirmTablesFromHub.sql`). Yalnız sipariş takip tabloları (`ReturnClaim…`,
    `OrderTrackingSetting…`, `OrderTrackingPromotions`, `BeforeReturnClaim…`, `AfterReturnClaim…`, `OrderShipments`) kalır;
    `Wms` önekleri 2026-12-22'de kaldırıldı (`Migrations/Wms/2026-12-22/RenameHubOrderTrackingTables.sql`, ardından
    yayından sonra `DropHubOrderTrackingSynonyms.sql`; kargo numarası sayacı da `dbo.OrderShipmentReferenceNumbers`). Yeni
    sipariş takip tablosu öneksiz açılır, entity'si `Wms…` adını alır (`WmsHubEntities` entity adına bakar). `CompanyId` taşımayan ortak
    tanımlar (il, ülke, para birimi…) de firma veritabanından okunur; ana veritabanındaki eski kopyaları (59 tablo) ve WMS'in
    sayaç tablosu (`WmsCodeSequences`) 2026-12-19'da kaldırıldı (`Migrations/Wms/2026-12-18/DropCommonTablesFromHub.sql`). Ana veritabanındaki
    tabloları `WmsHubEntities` söyler (yalnız sipariş takip adları); aynı kural `generate-api.py` → `is_hub` ve
    `tools/company-db`'de durur, üçü birlikte değişir. `CreateWmsDatabase.sql`, `CreateWmsViews.sql` ve
    `ResetWmsDatabase.sql` ana veritabanında çalışmaz (korumalıdır).
  - **Sipariş Takip & İade ayrı bir uygulamadır (Ticimax): hiçbir tablosu ve kaydı firma veritabanına girmez**, ortak tanım
    kopyası olarak da (`ReturnClaimStatus` dahil). WMS bu tanımları okuyacaksa `WmsHubDbContext` ile okur; firma
    veritabanında onlara yabancı anahtar kurulmaz. İade talebi numarasının (`1-RC-{sıra}`) sayacı sipariş takibin kendi
    tablosudur: `ReturnClaimSequences` (şirket başına satır, kilitli okunur; sıradaki numara kullanılmışsa en büyük
    numaradan devam edilir, `WmsReturnClaimService.NextClaimNumberAsync`).
  - `OrderTracking.*` yalnız `WmsHubDbContext` kullanır; şirketin ürün kataloğuna `WmsCompanyCatalog` ile bakar (firma
    veritabanı yoksa `Has` `false` döner, katalog boş sayılır). Sistem
    kullanıcısı (`WmsSystemUserProvider`) ana veritabanından okunur.
  - Ortak tanımlar her firma veritabanında ve şablonda durur (yabancı anahtarlar ve join için). Seçim listesi uçları
    (`api/wms/city`, `api/wms/communication-types` …) isteğin firma veritabanından okur. Bütün firmalarda değişecek tanım
    ekrandan değil script ile değişir: `Update-CompanyDatabases.ps1` firmalara ve şablona basar (uçların yazması Sistem
    Yöneticisi'nindir ve yalnız isteğin firma veritabanına yazar).
- **Şirketi `IWmsTenantScope` seçer; bir DI scope tek veritabanına bağlanır.** Varsayılan token'daki kullanıcının şirketidir
  (`Program.cs`'teki ara katman). Başka şirket adına gelen isteği erişim filtreleri (`CompanyAccessRequired`,
  `WmsRecordAccessRequired`) erişimi doğruladıktan sonra seçer.
  - Arka plan işi ve giriş istemeyen uç şirketi kendisi seçer: şirket başına `IServiceScopeFactory.CreateScope()` +
    `Use(companyId)` (örnek: `WmsOrderSyncService.SyncAllAsync`, `WmsOperationLogService`). Bütün şirketleri tek scope'ta
    dolaşan WMS kodu yazılmaz; bağlantı açıldıktan sonra başka veritabanına geçmek hata verir.
  - WMS tablolarından ana veritabanı tablolarına (ve tersine) yeni yabancı anahtar ya da join eklenmez. Firma veritabanında
    `Users`, `Companies`, `ExtensionDefinitions` ana veritabanına bakan eş anlamlılardır (synonym); yalnız aynı sunucuda çalışır.
- **Firma veritabanı şablondan açılır: `BgzFirma_Sablon`** (aynı sunucuda; tablolar, anahtarlar, görünümler, eş
  anlamlılar ve ortak tanımların verisi; şirket verisi yoktur). Araçlar `tools/company-db`'dedir, ortak kodu
  `CompanyDb.Common.ps1`'dir.
  - `New-CompanyDatabase.ps1 -CompanyId <kimlik>` şablondan veritabanını ve rehber kaydını (`Status = 0`) açar. Şirketin
    verisi kopyalanmaz, firma boş başlar. `-Activate` şirketi yeni veritabanına geçirir; geçiş yalnız kullanıcı isteyince
    yapılır.
  - `Update-CompanyDatabases.ps1 -ScriptPath <script>` yeni WMS tablosunu, kolonunu ya da ayar tanımını rehberdeki bütün
    firma veritabanlarına ve şablona basar (script idempotent yazılır; `-WhatIf` önce hedefleri gösterir). Ana veritabanına
    basmaz, sipariş takip tablosuna dokunan scripti reddeder: o script yalnız BgzHub'a basılır.
  - Şablon yeniden kurulacaksa `New-TemplateDatabase.ps1 -FromDatabase <firma veritabanı>` onu bir firma veritabanının
    şemasından ve ortak tanımlarından açar (adı rehberde kayıtlı olamaz; şirket satırı taşımadığı denetlenir).
  - Sıfırdan sunucu kurulumu (ne firma veritabanı ne şablon varken) henüz yazılmadı; `CreateWmsDatabase.sql` ana
    veritabanına basılmaz, üreteçlerin kaynağıdır.
- **Stok yalnız stok motorundan değişir (`IWmsStockService`, `WmsStockService`).** Hareket kaydı (`WmsStock`,
  `WmsShelfTransactions`) ile anlık stok (`WmsWarehouseStock`, `WmsShelfStock`) aynı işlemde yazılır; çağıranın açık işlemi varsa
  (belge + stok) onun içinde çalışır. Eksi stok deponun `PermitNegativeStock`'u açık değilse engellenir; raflı depoda raf vermeden
  çıkış ve rafa yerleştirme rafsız stoktan (depo stoğu − rafların toplamı) düşer. Anlık stok satırları ham sorguyla kilitlenir
  (`UPDLOCK, HOLDLOCK`). Mal kabul, toplama, sevk, iade, sayım bu servisi çağırır; bu tablolara başka kod yazmaz.
  - Üretilmiş uçlardan stok tabloları (`api/wms/stock`, `shelf-stock`, `shelf-transactions`) yalnız okunur: `generate-api.py` →
    `READ_ONLY` (depo stoğu da listede). Yeni stok tablosu oraya eklenir.
- **Raf işlemleri fiştir, Raf Takip panelindeki "Depo (Raf Takip)" menüsü gibi (kullanıcı isteği, 2026-12-21): RAFTAKİP → Raf Takip
  (`IWmsShelfProcessService`, `api/wms/shelf-processes`; firma tabloları `ShelfProcesses` / `ShelfProcessLines`).** Menü başına bir
  işlem: Rafa Ürün Ekle (CI), Raftan Ürün Çıkar (CO), Raf Sayımı Komple (C) / Ürün Bazında (CP), Raf Sıfırla (CR), Raflar Arası
  Transfer (ST), İptal/İade/Değişim Yerleştirme (OCI), Mağaza Depoları Arası Transfer (SWT), Merkeze İade (SR), Mağaza Transfer
  İrsaliyesi (S). İşlemlerin ekranda neyi gösterdiği ve stoğa ne yaptığı `WmsShelfProcessCatalog`'tadır; yeni raf işlemi oraya,
  `MenuUrls.WmsShelf…`'a ve client'taki `shelf-process-pages.ts`'e eklenir, serviste koda göre `if` yazılmaz (`Kind`'a bakılır).
  - Fiş başlıkla açılır (depo, hedef depo, açıklamalar, "Depo stoğuna işle"), satırı raf + barkod + miktar okutularak eklenir ve
    **okutulan satır stoğa hemen yazılır**; satır silinince geri alınır. Sayımda stok "İşlemi Tamamla"da sayıma eşitlenir (C okutulan
    rafın sayılmayan ürünlerini sıfırlar, CP yalnız okutulan ürünlere bakar); depolar arası transferde satır raftan alınır, depo
    stoğu tamamlanınca hedef depoya geçer (`TRF`). Tamamlanan fiş değişmez. Numara `1-RF-{n}` (`ShelfProcess` sekansı).
  - Yetki işlemin menüsündendir: liste ve kayıt uçları işlem koduna, fiş uçları fişin işlemine göre `IsUserAuthorizedMenuAsync` sorar.
- **Toplama ve paketleme okutma ekranlarıdır ve her okutma stok motoruna hemen yazılır:** toplama emri + toplama
  (`IWmsPickingOperationService`, `api/wms/picking-orders`), paketleme (`IWmsPackingService`, `api/wms/packing`); raf / ürün
  sorgusu ve toplu raf açma `IWmsShelfOperationService`'tedir (`api/wms/shelf-operations`). Ortak okumalar `WmsOperationLookup`'tadır.
  Yetki menüdendir (`MenuUrls.WmsPickings` / `WmsPicking` / `WmsPacking`, toplu raf `WmsShelves`).
  - **Stok kesin ayrılmaz (Raf Takip gibi, ayırma tablosu yok):** toplanabilir adet = raf stoğu − açık emirlerde o raftan
    toplanmayı bekleyen adet (`WmsPickingLines`: istenen − toplanan, durumu "bulunamadı" olmayan). Emir açılırken siparişin bütün
    ürünleri yetmeli; satırlar rafın `PickSequence`'ına göre raflara bölünür.
  - Sipariş durumları depoda ilerler: emir açılınca toplanıyor (2), emir bitince bütün ürünleri toplanan toplandı (3), paketleme
    masasında tamamlanınca paketlendi (4). Kanaldan gelen yeni / onaylandı bu üç durumu geri almaz (`WmsOrderImportService` →
    `IsWarehouseStatusKept`). Eksiği kalan sipariş toplanıyor'da kalır, kalan adediyle yeniden toplanabilir listesine düşer.
  - Toplanan ürün raftan sepete taşınır (raf stoğu düşer, depo stoğu durur: rafsız stok); paketlemede sipariş tamamlanınca depo
    stoğundan sevk (`ORD`) olarak düşer. Siparişin emirdeki gözü (`Slot`) sipariş numarası sırasıdır: ayrıştırma rafı / paketleme
    ekranındaki numara. Fatura, kargo etiketi ve kanala "paketlendi" bildirimi henüz yoktur.
- **Stok ekleme / çıkarma ve depolar arası transfer fiştir (Nebim iç fişi, `InnerHeaders` / `InnerLines`; kullanıcı isteği,
  2026-12-21): RAFTAKİP → Depo İşlemleri (`IWmsInnerDocumentService`, `api/wms/inner-documents`).** Fiş satırlarıyla tek seferde
  kaydedilir, tamamlanmış açılır ve aynı işlemde stok motoruna yazılır (giriş / çıkış `INN`, transfer `TRF`: çıkış + giriş
  satırı); bir satır yetmezse hiçbiri yazılmaz. İşlem tipleri `InnerProcess`'ten gelir (stoğu etkileyen, aktif; `LINK` /
  `ULINK` açılmaz). Uçlar türe göre ayrıdır (`stock-in` / `stock-out` / `transfers`), yetki menüdendir (`MenuUrls.WmsStockIn` /
  `WmsStockOut` / `WmsWarehouseTransfers`). **Fiş yalnız depo stoğunu değiştirir, raf seçilmez (kullanıcı isteği, 2026-12-21):**
  stok motoruna `WmsStockPostRequest.WarehouseOnly` ile yazılır, raflı depoda çıkış depo stoğunun tamamına bakar (rafsız stoğa
  değil), raflar değişmez; raf stoğu Raf Takip işlemleriyle düzeltilir. Kaydedilen fiş değişmez; iptal / ters kayıt henüz yoktur.
- **Ürün ve sipariş aktarımını şirket kendisi açar / kapatır (kullanıcı isteği, 2026-12-20): RAFTAKİP → Ayarlar (`/wms/settings`,
  `api/wms/transfers`, `IWmsTransferService`, yetki `MenuUrls.WmsSettings`).** Seçim mağaza başına `WmsSyncStates.IsEnabled`'dır
  (EntityType: sipariş 1, ürün 3); **satırı olmayan mağaza kapalıdır**. `WMS_ITEM_SYNC` / `WMS_ORDER_SYNC` işleri platformda açık durur,
  yalnız açık mağazaları tarar; yeni aktarım türü (ör. iade) aynı yapıyla (`WmsTransferService.Transfers`) eklenir.
  - Veri çekilebilecek mağazaları tek yerden `WmsSourceStoreReader` okur; bağlantı testi geçmeyen mağaza taranmaz ve açılamaz.
  - Ürün kartı yalnız e-ticaret sitesinden gelir (Ticimax, ikas, Shopify; `WmsItemSyncJob.SiteProviders`). Açılan mağazada önce bütün
    kartlar parça parça okunur (`IWmsItemSourceAdapter.FetchCatalogPageAsync`, kalınan sayfa `SyncCursor`'da, `WmsItemCatalogCursor`),
    sonra yeni ve değişen kartlar gelir; sınıra takılan pencere yarıya bölünür, ürün atlanmaz. Durum satırı `ExecuteUpdate` ile
    yazılır: kart aktarımı bağlamın izlediği kayıtları temizler.
  - Açılan mağazanın siparişleri son `InitialLookbackDays` günden başlar; uzun süre kapalı kalan mağazada da öyledir.
  - **Aktarım yöntemi mağaza ve tür başına tektir (kullanıcı isteği, 2026-12-21): `WmsSyncStates.TransferModeCode` (`WmsSyncSource`:
    1 Arka plan servisi, 2 Webhook, 3 Manuel; varsayılan 1).** Tek değer olduğundan iki yöntem aynı anda açık olamaz; ayrı aç / kapa
    ayarı yazılmaz (eski `OrderSync.WebhookEnabled` kalktı, tanımı pasif). Arka plan işi Webhook / Manuel mağazayı yalnız
    `RunRequestedDate` doluyken tarar ("Şimdi Aktar" ya da Webhook'a geçişte ilk aktarım); aktarım bitince boşaltılır. Webhook
    bildirimini yalnız yöntemi Webhook olan açık mağaza işler (`WmsTransferWebhookGate`). Webhook'u olmayan site / tür Webhook
    seçemez: `WmsTransferService.SupportsWebhook` `ExtensionWebhookCodes.SupportedResources`'a ve Wms.Persistance'ta o site + türü
    işleyen `IExtensionWebhookHandler`'a birlikte bakar (Shopify'ın ürün / stok bildirimi yalnız Otomasyonlar içindir); ikas'ın adresleri Webhook seçilince kaydedilir
    (`IExtensionWebhookService.SubscribeAsync`).
  - Ürün bildirimi kuyruğa alınır (`WmsItemWebhookQueue` → `WmsItemWebhookWorker`), ürün site numarasıyla yeniden okunur
    (`IWmsItemSourceAdapter.FetchByProductIdAsync`, `IWmsItemSyncService.ImportByProductIdAsync`). API yeniden başlarken kuyrukta
    kalan bildirim kaybolur; "Şimdi Aktar" toplar.
  - **Ürün aktarımının sonucu kaydedilir: Ürünler → Ürün Aktarımları (`/wms/item-transfers`, `api/wms/item-transfers`, yetki
    `MenuUrls.WmsItemTransfers`).** Ürün başına son sonuç `WmsItemTransfers` (aktarıldı / uyarıyla / aktarılamadı + neden,
    `WmsItemTransferRecorder`; webhook dahil her yol yazar), servisin mağaza başına çalışmaları `WmsItemTransferRuns` (yalnız ürün
    okunan tur, 90 gün). Yeni ürün aktarım yolu sonucu recorder'la yazar.
  - Ticimax tarihleri Türkiye saatiyle tutar: tarih aralığı `WmsTime.UtcToTurkey` ile sorulur.
- **RAFTAKİP ürün kartı (kullanıcı isteği, 2026-12-20): liste ürün kodu başınadır, detayın sekmeleri varyant bazındadır.** Kart uçları
  `api/wms/items/{id}/…` (`WmsItemCardController`, `[WmsRecordAccessRequired(typeof(WmsItem))]`, menü `MenuUrls.WmsItems`), şirket
  tanımları `api/wms/item-definitions/…` (`form-options`, `items/create`, `items/search`; fiyat tipi, hiyerarşi ve benzerlik tipi kendi
  menüsüyle: `WmsPriceTypes`, `WmsProductHierarchy`, `WmsItemSimilarityTypes`). Servisler `Wms.Persistance/Concretes/Services/Items/`.
  Ürün detayında depo stoğu ve son siparişler gösterilmez (kullanıcı kararı).
  - Rotadaki alt kaydın kimliği (`variantId`, `barcodeId`, `imageId`, `priceId`, `noteId`, `similarityId`) erişim denetimine girmez;
    servis kaydın o ürüne ait olduğunu (şirket + ürün kodu) kendisi denetler (`WMS_ITEMCARD_026`). Yeni alt kayıt ucu da böyle yazılır.
  - Fotoğraf: `WmsItemImages.SourceProvider` boşsa fotoğraf elle eklenmiştir. Ürün aktarımı yalnız site satırlarını yeniler; elle
    eklenen fotoğrafı silmez, sırasını ve kapağını değiştirmez.
  - Fiyat: `WmsItemBasePrices`, fiyat tipi + ürün + renk + beden + tarih başına tek satır; boş renk / beden ürün genelidir, ekranda en
    özel eşleşme geçerlidir. **Ürün aktarımı sitenin fiyatını varyant bazında `SATIS` (ödenen, indirimliyse indirimli) ve `LISTE`
    (indirimsiz) tiplerine KDV dahil yazar;** yalnız fiyat değişince bugünün (Türkiye) tarihiyle satır açar
    (`WmsItemPriceWriter.WriteIfChangedAsync`), "var olanı güncelle" kapalıysa yalnız fiyatı olmayan varyanta yazar. Elle girilen
    `SATIS` / `LISTE` fiyatının yerine site fiyatı değişince yenisi geçer; sitenin dokunmayacağı fiyat başka tipe girilir.
  - Fiyat tipleri ve benzerlik tipleri firma veritabanında şirket başına SQL ile değil, API ile ilk kez açılır (`WmsItemDefaults`:
    form seçenekleri okunurken, ilk fiyatlı kart aktarılırken).
  - Hiyerarşi Nebim'deki gibidir: 10 seviye; seviye adları `WmsProductHierarchyLevelName`, değerler `WmsProductHierarchyLevel(+Desc)`,
    ürün dalın kimliğini (`WmsItems.ProductHierarchyId` → `WmsProductHierarchy`) taşır, seçilen dal yoksa açılır. Adı olmayan seviyenin
    altı adlandırılamaz (`WMS_ITEMDEF_005`).
  - Benzer ürünler `WmsItemSimilarities`'tedir (ürün kodu bazında, tip `WmsItemSimilarityType`); karşılıklı eklenince ters satır da
    yazılır, silinince ikisi de silinir.
  - Yıkama talimatı Nebim'in tekstil bakım yapısıdır (kullanıcı isteği, 2026-12-21; `Migrations/Wms/2026-12-21/3_AddTextileCare.sql`):
    grup `WmsTextileCareSymbolGr(+Desc)` ve sembol `WmsTextileCareSymbol(+Desc)` ortak tanımdır (resim `VARBINARY`, kayıtlar Nebim'den),
    hazır talimat `WmsItemTextileCareTemplate(+Desc, Symbols)` ve ürünün talimatı `WmsItemTextileCareSymbols` şirketindir. Ürünün
    talimatı ürün + renk (boşsa bütün renkler) + ülke (varsayılan TR) + grup başına tek semboldür; `POST items/{id}/textile-care` bir
    renk + ülke talimatını bütün olarak değiştirir (`WmsItemTextileCareService`). Resimler `item-definitions/textile-care-symbols`'tan
    data URL olarak döner, ürün detayında yalnız kodlar ve adlar vardır. Hazır talimatların ucu / ekranı henüz yoktur.
  - Varyant silinmeden önce barkod, stok, raf stoğu, sipariş ve toplama satırı aranır; kullanılıyorsa silinmez (`WMS_ITEMCARD_025`).

## 6. Middleware & Hata Yakalama Yapısı

### Pipeline Sırası
```
Request
  → ExceptionHandlingMiddleware (en dış katman — her şeyi sarar)
    → RequestLoggingMiddleware (istek/yanıt loglama)
      → UseAuthentication
        → UseAuthorization
          → Controller (iş mantığı)
          ← Response
        ← Auth check
      ← Duration log
    ← Hata yakalanırsa: AppLogs'a yaz + ApiResponse.Fail dön
  ← JSON response
```

### ExceptionHandlingMiddleware (Detaylı)

**Görevleri:**
1. `try/catch` ile pipeline'ı sarar
2. Exception fırlarsa:
   - `ILogger` ile console'a loglar
   - `ILogService` ile `AppLogs` tablosuna yazar (IP, path, method, query, stacktrace, dönen durum kodu). 500'ün altındaki
     `AppException` beklenen hatadır: `Warning` olarak, stacktrace'siz yazılır
   - Client'a standart `ApiResponse.Fail(...)` döner

**Exception Tipleri ve HTTP Status:**
| Exception Tipi | HTTP Status | Davranış |
|---------------|-------------|----------|
| `AppException` | Exception'daki `StatusCode` | `ErrorCode` + `Message` kullanılır |
| `InvalidOperationException` | 400 Bad Request | Exception mesajı döner |
| `KeyNotFoundException` | 404 Not Found | Exception mesajı döner |
| `UnauthorizedAccessException` | 401 Unauthorized | Sabit mesaj |
| Diğer tüm exception'lar | 500 Internal Server Error | Generic mesaj ("An unexpected error occurred.") |

**Loglama Hatası:**
DB loglama başarısız olursa (`ILogService` null veya DB erişim hatası),
`Console.Error.WriteLine` ile yazılır — **asla** ana exception'ı gizlemez.

**Extension Method:**
```csharp
app.UseExceptionHandling();  // Program.cs'de pipeline'a eklenir
app.UseRequestLogging();
```

### RequestLoggingMiddleware

**Görevleri:**
1. `Stopwatch` başlatır
2. Request bilgilerini loglar: Method, Path, QueryString, IP, ContentType, ContentLength
3. `_next(context)` çağırır (pipeline devam eder)
4. `finally` bloğunda response bilgisi loglar: StatusCode, Duration (ms)

**Kullandığı:** `ILogger<RequestLoggingMiddleware>` (console/file, DB'ye yazmaz)

### AppLogs Tablosu
```
AppLog:
  Id, Level, Message, StackTrace, Source,
  RequestPath, RequestMethod, QueryString,
  StatusCode, UserIp, CreatedDate
```
- `BaseEntity`'den **türemez** (kendi yapısı var)
- `ILogService`: `LogErrorAsync`, `LogWarningAsync`, `LogInfoAsync`, `LogRequestAsync`. Her kayıt kendi scope'undaki context
  ile yazılır; isteğin yarım kalan değişiklikleri log yazılırken kaydedilmez
- **Başarılı istekler yazılmaz.** `RequestAuditMiddleware` yalnız 400 ve üzeri dönen ya da `RequestAudit:SlowRequestMs`'ten
  (varsayılan 3000) uzun süren istekleri `Request` seviyesiyle yazar; `/hubs` bağlantıları yavaş sayılmaz. Hata fırlatan
  isteği yalnız `ExceptionHandlingMiddleware` yazar
- Adres parametreleri loga `LogQueryString.Get(request)` ile yazılır (`access_token`, `password`, `key` vb. maskelenir);
  `request.QueryString` doğrudan loglanmaz
- Süresi dolan kayıtları `APP_LOG_CLEANUP` işi (`AppLogCleanupJob`, günde bir) siler: istekler 7, diğerleri 60 gün; süreler
  Arka Plan Servisleri'nden değişir. Birikmiş kayıtlar için bir kerelik script: `Migrations/2026-12-13/CleanupAppLogs.sql`

### Hata Fırlatma Akışı
```
Service: throw AppErrors.UserNotFound
  ↓
Controller: exception yakalanmaz, yukarı fırlar
  ↓
ExceptionHandlingMiddleware: catch(Exception ex)
  ├── ex is AppException? → StatusCode=404, ErrorCode="USER_001", Message="Kullanıcı bulunamadı."
  ├── AppLogs tablosuna yaz
  └── ApiResponse.Fail(...) dön
```

---

## 7. Standart API Yanıt Formatı

```json
// Başarılı
{
  "isSuccess": true,
  "statusCode": 200,
  "message": "İşlem başarılı.",
  "data": { ... }
}

// Hata
{
  "isSuccess": false,
  "statusCode": 404,
  "message": "Kullanıcı bulunamadı.",
  "data": null,
  "traceId": "0HNK11...",
  "errorCode": "USER_001"
}
```

| Factory Metod | StatusCode | Kullanım |
|--------------|------------|----------|
| `Success(data)` | 200 | GET, PUT sonuçları |
| `Created(data)` | 201 | POST sonuçları |
| `NoContent(message)` | 204 | PUT/DELETE mesajları |
| `Fail(message, code)` | Değişken | Hata yanıtları |
| `NotFound(message)` | 404 | Bulunamadı yanıtları |

---

## 8. Yeni Özellik Ekleme Rehberi

Yeni entity/CRUD eklerken **tam sıra**:

| # | Katman | Dosya | Ne yapılır |
|---|--------|-------|-----------|
| 1 | Domain | `Entities/YeniEntity.cs` | `BaseEntity`'den türet, property'ler + `virtual` navigation |
| 2 | Application | `Repositories/IYeniEntityRepository.cs` | `IRepository<YeniEntity>` extend et |
| 3 | Application | `DTOs/YeniEntity/` | `record` tipi Response, CreateRequest, UpdateRequest |
| 4 | Application | `Services/IYeniEntityService.cs` | DTO tabanlı CRUD metod imzaları |
| 5 | Persistance | `Concretes/Repositories/YeniEntityRepository.cs` | `Repository<T>` + interface implement |
| 6 | Persistance | `Concretes/Services/YeniEntityService.cs` | İş mantığı, mapping, `AppErrors` |
| 7 | Persistance | `Context/AIMessageDbContext.cs` | DbSet + ToTable + FK ilişkileri |
| 8 | Persistance | `ServiceRegistration.cs` | DI kaydı (Repository + Service) |
| 9 | Domain | `Exceptions/AppErrors.cs` | `XxxNotFound` hata tanımı |
| 10 | Api | `Controllers/YeniEntitiesController.cs` | Endpoint'ler, `ApiResponse<T>` wrapper |

### Dikkat Edilecekler
- `CreatedAtAction` → action adından `Async` suffix'i kaldır: `"GetById"` (not `nameof(GetByIdAsync)`)
- Read işlemlerinde `tracking: false` kullan
- Değiştirilip kaydedilecek kaydın sorgusunda iç sorgu (`drafts.Any(...)`) `tracking: false` ile verilmez: EF Core'da iç
  sorgudaki `AsNoTracking` bütün sorguyu izlenmez yapar, `SaveChanges` değişikliği hata vermeden atlar
- Create'de `Id = Guid.NewGuid()`, `CreatedDate = DateTime.UtcNow`, `UpdatedDate = DateTime.UtcNow`
- İlişkili entity'ler tek servis altında toplanabilir (AddressService, AppService pattern'i)

---

## 9. Mevcut Servis Haritası

| Controller | Service | Entity'ler | Notlar |
|------------|---------|-----------|--------|
| `AuthController` | `AuthService` | User, Token | Public (no auth), register sonrası mail |
| `UsersController` | `UserService` | User | |
| `ActiveUsersController` (`api/ActiveUsers`) | `ActiveUserService`, `PresenceTracker` | User | Aktif Kullanıcılar: paneli şu anda açık olan kullanıcılar (bütün şirketler), `[SystemAdminRequired]` `POST list`. Veri tabloda değil bellektedir: oturumu açık her panel sekmesi `/hubs/presence`'a bağlanır, `ReportActivity` ile son hareketi (en çok dakikada bir), `ReportPage` ile açık ekranın adını (route `data.title`; adres ya da kayıt bilgisi gönderilmez) bildirir, birden çok sekmede en son kullanılanın ekranı görünür; API yeniden başlayınca liste boşalır, istemciler kendiliğinden yeniden bağlanır. 5 dk hareketsiz kullanıcı `IsIdle`; 1 dk içinde geri dönen (sayfa yenileme) aynı oturum sayılır. Bellek tek sunucu içindir. Menü: `Migrations/2026-12-13/AddActiveUsersMenu.sql`. Client: `/system/active-users`, bağlantı `PresenceService` (`app.ts`). |
| `CompanyReportsController` (`api/CompanyReports`, `Controllers/Company/`) | `CompanyReportService`, `ICompanyReportSource` | — | Şirket Raporları: uygulamaların şirket şirket kullanımı, `[SystemAdminRequired]`. `POST summary {startDate, endDate}` (Türkiye günü, varsayılan 30, en fazla 366 gün, `COMPANY_REPORT_001`), `GET companies` (ayrıntılı raporlardaki şirket seçimi). **Her uygulama kendi katmanında bir `ICompanyReportSource` yazar** (AI Sohbet, Soru & Cevap, Asistan, İade, SMS, Otomasyonlar): sayıları `CompanyReportMetric` ile tanımlar (ad, açıklama, biçim, iyi yön; ilki ana sayıdır), şirket başına toplamları (`CompanyReportSums`) döner; oran ve ortalama toplamdan hesaplanır, şirket ortalamalarının ortalaması alınmaz. Dönem ve önceki dönem tek gruplu sorguyla okunur, kayıtlar belleğe çekilmez. Bir kaynak hata verirse yalnız o uygulama `IsFailed` olur. Yeni uygulama yalnız kaynağını yazıp kaydeder; servis ve ekran değişmez. Ayrıntılı rapor istekleri isteğe bağlı `CompanyId` alır ve `ICompanyAccessService` ile denetlenir. Menü: `Migrations/2026-12-17/AddCompanyReportsMenu.sql`, client yayınından sonra |
| `RolesController` | `RoleService` | Role | Değiştiren uçlar `[SystemAdminRequired]` |
| `MenusController` | `MenuService` | Menu | Değiştiren uçlar `[SystemAdminRequired]` |
| `RoleMenusController` | `RoleMenuService` | RoleMenu | Rol-Menü ilişkisi; değiştiren uçlar `[SystemAdminRequired]` |
| `RoleUsersController` | `RoleUserService`, `RoleAssignmentAccessService` | RoleUser | Rol-Kullanıcı ilişkisi; kim rol verebilir: bkz. "Auth Kuralları" → Rol ve menü değiştirme |
| `ItemsController` | `ItemService` | Item | by-application filtresi |
| `AddressesController` | `AddressService` | Country, City, District | Birleşik servis |
| `AppSetupController` (`api/AppSetup`) | `AppSetupService` | - | Biten kurulum sihirbazı (`POST completed`, `AppCode`): şirketin yöneticilerine uygulama başına bir kez mail |
| `AppsController` | `AppService` | App (`dbo.Applications`), AppUser (`dbo.ApplicationUsers`) | Birleşik servis; entity adı `App`, çünkü `Application` kök namespace ile çakışır. Bağlar `{applicationId}/users`, `by-user/{userId}`, `users/*`. Login bu bağı kontrol eder. Migration: `Migrations/2026-09-22/AddApplications.sql` |
| `MailSettingsController` | `MailSettingService` | MailSetting | CRUD + mail gönderme (`/send`); bütün uçlar yalnız Sistem Yöneticisi'ne açık |
| `CustomerMailsController` (`api/CustomerMails`) | `MailTemplateService`, `MailCampaignService`, `MailAudienceService`, `MailDeliveryService` | MailTemplate, MailCampaign, MailDelivery | Müşteri Mailleri: şablonlar, toplu gönderim, giden mailler; `[SystemAdminRequired]`, hepsi POST (bkz. "Müşteri Mailleri") |
| `MailUnsubscribeController` (`api/MailUnsubscribe`) | `MailDeliveryService` | MailUnsubscribe | Maildeki "almak istemiyorum" bağlantısı (`get`, `leave`, `rejoin`); giriş istemez |
| `CompanySettingsController` | `CompanySettingService` | CompanySettingCategory, CompanySettingDefinition, CompanySetting | Birleşik servis (ExtensionSettingDefinition deseni): kategoriler `categories*` (kod güncellenmez, bağlı tanımı olan silinmez), tanımlar `definitions*` (`DataType` int/decimal/bool/string/time, varsayılan/min/max doğrulanır; anahtar ve tip güncellenmez), şirket değerleri `GET/POST by-company/{companyId}` (boş değer varsayılana döner). Çözümleme: şirket değeri → tanımın varsayılanı; runtime `GetValuesAsync` + `CompanySettingKeys` (ör. `WorkHoursValidator`). Migration: `Migrations/2026-09-22/AddCompanySettingDefinitions.sql` |
| `NvidiaController` | `NvidiaService` | AiProvider, AiModel, AiProviderSetting, AiModelSetting (okuma) | NVIDIA NIM `chat/completions` + `models`; `?aiProviderId=` opsiyonel, model AiModels'te kayıtlı olmalı |
| `AiProviderSettingsController` | `AiProviderSettingService` | AiProviderSettingDefinition, AiProviderSetting | Birleşik servis; tanımlar `definitions/*`, değerler kök rota |
| `AiModelSettingsController` | `AiModelSettingService` | AiModelSettingDefinition, AiModelSetting | Birleşik servis; tanımlar `definitions/*`, değerler kök rota |
| `AiAppModelsController` (`api/AiAppModels`) | `AiAppModelService` | AiAppModelSetting | AI uygulamalarının modeli: her uygulamanın (AI Sohbet, Soru & Cevap Merkezi, Web Sitesi AI Asistanı; `KnowledgeBaseApps`) Ayarlar ekranında aynı "Yapay Zekâ" bölümü. `dbo.AiAppModelSettings` uygulama + şirket başına tek satır (`AppCode`, `CompanyId` boş = genel varsayılan, `AiProviderId`, `AiModelId` boş = sağlayıcının öncelik sırası; sağlayıcı / model için FK yok). Çözüm (`ResolveAsync`): şirketin satırı → genel satır → modeli olan ilk aktif sağlayıcı (oluşturulma sırası); pasif sağlayıcı / model atlanır, seçilen model başa alınır, sağlayıcının diğer aktif modelleri yedektir; hiç yoksa null (AI Sohbet `AI_027` atar, Web Sitesi AI Asistanı "cevap veremiyorum", Soru & Cevap `MPQUESTION_010`). Uçlar: `POST get` `{appCode}` (genel + kullanıcının şirketinin seçimi, `Effective` kullanılan model ve kaynağı company / general / default, `IsSystemAdmin`; seçenekler yalnız Sistem Yöneticisi'ne), `[SystemAdminRequired]` `POST save` `{appCode, isGeneral, aiProviderId, aiModelId}` (sağlayıcı boşsa satır silinir; aktif olmayan seçim `AI_026`, geçersiz uygulama `AI_028`). Seçenekler ve satırlar `ConfigCacheSeconds` önbelleklenir, kaydetme bu sunucunun önbelleğini temizler. **Asistan kaydı yoktur** (entity ve uçları kaldırıldı): sohbet isteğinde `AssistantId` yok, `AiMessages.AssistantId` / tool gap / istek logunda asistan boş yazılır (eski kayıtlarda dolu kalır). Soru & Cevap'ta pazaryerine eşleştirilen model (`MarketplaceQuestionAiModelMappings`) istisna olarak uygulamanın modelinin yerine geçer. Tablo + `AiMessages.AssistantId` boş olabilir + asistan / `AiChatSettings` / widget modelinden bir kerelik taşıma (`MigratedFromAssistants` özelliği): `Migrations/Ai/2026-12-12/AddAiAppModelSettings.sql` (gömülü `AiAppModelSettings.Tables.sql`, `AiCostSchemaInstaller` kurar). `StorefrontWidgets.AiProviderId` / `AiModelId` yedek, okunmaz. Eski `dbo.AiAssistants` `Migrations/2026-12-12/DropReplacedTables.sql`, `dbo.AiChatSettings` `Migrations/2026-12-12/DropUserCompaniesAndAiChatSettings.sql` ile silindi. Eski asistan menüleri (AI Asistanlar, AI Bilgi Bankası, AI Bilgi Tipleri) `Migrations/2026-12-12/RemoveAiAssistantMenus.sql` ile kaldırıldı. Menü: `/ai-chat/settings`, `/marketplace-questions/settings`, `/storefront/settings` (`Migrations/2026-12-15/SplitAiSettingsMenusByApp.sql`; client yayınından sonra). Client: ortak bölüm `components/ai-settings-section`, model bileşeni `components/ai-model-setting`; eski `/ai-settings` yönlenir. |
| `AiAppAnswerSettingsController` (`api/AiAppAnswerSettings`) | `AiAppAnswerSettingService` | AiAppAnswerSetting | Uygulamanın cevap ayarları: internette arama, sınırlar, düşünme düzeyi (bugün yalnız AI Sohbet). Uçlar `POST`, gövdede `{appCode}`: `get` (genel + şirketin değerleri, geçerli olan ve düzeylerin özeti), `save` `{appCode, isGeneral, values}` (`values` boşsa satır silinir; genel satırı yalnız Sistem Yöneticisi değiştirir), `efforts` (soru kutusundaki kaydırıcının seçenekleri). Hatalar `AI_051` / `AI_052`. Tablo: `Migrations/Ai/2026-12-15/AddAiAppAnswerSettings.sql` (gömülü, `AiCostSchemaInstaller` kurar). Bkz. "AI Chat Yük Mimarisi" → Düşünme düzeyi, İnternette arama |
| `AiChatAttachmentsController` (`api/AiChatAttachments`) | `AiChatAttachmentService` | AiChatAttachment (`dbo.AiChatAttachments`) | AI Sohbet'in dosyaları: `POST upload` (multipart `File`), `POST delete/{id}` (yalnız gönderilmemiş olan, yalnız yükleyen), `GET download/{id}` (soruya eklenen ya da AI'nın hazırladığı dosya, base64). Hatalar `AI_053`…`AI_055`, `AI_068`. Bkz. "AI Chat Yük Mimarisi" → Soruya eklenen dosyalar |
| `AiChatMailsController` (`api/AiChatMails`) | `AiChatMailService`, `AiChatMailer` | AiChatMail (`dbo.AiChatMails`) | AI Sohbet cevabını mail atma ("Mail ile gönder"): `POST send` (sohbet, mesaj, alıcılar, konu, not, `AllowExternal`). Metin mesajın kaydından okunur, liste Excel eklenir; günlük sınır raporlarla ortak. Hatalar `AI_059`…`AI_061`. Bkz. "AI Sohbet'ten mail" |
| `AiChatVoiceController` (`api/AiChatVoice`) | `AiChatVoiceService`, `OpenAiRealtimeClient`, `AiChatLiveVoiceMonitor` | — | AI Sohbet'te ses. **Sesli sohbet canlıdır (ChatGPT gibi, OpenAI Realtime + WebRTC):** `POST live` `{sdp, voice}` tarayıcının SDP teklifini OpenAI'a (`/v1/realtime/calls`, multipart `sdp` + `session`) iletir, `{callId, sdp, maxMinutes}` döner; tarayıcıya anahtar verilmez. Anahtar `ICompanyAiKeyRouter` ile seçilir, görüşmeyi açan anahtarla izlenir / kapatılır. `AiChatLiveVoiceMonitor` (singleton + hosted) görüşmeye sunucudan bağlanır (sideband `wss://…/realtime?call_id=`), her `response.done`'ın `usage`'ını fiyatlayıp `AiRequestLogs`'a yazar (kaynak `ai-chat-voice`, kredi düşer); kredi bitince, süre (`MaxMinutes`) dolunca, izlenemezse ya da uygulama kapanırken görüşmeyi kapatır (`/hangup`). Kullanıcının tek görüşmesi olur. `POST live/{callId}/end` kendi görüşmesini kapatır. Oturum ayarı ve talimat `AiChatLiveVoiceSession`'dadır: tek araç `ask_assistant` (client çalıştırır: soruyu AI Sohbet'e `isVoice` ile gönderir). **Giden soru ses modelinin yazdığı cümle değil, kullanıcının yazıya dökülen sözüdür** (kullanıcı kararı, 2026-12-17; model söylenmeyen ayrıntı ekliyordu): oturumda `audio.input.transcription` açıktır (`AiChatVoice:Live:Transcription`, varsayılan `gpt-transcribe`, özel adlar `Keywords`), `POST live` `isTranscribed` döner, client OpenAI'ın yazıya dökme olayını kullanır; izleyici yazıya dökmenin harcamasını da loglar (konuşma metni loga yazılmaz). `Model` boş verilirse kapanır ve aracın `question`'ı gider. Model / ses / süre / fiyat `AiChatVoice:Live` (varsayılan `gpt-realtime-2.1-mini`, `marin`). `GET status` kullanıcının şirketinde sesle yazma + canlı ses açık mı, ses ve süreyle döner; `POST transcribe` sesle yazmadır (ücret OpenAI'ın bildirdiği süreden, bildirmezse tarayıcının süresi ile ses boyundan çıkan sürenin büyüğünden). **Şirketin ses ayarı** `dbo.AiChatVoiceSettings`'tedir (şirket başına tek satır, `AiChatVoiceSettingService`; AI Sohbet Ayarları → Sesli Sohbet): sesli sohbet / sesle yazma aç-kapa, kullanıcı kendi sesini seçmediyse konuşan ses, görüşmenin en uzun süresi (genelden uzun olamaz). Satır yoksa ikisi açık, ses / süre `AiChatVoice:Live`'dan. `GET settings`, `POST settings/save` (yalnız Şirket Yöneticisi / Sistem Yöneticisi; `[AiAction]` `ai_chat_voice_settings.*`, "Yapay Zekâ Ayarları"). Tablo: `Migrations/Ai/2026-12-16/AddAiChatVoiceSettings.sql` (gömülü, `AiCostSchemaInstaller` kurar). Hatalar `AI_056`…`AI_058`, `AI_062` (sunucuda kapalı), `AI_063` (OpenAI kabul etmedi), `AI_064` (ayarı değiştiremez), `AI_065` (geçersiz ses / süre), `AI_066` / `AI_067` (sesli sohbet / sesle yazma şirkette kapalı). |
| `CompanyAiKeysController` (`api/CompanyAiKeys/{companyId}`) | `CompanyAiKeyService`, `CompanyAiKeyRouter`, `OpenAiAdminClient` | CompanyAiKey | Şirkete özel OpenAI anahtarı, sınıf `[SystemAdminRequired]`; uçlar `POST`: `get`, `create` `{monthlyLimitUsd}`, `renew`, `set-enabled` `{isEnabled}`, `delete`, `usage`, `set-limit`. OpenAI yönetim API'siyle şirket adına proje + servis hesabı (`BGZHUB`) ve anahtarı açılır; OpenAI'da harcama proje bazında ayrılır. Proje silinemez: anahtar silinince satır ve `OpenAiProjectId` kalır, yeniden açılınca aynı proje kullanılır (arşivlendiyse yenisi açılır). Anahtar `dbo.CompanyAiKeys.EncryptedApiKey`'de `SecretCipher` (AES-GCM, ana anahtar `Token:SecurityKey`) ile şifrelidir, hiçbir yanıtta / logda açık yer almaz; `Token:SecurityKey` değişirse anahtarlar çözülemez ve yenilenmelidir. **OpenAI'a giden her istek anahtarını `ICompanyAiKeyRouter.SendAsync` ile seçer** (`OpenAiClientService`, `OpenAiSpeechToTextService`): şirketin anahtarı açıksa o, değilse ortak anahtar (`AiProviderSettings`); şirketin anahtarı yalnız `api.openai.com`'a gönderilir. OpenAI anahtarı 401 ile reddederse istek ortak anahtarla yinelenir, `LastRejectedDate` yazılır ve 5 dk denenmez; limit dolması gibi diğer hatalarda ortak anahtara geçilmez. `usage` bu ayın (UTC) OpenAI maliyetini, aynı dönemin `AiRequestLogs` maliyetini ve proje limitini döner; limit veritabanında tutulmaz, OpenAI'dan okunur. Yönetici anahtarı `OpenAiAdmin:ApiKey`'dir (repoya yazılmaz, sunucuda `OpenAiAdmin__ApiKey` ortam değişkeni); boşsa `AI_040`, AI ortak anahtarla çalışır. Tablo: `Migrations/Ai/2026-12-13/AddCompanyAiKeys.sql` (gömülü, `AiCostSchemaInstaller` kurar). Client: `/admin/companies/:id` → AI Anahtarı. |
| `CompanyClaudeWorkspacesController` (`api/CompanyClaudeWorkspaces/{companyId}`) | `CompanyClaudeWorkspaceService`, `CompanyClaudeRouter`, `AnthropicAdminClient` | CompanyClaudeWorkspace | Şirketin Claude'daki kendi alanı (workspace), sınıf `[SystemAdminRequired]`; uçlar `POST`: `get`, `create`, `set-enabled` `{isEnabled}`, `usage`. Anthropic'te anahtar API'den açılamaz; bunun yerine şirket adına çalışma alanı açılır ve bütün istekler tek kuruluş anahtarıyla (`AnthropicAdmin:ApiKey`, repoya yazılmaz) `anthropic-workspace-id` başlığıyla şirketin alanına gider. Yönetim isteklerine bu başlık konmaz (reddedilir). Sıra: şirketin alanı → alan reddedilirse (401 / 403 / 404) ortak Claude anahtarı ve alan 5 dk denenmez → Claude cevap veremezse OpenAI. Ortak anahtar bir çalışma alanına bağlı olmalıdır. Harcama limiti API'den konamaz, yalnız Claude panelinden. Harcama `analytics/cost`'tan okunur, genellikle 4 saat geriden gelir. Arşivlenen alan geri açılamaz, yenisi açılır. Tablo `AddCompanyClaudeWorkspaces.sql` ile API açılışında kurulur |
| `AiReportsController` (`api/AiReports`) | `AiReportService`, `AiReportMailService` | AiReport, AiReportSchedule, AiReportDelivery | AI Sohbet'ten kaydedilen özel raporlar: `message/draft`, `message/excel`, `save`, `list`, `get/{id}`, `update/{id}`, `delete/{id}`, `run/{id}`, `excel/{id}`; kısayol: `shortcuts`, `command/{id}`; mail: `recipients`, `send/{id}`, `deliveries/{id}`, `schedule/{id}`, `schedule/delete/{id}/{scheduleId}`. Tablolar `Migrations/Ai/2026-12-12/AddAiReports.sql` (API açılırken kurulur), menü `Migrations/2026-12-12/AddAiReportsMenu.sql`. Bkz. §12 "AI Sohbet'te özel rapor" |
| `ExtensionChatFeaturesController` (`api/ExtensionChatFeatures`) | `ExtensionChatFeatureService` | ExtensionChatFeature, ExtensionDefinition (`ChatSummary`, `ChatNote`) | AI Sohbet'in "Neler yapabilirim?" listesi: eklentiyle sohbette yapılabilen işler (`dbo.ExtensionChatFeatures`: `Title`, `ExamplePrompt`, `IsAction` = kaydı değiştiren iş, `SortOrder`, `IsActive`; eklenti + ad tekil) ve eklentinin kısa özeti / notu (`ExtensionDefinitions.ChatSummary` / `ChatNote`). Bütün şirketlerde ortaktır; AI'a verilmez, yalnız sohbet ekranında gösterilir (AI'ın araçları kodda: `MarketplaceToolRouter.GetTools`, Nebim için `NebimToolCatalog`). Eklentiye araç eklenir / kaldırılırsa liste de güncellenir. `GET` bütün tanımlar ve özellikleri (pasifler dahil, `SortOrder` sırasıyla; herkese açık, sohbet okur); `[SystemAdminRequired]` `POST create` (`SortOrder` boşsa 10'ar arayla sona), `update`, `delete` `{id}`, `summary` `{extensionId, chatSummary, chatNote}` (boş değer temizler); hatalar `EXTENSION_024-026`. Tablo + ilk kayıtlar: `Migrations/Extension/2026-12-12/AddExtensionChatFeatures.sql` (API'den önce; ilk kayıt yalnız hiç özelliği olmayan eklentiye eklenir, kod / etiket `@Providers` adlarıyla eşlenir); menü: `Migrations/2026-12-12/AddAiChatFeaturesMenu.sql` (yalnız Sistem Yöneticisi). Client: `/ai-chat/features` (Eklenti Özellikleri), sohbet ekranındaki "Neler yapabilirim?" paneli. |
| `ExtensionToolPermissionsController` (`api/ExtensionToolPermissions`) | `ExtensionToolPermissionService` | ExtensionFunctionTool (`ToolType`, `IsAllowedByDefault`, `DisplayName`), CompanyExtensionToolPermission | AI Sohbet Araç İzinleri: eklentilerin AI tool'ları (okuma / yazma) ve sohbette kullanılabilenler. `GET` kullanıcının şirketi için liste (Sistem Yöneticisi bütün eklentileri, diğerleri şirketinde açık olanları görür; tool adı yalnız Sistem Yöneticisi'ne döner), `set` şirketin izni (şirket token'daki kullanıcıdan; genel kapalı tool açılamaz, `EXTENSION_036`), `global` tool'u bütün şirketler için aç / kapa + varsayılan (`[SystemAdminRequired]`). |
| `NebimCustomQueriesController` (`api/NebimCustomQueries`) | `NebimCustomQueryService` | NebimCustomQuery (`dbo.NebimCustomQueries`) | AI Sohbet Özel Sorgular: AI'ın Nebim soruları için yazdığı, kullanıcının sohbette kaydettirdiği sorgular; liste, sorgu metni, sohbette aç / kapat, sil (`{id}/delete`; özel raporun kullandığı sorgu silinmez, `NEBIM_004`). Şirket token'daki kullanıcıdan alınır |
| `NotificationInboxController` (`api/NotificationInbox`) | `NotificationInboxService` | NotificationInboxItem | Zil simgesindeki bildirim listesi, kullanıcı token'dan; `POST` `list` (son 50 + okunmamış sayısı), `mark-read`, `mark-all-read`. Kayıtları yalnız `PushNotificationPublisher` yazar: bildirim tipin menüsüne yetkili bütün aktif kullanıcıların listesine girer (cihazında bildirim açık olmasa da; cihaza yalnız açık olanlara gider) ve `PresenceHub` kullanıcı grubuna içeriksiz `NotificationReceived` olayı gönderilir, aynı etiketli okunmamış öncekinin yerine geçer, 30 günden eskisi yazarken silinir; liste yazılamazsa bildirim cihaza yine gider. Yeni bildirim için ayrıca kod yazılmaz. Tablo `Migrations/2026-12-13/AddNotificationInbox.sql` (gömülü, `PushNotificationSchemaInstaller` kurar). Eski `NotificationsController` (`Notifications` / `NotificationUsers`) ekranda kullanılmaz. |
| `KnowledgeBaseController` (`api/KnowledgeBase`) | `KnowledgeBaseService` | KnowledgeBaseType, KnowledgeBaseEntry | Ortak Bilgi Bankası: AI uygulamalarının bilgi ve talimatları tek tabloda (`dbo.KnowledgeBaseEntries`), uygulama başına tablo açılmaz. Kayıt `AppCode` (`KnowledgeBaseApps`: `AI_CHAT`, `MARKETPLACE_QUESTIONS`, `STOREFRONT_ASSISTANT`) + `CompanyId` (boş = genel, bütün şirketlerde geçer) + `TypeId` + opsiyonel `ExtensionId` (yalnız o eklentiyle sorulan soruda) + `SortOrder` (boşsa 10'ar arayla sona). Tip (`dbo.KnowledgeBaseTypes`, `AppCode` boşsa bütün uygulamalarda): `Usage` knowledge / instruction / policy (`KnowledgeBaseUsages`); sistem tipleri "Bilgi", "Talimat" ve "Politika". **Politika** (platform politikası): Sistem Yöneticisi'nin uygulama için yazdığı kural; kayıt hep geneldir (`create` `IsGeneral`'ı zorlar, şirket kaydı politikaya çevrilemez), şirket kullanıcısı `list`'te salt okunur görür. Her uygulamada AI'a **en başta**, talimat ve bilgilerden önce aynı başlıkla verilir (`KnowledgeBasePolicyPrompt`; çelişirse politika geçerlidir): AI Sohbet `AiAssistantBaseKnowledgeBuilder`, Web Sitesi AI Asistanı `BuildInstructionsAsync` (kuralların da önünde, `MaxKnowledgeLength`'e sayılmaz), Soru & Cevap `MarketplaceQuestionAiPromptBuilder.BuildInstructions` (`GetActivePoliciesAsync`; JSON çıktı bölümü yine en sonda). Platform kuralı yeni uygulamada da buraya politika olarak yazılır; koda sabit kural yazılmaz (eski `dbo.Prompts` / `PromptAiAssistants` / `PromptTypes` yapısı kaldırıldı; menüleri `Migrations/2026-12-12/RemovePromptMenus.sql`, tabloları `Migrations/2026-12-12/DropReplacedTables.sql`). Uçlar hep `POST`, uygulama gövdede: `meta` `{appCode}` (tipler — talimat tipi yalnız Sistem Yöneticisi'ne —, seçilebilen eklentiler, `IsSystemAdmin`), `list` `{appCode}` (genel + kullanıcının şirketinin kayıtları; satırda `CanEdit`), `create` (`IsGeneral` ile genel kayıt; `CopyToAppCodes` doluysa bilgi o uygulamaların Bilgi Bankası'na da ayrı kayıt olarak aynı kayıtta eklenir, `IKnowledgeBaseCopyService`: yalnız firmaya özel, eklentiye / ürüne bağlı olmayan bilgi, kullanıcı uygulamanın Bilgi Bankası menüsünü (`KnowledgeBaseApps.Info`) açabilmeli, metin uygulamanın sınırına sığmalı; tip ortaksa aynı tip, değilse sistem "Bilgi" tipi, Soru & Cevap'ta konu `general`; Soru & Cevap'ın `knowledge/create`'i de aynı alanı alır), `update`, `delete` `{id}`, `draft` ("AI ile Yaz", `IKnowledgeBaseDraftService`: `{appCode, typeId, title, content, topic, entryId}` → `{content}`; kaydın metnini başlıktan uygulamanın modeline yazdırır, hiçbir şey kaydetmez; tip `meta`'dakilerden olmalı (talimat / politika yalnız Sistem Yöneticisi), `content` doluysa not sayılır, aktif kayıtlar örnek verilir, bilinmeyen değer `[gün sayısı]` gibi bırakılır; kredi `EnsureCreditAsync`, kaynak `AiRequestSources.KnowledgeDraftOf` (`ai-chat-kb-draft` / `mq-kb-draft` / `storefront-kb-draft`); model yoksa `KNOWLEDGE_006`, cevap yoksa `KNOWLEDGE_007`, başlık uygun değilse `KNOWLEDGE_008`; talimat `KnowledgeBaseDraftPrompt`). Şirket token'daki kullanıcıdan; başka şirketin kaydı bulunamadı (`KNOWLEDGE_001`) sayılır. Genel kayıtları ve talimatları yalnız `RoleNames.SystemAdmin` değiştirir (`SystemAdminRequired`); diğer kullanıcı yalnız şirketinin bilgi kayıtlarını yönetir. AI Sohbet ve Web Sitesi AI Asistanı `GetPromptEntriesAsync` ile aktif tipteki aktif kayıtları okur (önce genel, sonra `SortOrder`); Soru & Cevap kayıtlarını kendi servisi (`MarketplaceQuestionKnowledgeSourceService`: şirket kayıtları + uygulamanın politikaları) yönetir ve okur. Yeni uygulama bilgi bankasına geçerken: koduna `KnowledgeBaseApps`'e, eklenti filtresi gerekiyorsa `AppExtensionFilters`'a eklenir; client'ta aynı sayfa (`views/knowledge-base`) route'un `data.appCode`'u ile kullanılır. Eski `AiKnowledge` yapısı kaldırıldı (tabloları `Migrations/2026-12-12/DropReplacedTables.sql`). Tablolar + 10 genel AI_CHAT talimatı: `Migrations/Ai/2026-12-12/AddKnowledgeBase.sql` (gömülü, `AiCostSchemaInstaller` kurar; uygulamanın hiç kaydı yoksa ekler, şirkete taşınan kayıt geri gelmez); Soru & Cevap (`MarketplaceQuestionKnowledgeSources` / `Types`) ve Web Sitesi AI Asistanı (`StorefrontKnowledgeEntries`) kayıtları bir kerelik buraya taşındı (`Migrations/Ai/2026-12-12/MoveAppKnowledgeToKnowledgeBase.sql`, gömülü, tablolardan sonra; taşınan tabloya `MovedToKnowledgeBase` genişletilmiş özelliği yazılır, bir daha taşınmaz; eski tablolar `Migrations/2026-12-12/DropReplacedTables.sql` ile silinir, yoksa taşıma adımı atlanır). Kolonun eski adı `ModuleCode`'du; `Migrations/2026-12-12/RenameModuleCodeToAppCode.sql` (gömülü `AppCode.Rename.sql`, idempotent `sp_rename`) `KnowledgeBaseTypes`, `KnowledgeBaseEntries` ve `PushNotificationTypes`'taki kolonu, kısıtı ve indeksi `AppCode` adına çevirir; `AiCostSchemaInstaller` ve `PushNotificationSchemaInstaller` tablo scriptlerinden önce çalıştırır. Menü: `Migrations/2026-12-12/AddAiChatKnowledgeBaseMenu.sql`, `Migrations/2026-12-12/AddKnowledgeTypeMenus.sql` (üç uygulamanın menü düzeni; AI Ayarları sonradan Ayarlar oldu: `Migrations/2026-12-15/SplitAiSettingsMenusByApp.sql`). Client: `/ai-chat/knowledge`, `/storefront/knowledge` (aynı sayfa), `/marketplace-questions/knowledge-sources` (Soru & Cevap'ın kendi sayfası). |
| `ExcelSheetsController` (`api/ExcelSheets`) | `ExcelSheetService` | — | Ekranlardaki "Excel'den Aktar" için ortak uçlar; kolonların anlamını bilmez, hiçbir şey kaydetmez (kaydı ekran kendi ekleme ucuyla yapar). `POST template` `{sheetName, columns}` boş şablon (seçim listeleri gizli sayfada, açıklama ve örnekler ikinci sayfada), `POST read` (form, `File`) ilk görünen sayfanın başlıkları ve dolu satırları metin olarak. Yalnız .xlsx; en fazla 5 MB, 500 satır, 30 kolon (`EXCEL_001`). Client: `components/excel-import`; ilk kullanan Bilgi Bankası. |
| `KnowledgeBaseTypesController` (`api/KnowledgeBaseTypes`) | `KnowledgeBaseTypeService` | KnowledgeBaseType | Bilgi Bankası tipleri, bütün şirketler için ortak. Uçlar `POST`: `list` `{appCode}` (uygulamanın tipleri + ortak tipler, pasifler dahil; `appCode` boşsa bütün uygulamaların tipleri; `AppCode`, `IsShared`; `RecordCount` = tipteki kayıt sayısı bütün şirket ve uygulamalarda, yalnız Sistem Yöneticisi'ne dolu), `[SystemAdminRequired]` `create` (`AppCode` + `IsShared`: true ise `AppCode`'a bakılmaz, boş yazılır; bütün uygulamalarda geçer), `update` (uygulama / ortaklık değişmez), `delete` `{id}`. Ad tipin geçtiği uygulamalarda benzersiz; `IsSystem` tipler (Bilgi, Talimat, Politika) silinmez, kullanımı değişmez, pasif olmaz; kaydı olan tipin kullanımı değişmez, silinmez (`KNOWLEDGE_002`; bulunamadı `KNOWLEDGE_004`). Kayıt değişince `IKnowledgeBaseCacheSignal.Changed()`. Client: `/admin/knowledge-types` (Yönetim menüsünde tek kayıt, yalnız Sistem Yöneticisi; `views/knowledge-base/knowledge-types`, uygulama `?app=` ile süzülür). Uygulamaların eski `/xxx/knowledge-types` adresleri buraya yönlenir. |
| `CannedAnswersController` (`api/CannedAnswers`) | `CannedAnswerService` | CannedAnswer (`dbo.CannedAnswers`) | Ortak Hazır Cevaplar: cevap alanında "/" + kısayolla eklenen metinler, bütün uygulamalarda tek tablo (`AppCode` + `CompanyId`; `ShortCode` şirketin aynı uygulamasında tekil). `POST list` `{appCode}`, `create`, `update`, `delete`; şirket token'dan, uygulamanın lisansı controller'da değil serviste denetlenir (`AppErrors.AppNotInPlan`). Uygulamalar ve en kısa cevap uzunluğu `CannedAnswerApps`'ta (`MARKETPLACE_QUESTIONS` 10, `STOREFRONT_ASSISTANT` 1); yeni uygulama yalnız oraya eklenir, ayrı tablo / servis yazılmaz. Script `Migrations/2026-12-14/AddCannedAnswers.sql` API açılırken çalışır (`AppSchemaInstaller`) ve eski `MarketplaceQuestionCannedAnswers` ile `StorefrontQuickReplies` kayıtlarını taşır; eski iki tablo yedek olarak durur, koddan kullanılmaz. Menü: `Migrations/Storefront/2026-12-14/AddStorefrontCannedAnswersMenu.sql` (client yayınından sonra) |
| `AiToolGapsController` | `AiToolGapService` | AiToolGap, AiToolGapReason | Tool yetersizlik kayıtları (`paged`, çözüm işaretleme) + tür kataloğu (`reasons/*`, IsActive ile kayıt aç/kapa) |
| `ExtensionRequestLogsController` | `ExtensionRequestLogService` | ExtensionRequestLog (okuma) | Extension yazma çağrılarının logu (okumalar yazılmaz, bkz. "Eklenti istek logu"): `paged` (şirket/sağlayıcı/tool/başarı/konuşma/tarih filtresi), `by-conversation`, `failed`, `reports/usage` (sağlayıcı/tool/gün kırılımı, SQL'de gruplanır; JSON gövdeleri yalnızca `GET {id}`'de döner) |
| `MarketplaceQuestionController` (`Controllers/MarketplaceQuestions/`) | `MarketplaceQuestionService`, `MarketplaceQuestionSyncService`, `MarketplaceQuestionAnswerService`, `MarketplaceQuestionAiSettingService`, `MarketplaceQuestionKnowledgeSourceService`, `MarketplaceQuestionAiModelMappingService` | MarketplaceQuestion(+Answer/Status/StatusMapping/SyncState/AiSetting/AiChannelSetting/AiDraft/AiModelMapping), KnowledgeBaseEntry / KnowledgeBaseType (uygulama `MARKETPLACE_QUESTIONS`) | Pazaryeri müşteri soruları (Trendyol, Hepsiburada, Beymen) — yalnızca kendi tablolarımız; sağlayıcıya canlı giden soru uçları `ExtensionController`'da kalır. Soru & Cevap Merkezi ekranı: `by-company/{companyId}/platforms` (platform + açık/toplam sayı), `paged` (ProviderCode / IsOpen / StatusCode sekmeleri), `{id}`, `statuses`, `providers?companyId=` (adaptörü olan sağlayıcılar); `sync` (şirket bazlı elle tetikleme), `sync-states/paged` + `PUT sync-states/{companyExtensionId}` (şirket bazında aç/kapa, aralık). Arka plan: `MarketplaceQuestionSyncJob` (`dbo.BackgroundJobs` → `MARKETPLACE_QUESTION_SYNC`, varsayılan kapalı) zamanı gelen hedefleri kilitleyip sınırlı paralellikle tarar; ham durum `MarketplaceQuestionStatusMappings` ile çevrilir. Cevaplama (`MarketplaceQuestionAnswerService`): `POST ai-draft` (`{questionId, tone}` → taslak + kategori + `needsReview`; sorunun son taslağı olarak `MarketplaceQuestionAiDrafts`e yazılır, soru detayı `aiDraft` ile döner) ve `POST answer` (`{questionId, text}` → pazaryerine gönderir, `AnsweredByUserId` ile kaydeder, durumu ANSWERED yapar); ikisi de soruyu kullanıcının `Users.CompanyId`'sine göre sınırlar (`MPQUESTION_006`). Sağlayıcıya özgü işler adaptörlerde: `IMarketplaceQuestionAnswerSender` (Trendyol, Hepsiburada, Beymen), `IMarketplaceQuestionProductContextProvider` (Trendyol: onaylı ürün içeriği + V2 stok → açıklama, özellik, renk/beden stokta/tükendi; beden hesabı için aynı ürünü yapılandırılmış da döner. Hepsiburada: sorudaki kod tek seçeneğin (renk + beden) satıcı SKU'sudur. Hepsiburada seçenekten öteki bedenlere giden uç vermez (katalog yalnız barcode / merchantSku / hbSku ile süzer, `variantGroupId` filtresini yok sayar; 2026-12-16 denendi), bu yüzden bedenler soru başına canlı ve dolaylı bulunur: kod sayıysa ±15 komşu kod tek listing isteğiyle okunur, aynı `productId`'yi (HB ürün numarası) taşıyanlar aynı sayfanın bedenleridir ve stokları o yanıttan gelir, bedeni katalogdan kod kod okunur (soru başına ~8 istek). Blok pencerenin kenarına dayanırsa, kod sayı değilse ya da okuma başarısızsa `IsVariantInfoComplete = false` döner ve stok / beden cevabı "Otomatik gönder"e rağmen onaya kalır. Yerel katalog kopyası tutulmaz (kullanıcı kararı: soru başına canlı). Açıklama `description` alanından (yoksa `UrunAciklamasi`), kargo ağırlığı (kg / desi) ve birimsiz garanti süresi AI'a verilmez, kod adlı kategori özelliğinin ("00000HP") yalnız değeri yazılır, sorudaki seçeneğin bedeni müşterinin bedeni sayılmaz). Beden hesabı (`MarketplaceQuestionSizeAdviceService`; SQL ve ek AI çağrısı yok): sorudaki boy / kilo / ölçü `MarketplaceQuestionBodyText` ile okunur (eksik kalan aynı müşterinin aynı üründeki önceki sorusundan), beden ortak `SizeAdvisor` ile hesaplanır, AI'a `BEDEN HESABI` bölümü olarak verilir; nasıl kullanılacağı sabit talimattadır. Emin okunamayan soruda (iki kişi, hamilelik, yalnız kilo) ve ürün sağlayıcısı olmayan pazaryerinde hesap yapılmaz, akış değişmez. Güven düşükse, uygun beden yoksa ya da cevap başka beden yazıyorsa `FindReviewReason` taslağı kontrole düşürür. Sonuç `ai-draft` ve `test/answer` yanıtında `SizeAdvice`, kalıcı izi AI Geçmişi'ndeki gerekçenin başındadır. Yeni yazım biçimi okuyucuya eklenince gerçek sorularla (`dbo.MarketplaceQuestions`) denenir. AI talimatı `MarketplaceQuestionAiPromptBuilder`'da (kişiye özel beden önerisi, uydurma yasağı, şikâyet/sipariş sorunu → `needsReview`): talimatın başında uygulamanın platform politikaları durur (genel kayıt, `Usage` `policy`, `GetActivePoliciesAsync`; ekranda şirkete salt okunur), gövde şirkete özel bölümlerden oluşur: Bilgi Bankası'nda (`dbo.KnowledgeBaseEntries`, uygulama `MARKETPLACE_QUESTIONS`, şirket kayıtları) tipinin `Usage`'ı `instruction` olan kayıtlar (aktif olanlar `SortOrder` sırasıyla `ComposeInstructions` ile birleşir; hiç aktif bölüm yoksa `DefaultInstructions`). Şirketin hiç talimat kaydı yoksa `GET knowledge` `DefaultInstructionSections`'ı (10'ar arayla sıralı, aktif) ekler. Talimat ve politika kaydını eklemek / değiştirmek / silmek ya da bir kaydı talimata çevirmek yalnız `RoleNames.SystemAdmin` (servis `AppErrors.SystemAdminRequired` atar; client `GET access` → `isSystemAdmin` ile salt okunur gösterir). Ton + uzunluk + JSON çıktı bölümü (`BuildFixedInstructions`) her zaman koddan eklenir ve değiştirilemez (cevap bu biçimden okunur). Cevap uzunluğu tondan ayrıdır: `DefaultLength` (short / medium / long, varsayılan medium = eski 2-4 cümle / 600 karakter) şirket ayarında, `Length` taslak ve test isteğinde; eski `short` tonu `ResolveStyle` ile samimi + kısa sayılır. Talimat pazaryerinin sınırını (`MinAnswerLength` 10, gönderenin `MaxAnswerLength` 2000) da yazar; sınır dışı / bağlantı / e-posta / telefon içeren taslak `FindRuleViolation` ile kontrole düşer, otomatik gönderilmez. Şirket ayarı `MarketplaceQuestionAiSettings`te (şirket başına tek satır; `GET/POST ai-settings`, şirket token'daki kullanıcıdan): yalnız varsayılan ton ve uzunluk (model şirkette seçilmez); yanıtta salt okunur `FixedInstructions`. Mağaza bilgisi ayrı alan değildir, bilgi kaynağıdır. Pazaryeri ayarı `MarketplaceQuestionAiChannelSettings`te (`CompanyExtensionId` başına tek satır; aynı uçlarda `Channels` listesi, `HasAiModel` ile): otomatik cevaplama + konu başına gönderim (`MarketplaceQuestionAiCategories.AutoAnswerable`): konu `AutoAnswerCategories` + `AlwaysSendCategories`'teyse AI emin olmasa da gönderilir, yalnız `AutoAnswerCategories`'teyse emin olunmayan cevap, hiçbirinde değilse her cevap onay bekler (konu seçilmemesi geçerlidir). Kararı `MarketplaceQuestionAutoSendPolicy` verir (otomatik cevaplama ve Test Alanı ortak). Ürün / mağaza bilgisi alınamayan ya da kurala uymayan cevap (`IsReviewMandatory`) her durumda bekler; order_issue / complaint / other asla otomatik gitmez; otomatik cevaplama cevap gönderici ya da kullanılabilir modeli olmayan pazaryerinde açılamaz). Model önce `MarketplaceQuestionAiModelMappings`ten gelir (istisna; `ExtensionId` başına tek satır, tüm şirketler için ortak; `[SystemAdminRequired]` `GET ai-models` (şirket / otomatik cevaplama sayılarıyla), `POST ai-models/save` (sağlayıcı boşsa eşleştirme silinir), seçenekler `GET ai-settings/models`; model boşsa sağlayıcının öncelik sırası). Eşleştirme yoksa uygulamanın AI Ayarları'ndaki model kullanılır (`IAiAppModelService.ResolveAsync(MARKETPLACE_QUESTIONS)`); eşleştirmenin modeli pasifse ya da hiç model yoksa `ResolveAsync` `MarketplaceQuestionAiModelNotFound` atar, otomatik cevaplama o pazaryerini atlar. `HasAiModel` = eşleştirme var ya da uygulamanın modeli çözülüyor. Client: `/marketplace-questions/ai-models` (AI Model Eşleştirme, yalnız Sistem Yöneticisi menüsü). Client'ta Soru & Cevap Ayarları'nın bölümü: Cevaplama (`/marketplace-questions/settings?section=answers`). Ürün Bilgisi (`?section=product`; `GET/POST ai-settings/site`, öteki AI ayarlarından ayrı kaydedilir): `MarketplaceQuestionAiSettings.SiteCompanyExtensionId` (şirketin site eklentisi, FK yok) + `SiteLookupMode` (`missing`: ürün pazaryerinden okunamazsa, `always`: her soruda); kolonlar `Migrations/Extension/2026-12-18/AddMarketplaceQuestionSiteLookup.sql` (gömülü, `AppSchemaInstaller`). Siteden okuma `IMarketplaceQuestionSiteProductReader`'dır (Extension.Application'da arayüz, Storefront katmanında `MarketplaceQuestionSiteProductReader`): Web Sitesi AI Asistanı'nın `IStorefrontProductLookupProvider`'larıyla (Ticimax, ikas, Shopify; ürün dizini gerekmez) önce barkod (soru + pazaryeri ürününün seçenekleri, `MarketplaceQuestionProductContext.Barcodes`, en çok 2), sonra ürün kodu stok kodu olarak aranır; site listesi de bu okuyuculardan çıkar. Sitedeki ürün AI'a ÜRÜN BİLGİSİ'nin altında "SİTEDEKİ AYNI ÜRÜN" olarak gider (pazaryeri önceliklidir, fiyat yazılmaz, siteden bahsedilmez); beden hesabı pazaryeri ürününün açıklamasına sitedekini ekler, ürün pazaryerinde yoksa sitedeki ürünle yapılır. Ürün yalnız siteden okunduysa stok / beden cevabı `IsReviewMandatory` olur. Test Alanı yanıtında `SiteProductContext`. Test Alanı (`?section=test`; yetkisi gizli `/marketplace-questions/test` menüsünden): `POST test/answer` müşteri gibi sorulan soruyu kayıtlı soruyla aynı çekirdekten (`RunDraftAsync`: ürün bilgisi, bilgi kaynakları, talimat bölümleri, pazaryerinin modeli) geçirir, hiçbir şey kaydetmez / göndermez; otomatik cevaplamanın göndereceğini mi bekleteceğini (`ExplainAutoSendAsync`, `AutoAnswerQuestionAsync` ile aynı kural) ve AI'a verilen ürün bilgisini döner; AI'a giden talimat + mesaj ve ham cevap (`Log`) yalnız `RoleNames.SystemAdmin`'e doludur. `History` (sohbetteki önceki sorular, son 3) müşteri geçmişinin yerine geçer; `AiProviderId` / `AiModelId` yalnız Sistem Yöneticisi verebilir (diğerine `SystemAdminRequired`); verilirse yalnız o test için `IMarketplaceQuestionAiModelResolver.ResolveExplicitAsync` ile o model kullanılır (ayar değişmez). `GET test/products` şirketin sorularında geçen ürünler. Rapor: `POST report` (`MarketplaceQuestionReportService`; `{startDate, endDate, providerCode}`, boşsa son 30 gün, en fazla 366 gün; şirket kullanıcıdan): cevap süresi (ortalama / medyan / 24 saatte cevaplanan), cevap kaynağı (otomatik, AI destekli + taslak değiştirilmeden, elle, pazaryeri paneli), AI konuları, günlük seyir (Türkiye günü), en çok soru alan 20 ürün, ret nedenleri. Liste (`paged`) ayrıca `IsUrgent`, `ProductCode`, `ExternalCustomerId`, `ExcludeQuestionId`, `SortBy` (`deadline`) alır; platform paneli `UrgentCount` döner. Acil = açık ve son tarihi 24 saatte dolan ya da son tarihi yokken 24 saatten uzun bekleyen (`MarketplaceQuestionUrgency`, sorgu `MarketplaceQuestionQueries.WhereUrgent`); Trendyol resmî cevaplama süresi yayımlamadığı için soruya tahmini `ExpireDate` yazılmaz (son tarihi geçen soru cevaplanamaz). Menü: `Migrations/2026-12-11/AddMarketplaceQuestionReportMenu.sql`. Otomatik cevaplama: `MarketplaceQuestionAutoAnswerJob` (`MARKETPLACE_QUESTION_AUTO_ANSWER`, varsayılan 300 sn, iş açık; pazaryeri ayarı varsayılan kapalı) otomatik cevaplaması açık en az bir pazaryeri olan şirketleri gezer, önce sorularını senkronlar, yalnız açık pazaryerlerindeki taslağı olmayan açık soruları (son tarihi en yakın önce) işler; gönderim ayarına uyan taslak (`MarketplaceQuestionAutoSendPolicy`) gönderilir (`AnsweredByUserId` boş, taslak `IsAutoSent`), diğerleri `PENDING_REVIEW` kalır, hata `FAILED` (yeniden denenmez). Pazaryeri ayarında `IsTestMode` (test modu) açıksa gönderilecek cevap pazaryerine gitmez: taslak `PENDING_REVIEW` + `IsTestMode`, deneme `held` / `test_mode`, Test Alanı "gönderilmez" der; elle gönderim etkilenmez. Bekleyen test cevabı (`MarketplaceQuestionQueries.WhereTestDraftPending`: açık, son tarihine 2 dk'dan fazla kalan): `paged` `HasTestDraft` süzgeci + satırda `HasTestDraft`, platform paneli `TestDraftCount`, AI ayarı kanalında `PendingTestDraftCount`; `POST ai-settings/test-drafts/send` `{companyExtensionId}` (test modu kapatılırken kullanıcı onayıyla) bir çağrıda en fazla 20'sini `ai_auto` kaynağı + onaylayan kullanıcıyla gönderir, gönderilemeyen taslak `FAILED`, `Remaining` döner. Model seçimi ortak: `IMarketplaceQuestionAiModelResolver`. Tipler ortak Bilgi Kaynağı Tipleri'ndendir (`KnowledgeBaseTypesController`; uygulamanın tipleri + ortak tipler; sistem tipleri "Bilgi", "Talimat", "Politika"); pasif tipin kayıtları AI'a verilmez. Bilgi Bankası kayıtları (`dbo.KnowledgeBaseEntries`, `AppCode` = `MARKETPLACE_QUESTIONS`, `CompanyId` dolu, yalnız politika genel; yanıtta `IsGeneral`; `Category`, `ProductCode`, `IsAiSuggested` bu uygulamada kullanılır; `TypeId` → tip; `GET knowledge`, `POST knowledge/create|update|delete` gövdede id, istekte opsiyonel `typeId` (boşsa sistem "Bilgi" tipi) ve `sortOrder` (0-99999), `POST knowledge/generate` `{lookbackDays}`): kullanımı knowledge olup aktif olanlar taslak mesajına "MAĞAZA BİLGİ KAYNAKLARI" olarak girer (`ProductCode` doluysa yalnız o ürünün sorusunda); `generate` dönemin reddedilmemiş cevaplarını (aynı metinler tek örnek, en fazla 120 örnek / 60k karakter) mevcut bilgi kaynaklarıyla (talimat bölümleri hariç) AI'a verir, öneriler `IsActive=0, IsAiSuggested=1` eklenir (kullanıcı aktif eder; ürün kodu yalnız incelenen cevaplarda geçiyorsa kabul). Menü: `Migrations/2026-12-11/AddMarketplaceQuestionMenus.sql` ("Soru & Cevap Merkezi" başlığı; güncel sıra `Migrations/2026-12-12/AddKnowledgeTypeMenus.sql`: Sorular, Hazır Cevaplar, Test Alanı, Raporlar, Arka Plan Servisleri = `/marketplace-questions/background-jobs` (`Migrations/2026-12-15/SplitBackgroundJobsMenuByApp.sql`), Ayarlar, AI Model Eşleştirme, Bilgi Bankası, Bilgi Kaynağı Tipleri, Kurulum). AI'a pazaryerinden gelen kalıp cevaplar değil, yalnızca panelden verilmiş cevaplar örnek gösterilir. Senkron, panelden gönderilmiş kimliksiz cevabı aynı metinli (boşluk farkı yok sayılır; bizdeki reddedilmemiş cevap sağlayıcıda reddedilmiş görünse de) sağlayıcı cevabıyla eşler (kopya eklemez, kaynak ve kullanıcı korunur). Cevap kaynağı `MarketplaceQuestionAnswers.Source` (`MarketplaceQuestionAnswerSources`: manual / ai_assisted / ai_auto / marketplace) + `IsAiDraftUnchanged` gönderildiği anda yazılır (gönderilmemiş taslak varsa ai_assisted); rapor ve liste filtresi (`paged` `AnswerSource`: app = manual + ai_assisted) bu kolondan okur, tahmin yapılmaz. AI Geçmişi: her AI denemesi (`ai-draft`, otomatik cevaplama; Test Alanı hariç) `MarketplaceQuestionAiAttempts`e yazılır (gördükleri: ürün bilgisi, bilgi kaynağı / müşteri geçmişi / onaylı cevap sayısı, ton, uzunluk; cevap, kategori, `reasoning` (modelin JSON'daki kısa gerekçesi), sonuç `Outcome` draft / sent / auto_sent / held / failed + `OutcomeReason` `MarketplaceQuestionAiHoldReasons`); `GET {id}/ai-history` kullanıcının şirketinin sorusu için döner, ham istek / cevap (`AiRequestLogs`, `SourceRecordId` = soru, deneme `StartedDate`-`CreatedDate` ± 5 sn aralığıyla eşlenir) yalnız `RoleNames.SystemAdmin`'e. Migration: `Migrations/Extension/2026-09-22/AddMarketplaceQuestions.sql`, `Migrations/Extension/2026-12-11/AddMarketplaceQuestionAiAutoAnswer.sql`, `Migrations/Extension/2026-12-11/AddMarketplaceQuestionKnowledgeTypesAndAiModels.sql`, `Migrations/Extension/2026-12-12/AddMarketplaceQuestionAnswerSourceAndAiAttempts.sql`, `Migrations/Extension/2026-12-12/AddMarketplaceQuestionAiTestMode.sql` (API'den önce); yönetici menüleri `Migrations/2026-12-11/AddMarketplaceQuestionAdminMenus.sql` |
| `SmartAlertsController` (`Controllers/SmartAlerts/`) | `SmartAlertSettingService`, `SmartAlertAutomationService`, `SmartAlertProductService`, `SmartAlertProductGroupService`, `SmartAlertService` | SmartAlert(Setting/Source/Automation/AutomationValue/AutomationProduct/AutomationProductGroup/ProductGroup/ProductGroupItem/BlacklistCustomer/Order/OrderLine/Product) | Otomasyonlar uygulaması (eski adı Akıllı Uyarılar); ayrıntı: 10. bölüm "Otomasyonlar (eski adı Akıllı Uyarılar) — SmartAlerts uygulaması" |
| `OrderSmsController` (`Controllers/OrderSms/`) | `OrderSmsSettingService`, `OrderSmsTemplateService`, `OrderSmsCargoMappingService`, `OrderSmsMessageService`, `OrderSmsDispatchService`, `OrderSmsReportService` | OrderSms(ProviderStatus/Setting/Template/CargoMapping/SyncState/Message) | E-Ticaret SMS uygulaması; ayrıntı: 10. bölüm "E-Ticaret SMS — OrderSms uygulaması" |
| `CartReminderController` (`Controllers/CartReminder/`) | `CartReminderSettingService`, `CartReminderVoucherService`, `CartReminderStatusService`, `CartReminderMessageService`, `CartReminderDispatchService` | CartReminder(Setting/VoucherSetting/Message) | Sepet Hatırlatma uygulaması; ayrıntı: 10. bölüm "Sepet Hatırlatma — CartReminder uygulaması" |
| `BackgroundJobsController` | `BackgroundJobService` | BackgroundJob, BackgroundJobSettingDefinition, BackgroundJobSetting | Zamanlanmış işlerin SQL'den yönetimi: `GET`, `GET {code}`, `PUT {code}` (aç/kapa, aralık, paralellik, kilit süresi), `PUT/DELETE {code}/settings/{key}` (parametre değeri), `{code}/setting-definitions` CRUD (`GET`, `GET {key}`, `POST`, `PUT {key}` varsayılan/sınır/aktiflik, `DELETE {key}` — değer ve extension bağları cascade silinir; kodda seed'i olan tanım açılışta geri eklenir, kalıcı kapatmak için `IsActive=false`), `POST {code}/run-now`, `GET access` (`CanManage`). İşler tüm şirketleri etkilediği için değiştiren uçlar (PUT/POST/DELETE, `BackgroundJobExtensionSettingsController`'ın POST/DELETE'i dahil) `[SystemAdminRequired]` (`Api/Common`) ile yalnız `RoleNames.SystemAdmin` ("Sistem Yöneticisi", `RoleDescription` eşleşmesi) rolüne açıktır, diğerleri 403 `AUTH_007` alır; okuma uçları menüsü olan herkese açık. Yeni yazma ucu eklenirse bu attribute konur. |
| `ExchangeRatesController` (`Controllers/Settings/`, `api/exchange-rates`) | `ExchangeRateService` | ExchangeRate | Döviz kurları (`dbo.ExchangeRates`), sınıf `[SystemAdminRequired]`: `GET` (`currencyCode`, `startDate` / `endDate` bülten tarihi; boşsa son 30 gün, en fazla 366 gün, `EXCHANGE_RATE_001/002`), `GET currencies`. Kurları `EXCHANGE_RATE_SYNC` işi (`ExchangeRateSyncJob`, saatte bir) TCMB bülteninden yazar; çekilen dövizler işin `Currencies` parametresidir (varsayılan `USD,EUR,GBP`, USD her zaman). Kurlar ve AI maliyeti yerel para birimiyle tutulur: `CurrencyCodes.LocalCurrencyCode` = `"TRY"` → `ExchangeRates.LocalCurrencyCode` (tekil anahtar Source + CurrencyCode + LocalCurrencyCode + RateDate), `AiRequestLogs.LocalCurrencyCode` / `ExchangeRate` (1 USD) / `LocalCost` (= `CostUsd * ExchangeRate`); raporlarda `TotalLocalCost` + `LocalCurrencyCode`. Kur yokken yazılan logu iş sonradan doldurur (`FillMissingLocalCostsAsync`). Elle çekme `BackgroundJobsController` `run-now`. Tablo / kolonlar: `Migrations/Ai/2026-12-11/AddAiLocalCost.sql` (API açılırken `AiCostSchemaInstaller` kurar); menü: `Migrations/2026-12-12/AddExchangeRatesMenu.sql`. Client: `/admin/exchange-rates` (Döviz Kurları). |
| `DatabaseSchemaController` (`Controllers/Settings/`, `api/DatabaseSchema`) | `DatabaseSchemaService` | — | Veritabanı şeması, sınıf `[SystemAdminRequired]`: `GET` bütün tabloları kolonları ve yabancı anahtarlarıyla döner (SQL Server kataloğu `sys.*`; EF modeli değil, kodda karşılığı olmayan tablolar da görünür). Yalnız tanım okunur, tablo verisi dönmez. Tablonun hangi uygulamaya ait olduğu ad ön ekinden bulunur (`DatabaseSchemaGroups`, en uzun ön ek kazanır; eşleşmeyen "Diğer", `_Bak_` içeren "Yedek Tablolar"); **yeni uygulama ya da yeni ön ekli tablo eklenince oraya yazılır**. Client: `/system/db-schema`; menü: `Migrations/2026-12-12/AddDatabaseSchemaMenu.sql` |

---

## 10. Geliştirme Notları

- **TFM**: `net10.0` — değiştirme
- **Nullable**: Tüm projelerde `enable`
- **ImplicitUsings**: Api projesinde `enable`
- **DB**: SQL Server, `ConnectionStrings:DefaultConnection`
- **JWT Config**: `Token:SecurityKey`, `Audience`, `Issuer`, `AccessTokenExpirationMinutes`, `RefreshTokenExpirationMinutes`
- **API Docs**: `/scalar/v1` (Scalar UI, BluePlanet theme), şema `/openapi/v1.json`. Development'ta açıktır; diğer ortamlarda yalnız
  Sistem Yöneticisi, e-posta / şifre + e-posta koduyla girer (kod şirket ayarına bakılmadan her zaman istenir). Giriş sayfası
  `wwwroot/api-docs/login.html`, uçları `ApiDocsLoginController` (`api-docs/login`, `verify`, `resend`; IP başına dakikada 10
  istek), çerez ve kural `Api/OpenApi/ApiDocsAccess`. Oturum 2 saattir, API yeniden başlayınca düşebilir; çerez yalnız belgeyi
  açar, API uçlarında yetki vermez. Girişsiz şema isteği 401 alır.
- **Klasör yapısı**: Repository'ler `Concretes/Repositories/`, Service'ler `Concretes/Services/`
- **Arka plan işleri (SQL'den yönetilir)**: Zamanlanmış işler `BackgroundService` yazılarak değil, `IScheduledJob` (Application/Services/BackgroundJobs) uygulanıp `services.AddScoped<IScheduledJob, XxxJob>()` ile kaydedilerek eklenir. Tek zamanlayıcı `ScheduledJobHostedService` (Persistance) 15 sn'de bir `dbo.BackgroundJobs`'u okur: iş açık ve `NextRunDate` geçmişse satırı kilitler (`LockedUntil`, çok sunuculu güvenli), işi kendi scope'unda çalıştırır, sonucu (`LastRunStatus`, süre, işlenen kayıt, hata) yazar. Yayında zorla kapatılan örnek kilidini bırakamaz: kilidin sahibi (`LockedBy` = `sunucu:süreç no`) aynı sunucuda artık çalışmıyorsa iş hemen devralınır (`BackgroundJobInstance`); başka sunucunun kilidi süresi dolana kadar beklenir. Her işin kendi parametreleri `dbo.BackgroundJobSettingDefinitions`'ta tanımlıdır (ExtensionSettingDefinition deseni: anahtar = options property adı, `DataType` int/decimal/bool/string, `DefaultValue`, `MinValue`/`MaxValue`, `IsActive`), değerleri `dbo.BackgroundJobSettings`'tedir (tanım başına tek satır, API'den yazılırken tip ve sınır doğrulanır). Çözümleme: değer → tanımın varsayılanı → appsettings (pasif tanım yok sayılır); `IBackgroundJobService.BindSettingsAsync` bunu options nesnesine uygular. İş yeni parametre eklerse `BackgroundJobSettingSeed` ile tanımına yazar; tanım açılışta eksikse eklenir. Satır yoksa iş ilk çalışmasında appsettings değerleriyle kendini açar. İşin ait olduğu uygulama yanıtta `appCode` ile döner (`BackgroundJobCodes.AppCodeOf`; tek uygulamaya ait olmayan iş `SYSTEM`); **yeni iş eklenince buraya da yazılır**, yoksa Arka Plan Servisleri ekranında uygulaması boş görünür. Kayıtlı işler: `MARKETPLACE_QUESTION_SYNC`, `WMS_ORDER_SYNC`, `EXCHANGE_RATE_SYNC`, `APP_LOG_CLEANUP`. `SmartAlertWebhookWorker` ve `WmsOrderWebhookWorker` bu yapıya dahil değildir (kuyruk tüketicisi). Migration: `Migrations/2026-09-22/AddBackgroundJobs.sql`.
- **Terminalden yayın koruması (`DeployController`)**: istek önce `[DeployAllowedIp]` (izinli IP: `dbo.DeployAllowedIps`
  aktif kayıtları, her istekte okunur; kayıt yoksa / okunamazsa `DeploySettings.DefaultAllowedIps`), sonra
  `[DeployKeyRequired]` (`X-Deploy-Key`, anahtar appsettings `Deploy:Key`'de kalır) ile doğrulanır. İzinsiz IP 403 alır ve
  `dbo.BlockedIps`'e yazılır (`IBlockedIpService`); `BlockedIpMiddleware` o IP'nin bütün isteklerini keser (liste dakikada
  bir okunur). Yerel ağ adresi ve doğru anahtar gönderen IP engellenmez, yalnız reddedilir. İstemci IP'si
  `Api/Common/ClientIp`'ten okunur: `X-Forwarded-For`'a yalnız bağlantı iç ağdan (proxy) geldiyse güvenilir. Her yayın ve
  reddedilen istek `IDeployNotificationService` ile varsayılan mail hesabından (`MailSettings.IsFirst`)
  `dbo.DeployNotifyEmails` alıcılarına mail atar (alıcı yoksa hesabın kendi adresine). DB okumaları `IDeployAccessService`'te.
  Tablolar: `Migrations/2026-12-11/AddDeploySecurity.sql` (gömülü, API açılırken `DeploySchema` yoksa kurar;
  izinli IP tablosu kurulurken varsayılan IP eklenir).
- **API sürümü**: `Presentation/Api/version.json` (`Major.Minor.Patch.Build`, `BuildDate`). `BuildNumber.targets` her Release
  build'de (Visual Studio "Yayımla" dahil) `Build`'i bir artırır, tarihi yazar ve assembly sürümüne verir; Debug build
  dokunmaz, başarısız build numara tüketmez. Elle yalnız Major / Minor / Patch değiştirilir. Sürüm publish'teki
  `Api.deps.json`'a da girer (`"Api/1.0.0.12"`); yayın aracı sürümü oradan okur.
- **Her commit mesajının başına API sürümü ve build tarihi eklenir** (`v1.0.0.12 (22.10.2026 10:46) - fix`; açıklama
  yazılmadan atılan commit'te yalnız sürüm). Bunu `tools/git-hooks/commit-msg` hook'u (`commit-version.js`)
  `version.json`'dan okuyarak yapar; mesaja elle yazılmaz. Mesaj zaten sürümle başlıyorsa (amend, rebase) ya da
  `fixup!` / `squash!` commit'iyse dokunulmaz; hata olursa commit engellenmez. Hook `core.hooksPath` ile çalışır; Api
  projesi her build'de değeri kontrol edip gerekirse ayarlar (`tools/git-hooks/GitHooks.targets`), elle:
  `git config core.hooksPath tools/git-hooks`. Client reposundaki hook'la aynı kurallar.
- **Sürüm notları (`ReleaseNotesController`, `api/ReleaseNotes`)**: `dbo.ReleaseNotes` (`Target` `Client` / `Api`,
  `Version`, `ReleaseDate`, `Content`, `IsEditedInPanel`, `IsDeleted`; `Target + Version` benzersiz). Client'taki Sürüm
  Notları sayfası `access` / `list` ile okur; `save` / `delete` yalnız Sistem Yöneticisi. Yayın aracı (client reposunda
  `tools/publish`) `publish-client` / `publish-api` isteğinde `releaseNotes` alanıyla bütün `v<sürüm>.txt` notlarını
  gönderir, `IReleaseNoteService.SyncFromDeployAsync` olmayanı ekler, değişeni günceller; panelde düzeltilen
  (`IsEditedInPanel`) ve silinen (`IsDeleted`, kayıt tutulur) not değiştirilmez / yeniden eklenmez. API notları bu
  reponun `ReleaseNotes/` klasöründedir: madde `sonraki-surum.txt`'ye yazılır, `api.js` yayında `v<sürüm>.txt`'ye taşır.
  Tablo: `Migrations/2026-12-11/AddReleaseNotes.sql` (gömülü, `DeploySchema` kurar).
- **Ana sayfa içeriği**: `POST api/HomeContent/get` (giriş istemez, 5 dk önbellek) aktif eklentilerin adını ve logosunu,
  aktif referansları, aktif iş ortaklarını ve satıştaki lisansları (deneme hariç) döner (`IHomeContentService`). Referanslar ve
  iş ortakları aynı tablodadır, `dbo.SiteReferences` (`Migrations/2026-12-12/AddSiteReferences.sql`), türü `Kind`'dır
  (`SiteReferenceKinds`: `reference` Referanslar sayfasında, `partner` ana sayfanın girişinde logo + `PartnerTitle` /
  `PartnerTitleEn` ile; `Migrations/2026-12-17/AddSiteReferencePartners.sql` API'den önce, ilk ortaklar
  `SeedSitePartners.sql` API'den sonra). Yönetimi `SiteReferencesController` (`list` / `save` / `delete`, yalnız Sistem
  Yöneticisi): `save`'de `OrderIndex` türü içindeki sıradır, diğerleri kayar; ad tekliği de tür içindedir, iş ortağında yazı
  zorunludur (`SITEREF_006` / `SITEREF_007`); logo adresi https olmalı. Koda firma adı / logo yazılmaz.
- **Uygulama bazında AI kullanımı**: `POST api/AiRequestLogs/reports/apps` (`IAiAppUsageReportService`). Kaynak → uygulama
  eşlemesi `AiRequestSources.AppCodeOf`; **yeni AI kaynağı eklenince buraya da yazılır** (yoksa "Diğer" görünür). Maliyet
  alanları ve şirket dökümü yalnız Sistem Yöneticisi'ne dolu gelir, şirket kullanıcısına null / boş döner. Harcanan kredi
  (`Credits`; toplam, uygulama, kaynak, gün, şirket) herkese döner: dolar maliyeti toplanıp `AiCreditCalculator.SpentCredits`
  ile çevrilir (krediden düşülenle aynı oran).
  Tek sohbetin / sorunun maliyeti: `POST api/AiRequestLogs/reports/record` (`appCode`, `recordId`; `[SystemAdminRequired]`):
  AI Sohbet logu `ConversationId`, diğer uygulamalar `SourceRecordId` ile bağlıdır.
- **Migration klasörleri** (`Infrastructure/Persistance/Migrations/`): katmana göre ayrılır — `Extension/` (extension tanımları/ayarları, Nebim, pazaryeri soruları, request log), `Ai/` (asistan, model, sağlayıcı, mesaj, tool gap), `Wms/` (WMS şeması, seed, üreteçler). Çekirdek (Domain) tabloları kök klasörde kalır. Yeni migration ilgili katmanın klasörüne yazılır.
  Aynı gün yazılan migration'lar katman klasörü altında **tarih klasörüne** (`yyyy-MM-dd`) konur: `Extension/2026-09-29/`, `Wms/2026-09-29/`.
  Böylece bir sürümde hangi script'lerin birlikte çalıştırılacağı klasörden okunur; kurulum script'leri (`CreateWmsDatabase.sql`, `Reset*`, `Seed*`, üreteçler) tarih klasörüne taşınmaz, katman kökünde kalır.
  **Çalıştırma sırası klasör içinde alfabetik değildir**; sıra bu dosyada ilgili bölümde yazılıdır.

### Sipariş takip + iade akışı (2026-09-29)
Müşteriye açık ekran: sipariş numarası → doğrulama kodu (SMS) → sipariş detayı → iade talebi.

| Tablo | İçerik |
|-------|--------|
| `dbo.VerificationCodes` | SMS doğrulama kodu: `ReferenceNumber` (sipariş no), `CompanyId`, `ExtensionId`, `Key` (NCHAR(6)), `IsActive`, `ExpireDate`. Yaşam döngüsü: oluşturmada `IsActive=0` → SMS iletilince 1 → doğrulanınca tekrar 0. Aynı belgeye birden çok kod istenebilir; eski kod iptal edilmez, süresi dolunca düşer. Süre şirket ayarı `verification_code_lifetime_seconds` (varsayılan 120 sn); aynı belge için iki kod isteği arasında `verification_code_resend_interval_seconds` (varsayılan 60 sn, 0 = sınırsız) geçmeden yeni kod üretilmez (`VERIFICATION_006`, 429) |
| `dbo.ReturnClaimReasons` | İade sebepleri — **şirket bazında tek tablo**: `CompanyId`, `ReturnCode`, `ReturnReasonDescription`, `SortOrder`, `IsActive`. Ayrı açıklama/eşleme tablosu yoktur. Belgeler `(CompanyId, ReturnCode)` ikilisiyle bağlanır: `WmsClaimLines`, `WmsInvoiceLines`, `ReturnClaims`, `ReturnClaimLines` |
| `dbo.AfterReturnClaimActions` | İade paketi teslim alınınca yapılacak işlem — **şirketten bağımsız ortak kod tablosu** (`CompanyId` yoktur): `ActionCode` (`UQ`), `ActionDescription`, `SortOrder`, `IsBlocked` (1 ise seçenek müşteriye sunulmaz; kod silinmez çünkü geçmiş belgeler FK verir — belge detayında açıklama okunmaya devam eder). Varsayılan seed: `REFUND`, `GIFTCARD`, `EXCHANGE`. `ReturnClaims.AfterReturnActionCode` → `(ActionCode)`. CRUD `api/wms/after-return-claim-actions` (`paged` gövdesi şirketsiz `AdminPaginationRequest`). Migration: `Migrations/Wms/2026-09-30/DropWmsAfterReturnClaimActionCompany.sql` |
| `dbo.ReturnClaims` / `dbo.ReturnClaimLines` | Site siparişi iade belgesi. Başlık: `ClaimNumber` (`ReturnClaimSequences`, biçim `1-RC-{sıra}`), `OrderNumber` (sağlayıcıdaki sipariş numarası; WMS sipariş belgesine bağ tutulmaz; müşteri kartı da tutulmaz, müşteri siparişten okunur), `StatusCode` (siteden senkron alanları tutulmaz: `CompanyExtensionId`, `ExternalClaimId`, `PayloadHash` yok), `ReturnReasonCode`, `AfterReturnActionCode`, `CustomerNote`, müşterinin talep ekranında bildirdiği `Iban` / `IbanAccountDescription` (hesap sahibi) ve `CustomerDescription` (müşteri adı; istekten değil sağlayıcıdan **maskelenmemiş** okunur — `IOrderTrackingService.GetOrderCustomerNameAsync`, çünkü müşteriye açık uçlar adı `B***k` biçiminde maskeler), `CargoExtensionId` (iade paketinin gönderileceği firma → `ExtensionDefinitions.Id`; firma kodu/adı belgede tekrar edilmez) + `CargoReferenceId` (açık gönderinin firmaya giden referans numarası = `ReturnClaimCargos.ReferenceNumber`; gönderi iptal edilince düşer), `CargoTrackingNumber`, `ReceivedDate`. Satır: **ürün, adet ve sebep** — ürün `ItemCode` / `ColorCode` / `ItemDim1Code` / `Barcode` ile taşınır; sitenin birleşik tedarikçi kodu (`NEBIMV3|EH-6023|017|M`) `SupplierItemCodeParser` ile ürün/renk/beden koduna ayrıştırılır, barkod verilmişse WMS kataloğundan (`WmsItemBarcodes`) çözülür. Ürün henüz aktarılmamış olabileceği için bu üç kolon katalog tablolarına **FK vermez** ve satır WMS sipariş satırına bağ tutmaz (`OrderLineId` yok); sağlayıcıdaki sipariş satırının kimliği `ExternalClaimLineId`'dedir ve satırın kalan iade adedi bununla hesaplanır; (+ ürün WMS kataloğunda yoksa müşterinin gördüğü sağlayıcı görseli `SourceImageUrl`; aktarılmış üründe görsel `WmsItemImages`ten okunur) — tutar ve depo/yerleştirme alanı taşınmaz (tutar sipariş satırından, depo bilgisi iade kabul edildiğinde açılan depo belgesinden okunur). Belgeyi **müşteri** açtığı için bu iki tabloda **hiçbir kullanıcı kolonu yoktur** (`CreatedUserId`/`LastUpdatedUserId` ve `ReceivedByUserId` dahil); yerine `CreatedIp` tutulur (üreteçte `NO_AUDIT_USER` kümesi, EF konfigürasyonunda `Ignore`) |
| `dbo.ReturnClaimCargoCompanies` | İade ekranında sunulan kargo şirketleri: `CargoExtensionId` → `ExtensionDefinitions` (kod + ad oradan okunur, tabloda kargo firması kodu tutulmaz; tekillik `UQ(CompanyId, CargoExtensionId)`), `CustomerNo` (anlaşmalı gönderi no), `AccountTitle`, `SortOrder` |
| `dbo.ReturnClaimCargos` | **İade talebi ↔ kargo firması çapraz tablosu**: talebe istinaden kargo servisinde açılan gönderinin bilgileri. `ReturnClaimId` → `ReturnClaims` (cascade) + belgede okunabilir kalsın diye `ClaimNumber` ve `OrderNumber`, `CargoExtensionId` → `ExtensionDefinitions` (firma adı tekrar edilmez), `ReferenceNumber` (firmaya giden entegrasyon kodu: `dbo.CargoReferenceNumbers` SEQUENCE'inden alınan sürekli artan 10 haneli sayı, `UQ(CompanyId, ReferenceNumber)`), `TrackingNumber`, `TrackingUrl`, `PaymentType`, `PieceCount`/`Desi`/`Kg`, `IsCancelled` + `CancelledDate`. Gönderinin ayrı durum kod tablosu **yoktur**; tablo yalnızca oluşturulan gönderinin bilgisini taşır. Belgeyi müşteri açtırdığı için kullanıcı kolonu yoktur, `CreatedIp` tutulur. Bir talebin aynı anda tek açık gönderisi olur (`UQ_WmsReturnClaimCargos_OpenClaim`, `WHERE IsCancelled = 0`); iptalden sonra yenisi açılabilir ve yeni bir referans numarası alır. Firmada açılan gönderinin kendi kaydı (ZPL etiket dahil) `dbo.CargoShipments`'ta, ham istek/cevap `dbo.ExtensionRequestLogs`'tadır; burada saklanmaz |
| `dbo.BeforeReturnClaimInstructions` | İade öncesi müşteriye gösterilen maddeler (`CompanyId` + `SortOrder` ile sıralı, `UQ(CompanyId, SortOrder)`) |
| `dbo.ReturnClaimPolicies` / `dbo.ReturnClaimAutoApprovalRules` | İade Kuralları: şirket başına tek satır (değişim, fotoğraf, hediye çeki, otomatik onay açık / kapalı) ve otomatik onay kuralları. Satır yoksa hepsi kapalıdır |
| `dbo.OrderTrackingPromotions` | Müşterinin sipariş sayfasındaki kampanya şeridi ve önerilen ürünler; şirket başına tek satır, satır yoksa ikisi de kapalıdır |
| `dbo.ReturnClaimPhotos` | Müşterinin talep satırına eklediği fotoğraflar: adres + dosya deposundaki kimlik; dosyanın kendisi `IFileUploadService`'tedir |
| `dbo.ReturnClaimOrderStatusSettings` | İade talebinde sitedeki siparişin geçeceği durum (şirket + site başına tek satır): aç / kapa + talep açılınca (tamamı / bir kısmı), onaylanınca, reddedilince; kod sitenin kendi durum kodu |
| `dbo.OrderTrackingSettingDefinitions` / `dbo.OrderTrackingSettings` | Takip ekranı ayarları (ExtensionSettingDefinition deseni): tanım `SettingKey` + tip/giriş biçimi/varsayılan, değer şirket bazında `UQ(CompanyId, SettingKey)`. Çözümleme: şirket değeri → tanımın `DefaultValue`'su (marka adı ikisinde de boşsa `Companies.Name`). Runtime anahtarları `WmsOrderTrackingSettingKeys`: `brand_name`, `logo_url`, `sms_extension_code`, `return_claim_valid_day_limit` (talep geçerlilik süresi, varsayılan 15 gün — `ValidUntil` bundan hesaplanır), `return_shipping_day_limit` (panel ayarı), `return_claim_approved_sms`, `return_claim_rejected_sms`, `ecommerce_extension_codes` (uygulamada kullanılan siteler) |

**HTTP** — `Presentation/Api/Controllers/OrderTracking/OrderTrackingController` (rota `order-tracking`, `api/` öneki yok).
**Rotada parametre taşınmaz**: şirket, sağlayıcı, sipariş ve belge numarası dahil her şey istek modelinde gelir,
bu yüzden okuma uçları da `POST` + `[FromBody]`'dir ve rotalar sabit segmentlerden oluşur. Modeller:
`OrderTrackingBrandRequest(CompanyId)`, `OrderTrackingOrderRequest(CompanyId, ExtensionId, OrderNo)`,
`WmsReturnCatalogRequest(CompanyId)`, `VerifyOrderTrackingRequest(+Key)`, `CreateWmsReturnClaimRequest`,
`WmsReturnClaimDecisionRequest(CompanyId, ClaimNumber, …)`, `CreateWmsReturnClaimCargoRequest`,
`CancelWmsReturnClaimCargoRequest`, `WmsCompanyReturnClaimRequest`.

Müşteriye açık uçlar (`[AllowAnonymous]`): `POST brand`, `POST order` (sorgulama özeti: durum, kargo firması,
takip no — ürün satırı ve tutar **dönmez**),
`POST order/detail` (tutarlar + adres + ürün satırları — satır tutarları müşteriye **KDV dahil** döner
(`UnitPrice` / `TotalAmount`); Ticimax satırdaki `Tutar` ve `KdvTutari`'nı **birim** bazında ve KDV hariç verir
(satır toplamı değildir: 2 adetlik 3.400 TL'lik satırda `Tutar` = 1.545,45), bu yüzden satır toplamı adetle çarpılarak
bulunur ve KDV satırın `KdvOrani`'yla eklenir (yuvarlama en sonda),
KDV hariç değerler `UnitPriceExcludingVat` / `TotalAmountExcludingVat` alanlarında da döner; her satır iade için
`ClaimedQuantity` (iptal edilmemiş taleplere girmiş adet) ve `ReturnableQuantity` (yeni talepte seçilebilecek kalan adet) taşır;
`order/verify` / `order/verify-phone` bu şekli `Order` alanında, erişim anahtarıyla döner (`OrderTrackingVerifiedResponse`);
fatura kesilmişse `InvoiceNumber` / `InvoiceDate` / `InvoiceUrl` (`FaturaUrl`, boşsa `EFaturaUrl`) de döner;
ödeme tipi iki alanla döner: `PaymentTypeCode` iade sınıfı — `OrderTrackingPaymentTypeCodes`: `CCPayment` / `BankPayment` / `GiftCodePayment` —
ve `ProviderPaymentTypeCode` sağlayıcının kendi sayısal kodu (ikas'ta null); kod→ad/sınıf eşlemesi Ticimax'ta
`TicimaxPaymentTypeMap`, ikas'ta `IkasPaymentTypeMap`'tedir),
`POST order/verification-code`, `POST order/verify`,
`POST return-reasons`, `POST after-return-actions` (şirketten bağımsız, istek modeli almaz), `POST before-claim-instructions`,
`POST return-claim` (iade talebi aç; kargo gönderisi de denenir, sonucu yanıtta), `POST return-claims` (siparişin talepleri),
`POST return-claims/detail` (tüm detay: kod açıklamaları + kargo + satırlar),
`POST cargo-companies`, `POST return-claims/cargos` (açılmış gönderiler).

**Sipariş erişim anahtarı (2026-12-22; güvenlik açığı kapatıldı):** müşteri sayfasının siparişe özel uçları yalnız doğrulanmış
siparişte çalışır. `order/verify` (SMS kodu) ve `order/verify-phone` (siparişteki telefon, son 10 hane; sipariş başına 5 yanlışta
15 dk kilit, IP başına dakikada 10) detayla birlikte rastgele bir anahtar döner (`IOrderTrackingAccessService.Issue`, bellekte
2 saat, şirket + site + sipariş no'ya bağlı). Anahtar `X-Order-Access` başlığıyla gelir (`OrderTrackingAccessHeader`), gövdede
taşınmaz; şu uçlar `Ensure` ile ister, yoksa / geçersizse **403 `ORDERTRACK_020`** (401 değil: panelin oturumunu kapatır):
`order/detail`, `order/return-cargo-tracking`, `return-claim`, `return-claims`, `return-claims/detail`, `return-claims/cargos`,
`promotions`, `return-claim/exchange-options`. Açık kalanlar bilerek açıktır: `brand`, `order` (özet), doğrulama uçları, katalog
listeleri, `return-claim/options`, `usage`, `link/*` (bağlantı anahtarı zaten erişimdir). Siparişe özel yeni müşteri ucu da
`[FromHeader(Name = OrderTrackingAccessHeader.Name)]` + `Ensure` ile yazılır. Anahtar sunucu belleğindedir: API yeniden başlayınca
müşteri yeniden doğrular. `order/dev-access` yalnız Development ortamında doğrulamasız anahtar verir (yerel geliştirme kısayolu),
canlıda 404'tür.

**Doğrulama yöntemi mağaza ayarıdır (2026-12-22, kullanıcı isteği):** Ayarlar → Doğrulama ve Erişim → `order_verify_method`
(`WmsOrderTrackingSettingKeys.OrderVerifyMethod`; `both` varsayılan, `sms`, `phone`; değerler `Domain.Enums.OrderVerifyMethods`,
tanım `Migrations/Wms/2026-12-22/AddOrderVerifyMethodSetting.sql`, gömülü, `AppSchemaInstaller`). `brand` ve panel ayarı
`VerifyMethod`'u döner; kapalı yöntemin ucu (`order/verification-code` + `order/verify` SMS'te, `order/verify-phone` telefonda)
**400 `ORDERTRACK_021`** verir. Yalnız ekranda gizlemek yetmez: yeni doğrulama ucu da `EnsureVerifyMethod` ile yazılır.

Eski WMS'e aktarım ucu (yetki ister): `POST return-claims/by-company` — şirketin taleplerini
`return-claims/detail` ile aynı tüm-detay şeklinde döner (`IWmsReturnClaimService.GetDetailByCompanyAsync`; belge numarası verilirse
tek belge, verilmezse tarih aralığı zorunlu — `WMS_RETURNCLAIM_012`, aralık `ClaimDate`'e uygulanır ve bitiş günü sonuna kadar kapsanır).

**Yetki**: controller sınıfı `[Authorize(AuthenticationSchemes = "Admin")]`, müşteriye açık uçlar metot bazında `[AllowAnonymous]`'tur.
Sınıf düzeyinde `[AllowAnonymous]` kullanılmaz — kullanılırsa metottaki `[Authorize]` etkisiz kalır (endpoint metadata'da
`IAllowAnonymous` bulunması yetkilendirmeyi atlatır). Personel işlemleri (yetki ister, aynı rota önekinde):
`POST return-claims/approve` ve `return-claims/reject` — istek yalnızca `CompanyId` + `ClaimNumber` ister
(belge numarası şirket içinde benzersizdir: `UQ_WmsReturnClaims_Number`; sipariş numarası ve sağlayıcı belgeden okunur).
(durum 4 Kabul / 5 Red; müşteriye şablondan üretilen SMS gider —
`return_claim_approved_sms` / `return_claim_rejected_sms` ayarları, {claimNumber}/{orderNumber}/{brandName}/{note} yer tutucuları.
Talep **oluşturulduğunda** da (`return-claim`, `link/return-claim`) commit ve kargo denemesinden sonra `return_claim_created_sms`
şablonuyla SMS gider ({note} = müşteri notu); hata talebi kesmez, yanıtta `isSmsSent` / `maskedPhone` / `smsError` döner
(migration `Wms/2026-11-18/AddWmsReturnClaimCreatedSmsSetting.sql`).
Üç SMS ayrı ayrı kapatılabilir (2026-12-14): `return_claim_created_sms_enabled` / `return_claim_approved_sms_enabled` /
`return_claim_rejected_sms_enabled` (`WmsReturnClaimSmsType`; varsayılan açık, kayıt yoksa açık; gömülü script
`Wms/2026-12-14/AddReturnClaimSmsSwitches.sql`). Kapalı SMS hata sayılmaz: karar yanıtında `IsSmsDisabled` döner, metni boş
bırakılabilir. Otomatik onaylanan talepte onay SMS'i kapalıysa yerine "talep alındı" SMS'i gider. Hediye çeki SMS'i bunlardan
bağımsızdır. Kararda
istekte `IsSendSms=false` verilirse SMS hiç gönderilmez; SMS gönderilemezse de karar korunur, yanıtta `isSmsSent=false` + `smsError`),
`POST return-claims/cargo` (iade kargosunu firmada aç), `POST return-claims/cargo/cancel` (gönderiyi iptal et),
`POST return-claims/cancel` (`WmsReturnClaimCancelRequest(CompanyId, ClaimNumber, Note)` — durum 9 İptal; açık kargo
gönderisi firmada da iptal edilir, firma iptali başaramazsa talep yine iptal edilir ve yanıtta `HasOpenCargo=true` +
`CargoError` döner; zaten iptal edilmiş talepte yalnızca açık kalan gönderinin iptali yeniden denenir, gönderi de yoksa
`WMS_RETURNCLAIM_013`; müşteriye SMS gitmez), `POST return-claims/delete` (`WmsReturnClaimDeleteRequest(CompanyId, ClaimNumber)` —
kalıcı silme; satırlar ve `ReturnClaimCargos` FK'deki `ON DELETE CASCADE` ile silinir; açık gönderisi olan talep
silinmez, önce iptal edilir: `WMS_RETURNCLAIM_014`).
İade talebi `IWmsReturnClaimService`'tedir (OrderTracking katmanı; `IOrderTrackingService` ile siparişi doğrular).
**İade ürün satırı + adet bazındadır** (2026-11-18): bir siparişe birden çok talep açılabilir, her talep kendi belge
numarasını ve kargo gönderisini alır; ancak bir adet yalnızca bir kez talep edilir. İptal edilmemiş her talep — açık (0),
kabul (4) **ya da red (5)** — satırın adedini tüketir; yalnızca iptal (9) adedi serbest bırakır. 2 adetlik satırın 1'i
talep edildiyse kalan 1 adet için yeni talep açılabilir. Talep satırı sipariş satırına `ExternalClaimLineId` (Ticimax
`WebSiparisUrun.ID`, ikas `orderLineItems.id`; satır kimliği bu yüzden metindir — `OrderTrackingItemResponse.LineId`) ile bağlanır; kimliği olmayan eski satırlar barkodla eşlenir. Kalan adet hesabı tek yerdedir:
`IOrderReturnClaimQuantityService` (sözleşme `OrderTracking.Application`, implementasyon
`OrderTracking.Persistance/Concretes/Services/Return/WmsOrderReturnClaimQuantityService`). `CreateAsync` satırı siparişte bulamazsa
`WMS_RETURNCLAIM_015`, kalan adet aşılırsa `WMS_RETURNCLAIM_016`, siparişte hiç kalan adet yoksa `WMS_RETURNCLAIM_002`
döner; ürün kodu / barkod / görsel istekten değil sipariş satırından yazılır. Eşzamanlı iki talebin aynı adedi alması
transaction içinde sipariş bazında `sp_getapplock` ile engellenir (kalan adet kilit altında yeniden okunur; kilit
alınamazsa `WMS_RETURNCLAIM_017`). Eski "siparişe tek açık talep" tekil indeksi `UQ_WmsReturnClaims_OpenOrder` kaldırıldı.
Belge numarası `ReturnClaimSequences`'ten (`1-RC-{sıra}`, bkz. 5.8),
`ValidUntil` = talep tarihi + `return_claim_valid_day_limit` ayarı (varsayılan 15 gün); yanıt gün sayısını `ValidDayLimit` ile de döner.
İade talebi yalnızca **Kabul (4)** veya **Red (5)** ile sonuçlanır: `ReturnClaimStatus`'ta ara taşıma durumları
(1 Yolda, 2 Depoya Ulaştı, 3 Kontrol Edildi) `IsActive = 0`'dır — satırlar silinmez, çünkü `WmsClaimStatusMappings`'teki
pazaryeri eşlemeleri ve geçmiş belgeler bu kodlara FK verir. Aktif kodlar: 0 Oluştu (yeni talep), 4, 5, 9 İptal.
**Sitedeki sipariş durumu (2026-12-14)**: iade talebinde sitedeki siparişin durumu **şirket + site bazındaki ayara** bağlıdır
(`dbo.ReturnClaimOrderStatusSettings`; satır yoksa ya da `IsEnabled = 0` ise sipariş durumu değişmez, varsayılan kapalı). Ayar
dört adım taşır: siparişin tamamı / bir kısmı için talep açılınca, onaylanınca, reddedilince; boş kod "o adımda değiştirme"dir.
Ekran: Ayarlar → Sipariş Durumu (`panel-settings` → `orderStatusSettings`, `IWmsReturnClaimOrderStatusSettingService`). Talep iptal
edilir ya da silinirse ve siparişin iptal / ret dışında başka talebi yoksa sipariş önceki durumuna döner (ayar sonradan kapatılmış
olsa da); başka geçerli talebi olan siparişte ret de durumu değiştirmez.
- Sözleşme `IOrderReturnStatusService` (OrderTracking), site başına `IOrderReturnStatusProvider`: seçilebilen durumları (`Statuses`) ve
  öneriyi (`SuggestedRule`) o verir, kural WMS'ten `IOrderReturnStatusRuleReader` ile okunur. Sağlayıcısı olmayan sitede (ikas:
  Admin API'si siparişin durumunu / etiketini değiştiren işlem vermiyor, 2026-12-21 bakıldı) liste boştur, ayar açılamaz. Yeni site
  yalnız sağlayıcı yazılarak eklenir.
- Shopify (`ShopifyOrderReturnStatusProvider`, 2026-12-21): Shopify'da mağazanın tanımladığı sipariş durumu yoktur, adım siparişin
  **etiketine** yazılır (`tagsAdd` / `tagsRemove`, izin `write_orders`). Kodlar `return_requested`, `partial_return_requested`
  (talep açılınca), `return_approved`, `return_rejected`; etiketler "İade Talebi Alındı", "Kısmi İade Talebi", "İade Onaylandı",
  "İade Reddedildi". Aynı anda tek iade etiketi durur (yenisi eklenince öteki iade etiketleri kalkar), mağazanın kendi etiketine
  dokunulmaz. İptal edilmiş ya da parası iade edilmiş sipariş değiştirilmez; talep kalkınca talep / onay etiketleri silinir, ret
  etiketi kalır. Okuma ve yazma `IShopifyOrderDetailService`'tedir; reddedilen istek `ORDERTRACK_016`.
- Ticimax (`TicimaxOrderReturnStatusProvider`): talep açılınca yalnız iade durumları (11, 16, 12, 13, 17, 9), sonuçlanınca bunlara ek
  7, 6, 18, 2, 4, 5 seçilir; iptal / silme seçtirilmez. Öneri 11 "İade Talebi Alındı" + 16 "Kısmi İade Talebi". İptal edilmiş ya da
  iadesi bitmiş sipariş değiştirilmez, mağazanın sitede değiştirdiği durum geri alınmaz, önceki durum Ticimax'ın durum geçmişinden
  okunur (kolon yok). Yazma `ITicimaxService.SetReturnStatusAsync`'tir: stok hareketi yapılmaz (`PreventStockOperation`), Ticimax
  e-posta göndermez, kargo takip bilgisi korunur.
- Hata talebi / kararı kesmez; `WmsOperationLogs`'a (modül `CLAIM`, aşama `Order`, kod `ORDER_STATUS_FAILED`) düşer, kararda
  `OrderStatusError` ile de döner; istek `ExtensionRequestLogs`'tadır. E-Ticaret SMS'te seçilen durumun metni açıksa müşteriye
  `return_claim_created_sms` / karar SMS'i yanında ikinci SMS gider: ikisinden biri kapatılır (iade SMS'i Ayarlar → SMS Metinleri'nden).
**İade Kuralları (2026-12-14)** — `OrderReturnPolicyController` (rota `order-tracking`), client `/otp/settings` (Değişim, Fotoğraf, Hediye Çeki, Otomatik Onay bölümleri). Dört özellik
`IWmsReturnClaimPolicyService`'ten okunur; hepsi kapalı başlar, kapalıyken iade akışı eskisi gibidir. Tablolar
`Migrations/Wms/2026-12-14/AddReturnClaimPolicies.sql` (gömülü, `AppSchemaInstaller` API açılırken kurar). Müşteri formu neyi soracağını
`POST return-claim/options`'tan öğrenir; kurallar talep açılırken sunucuda yeniden denetlenir.
- **Değişim**: müşteri satırın yerine istediği beden / rengi seçer (`return-claim/exchange-options`, `link/exchange-options`). Seçenekler
  siteden anlık okunur: aynı ürün kartının satıştaki, stoktaki ve **aynı fiyattaki** seçenekleri. Sözleşme `IOrderExchangeProvider`
  (OrderTracking); Ticimax, ikas ve Shopify seçenek verir (Shopify: `IShopifyOrderDetailService.GetLineProductsAsync` +
  `IShopifySiteProductService.GetByIdsAsync`, izin `read_products`), siparişi yalnız `CanCreateOrder` olan site (Ticimax) açar,
  diğerinde mağaza kendi açtığı siparişin numarasını yazar. Sağlayıcı kodu `OrderTrackingProviderCodes.Normalize` ile eşlenir
  (ikas'ın kayıtlı kodu `İkas`; 2026-12-21'e kadar eşleşmediği için ikas'ta değişim hiç sunulmuyordu). Siparişi hiçbir zaman API kendiliğinden açmaz: personel `return-claims/exchange-order`'ı çağırır.
  Stok o anda yeniden okunur; sipariş notundaki `İade talebi: {talep no}.` işareti siteden aranır, varsa ikincisi açılmaz. Sipariş eski
  fiyatla, ödenmiş ve kargo ücretsiz yazılır.
- **Hediye çeki**: `IOrderGiftVoucherProvider` (Ticimax; ikas ve Shopify 2026-12-21). Talep onaylanınca personel
  `return-claims/gift-voucher` ile açar; tutar ürünlerin toplamı + kuraldaki yüzdedir, personel değiştirebilir. Kod müşteriye SMS ile gider.
  ikas / Shopify'da çek siparişin müşterisine özel, bir kez kullanılan tutar indirimidir (`IIkasCouponService` / `IShopifyCouponService`,
  ayar `OrderGiftVoucherCoupons`: kod `IADE…`, panelde "İade Hediye Çeki", en az tutar yok, indirimli üründe ve kampanyayla birlikte
  geçer); indirimi siteden doğrulanmayan kod müşteriye gitmez. Siparişin müşteri kaydı yoksa `ORDERTRACK_014`, site reddederse
  `ORDERTRACK_015`. İzinler: ikas kampanya düzenleme; Shopify `write_discounts` + `read_customers`.
- **Fotoğraf**: istekte base64, satır başına en çok 3; `IImageNormalizer` 1600 px JPEG'e çevirir. Talep silinince dosyalar da silinir.
  Dosya yüklenemezse talep yine açılır.
- **Otomatik onay**: `WmsReturnClaimAutoApprovalMatcher`; boş koşul "fark etmez", **bilinmeyen değer koşulu sağlamaz** (talep personele
  kalır). Uyan talep normal onay akışından geçer, kuralın adı `ReturnClaims.ApprovalRuleName`'e yazılır. Değişim siparişi ve
  hediye çeki otomatik onayda da açılmaz; `return-claims/pending-actions` bekleyenleri verir.
- Sitede kayıt açan iki uç `WmsReturnClaimSiteActionLock` altında çalışır (`SiteActionDate`, `WMS_RETURNCLAIM_025`). Yeni site yalnız
  sağlayıcı yazılarak eklenir. Onay SMS metninde `{cargoCode}` iade kargo kodudur; gönderi açılmadıysa boş kalır.

**İade Talepleri listesi (2026-12-16)** — `POST return-claims/list` (`IWmsReturnClaimListService`): client `/otp/claims`'in
sayfalı listesi. Arama (talep / sipariş no, müşteri adı, kargo takip no) ve durum, iade nedeni, talep tipi, tarih aralığı (Türkiye
günü), fotoğraflı / fotoğrafsız süzgeçleri; satır müşterinin fotoğraflarını (`PhotoUrls`) taşır. Üretilmiş `api/wms/return-claims/paged`
bu ekranda kullanılmaz; yeni süzgeç buraya eklenir.

**İade raporu (2026-12-14)** — `POST return-claims/report` (sayılar, nedenler, en çok iade edilen ürün / beden, ortalama sonuçlanma
süresi) ve `return-claims/report/rate` (iade oranı; sipariş sayısı siteden okunduğu için ayrı ve yavaştır, sayısı okunamayan sitenin
nedeni satırında döner). Client `/otp/reports`. Günler Türkiye saatiyledir, iptal edilen talep orana girmez. Kolonlar
`AddReturnClaimReportFields.sql` (gömülü): satırda ürün / beden / tutar, belgede `DecidedDate` (onay ya da ret anı); önceki taleplerde
boştur. Yeni menü kayıtları `AddOrderTrackingFeatureMenus.sql` iledir ve elle çalıştırılır.
Uygulama **Ticimax**, **ikas** ve **Shopify** sitelerinde kullanılır (`OrderTrackingProviderCodes.Supported`; Shopify 2026-12-21,
kullanıcı kararı, gerçek mağazada denenmedi). Yalnız okunan site (`Readable`, Web Sitesi AI Asistanı'nda sipariş durumu ve iptal)
bugün yoktur. `IOrderTrackingOrderReader`
extension'ı doğrular ve siparişi koduna göre bir `IOrderTrackingOrderProvider`'dan (`OrderTracking.Persistance/Concretes/Services/Providers/`:
`TicimaxOrderTrackingProvider` → `ITicimaxService`, `IkasOrderTrackingProvider` → `IIkasService.GetOrderByOrderNumberAsync`,
`ShopifyOrderTrackingProvider` → `IShopifyOrderService.FindOrderAsync`) sağlayıcıdan
bağımsız `OrderTrackingProviderOrder` olarak okur; `OrderTrackingService` (takip ekranı, iade kuralları, maskeleme, SMS) ve
`OrderShipmentSourceService` (sipariş gönderisi) yalnızca bu modeli kullanır. Yeni sağlayıcı: provider sınıfı + DI kaydı + `Supported`'a (yalnız okunacaksa `Readable`'a) kod.
`ExtensionDefinitions.Code` Türkçe büyük harfle yazılmış olabilir (ikas'ın kodu `İkas`): veritabanı `Turkish_CI_AS` olduğu için SQL'de
`ikas` ile eşleşir, ama .NET `ToLowerInvariant` "İ"yi küçültmez — C#'ta kod karşılaştırması `OrderTrackingProviderCodes.Normalize` ile yapılır.
Sağlayıcı durumu `OrderTrackingOrderState`'e indirger (Received / InProgress / Delivered / Cancelled / Refunded / ReturnRequested). Ticimax: durum adı boş
ya da "Sipariş Alındı" → Received, adında `iptal` → Cancelled (`CancelledStatusKeywords`), `TeslimEdildi` → Delivered, 11 / 16 →
ReturnRequested (kapıda ödemeli siparişte kalan ürünlere yeni talep açılabilsin diye teslim edilmiş sayılır). ikas: sipariş
`status` CANCELLED / REFUNDED / DRAFT önce, sonra `orderPackageStatus` (UNFULFILLED → Received, DELIVERED → Delivered); kısmi iptalde
sipariş kapanmaz, iptal / iade (talebi) olan satırın iade edilebilir adedi 0'dır. ikas satır fiyatı birim ve KDV dahildir
(`finalPrice`), KDV hariç tutar satırın `taxValue` oranından geri hesaplanır; ikas görsel adresi ve fatura tarihi / adresi vermez (boş döner).
Shopify: iptal tarihi → Cancelled, ödeme REFUNDED → Refunded, gönderilmemiş → Received, bütün gönderiler teslimse Delivered
(`ShopifyOrderStatusKeys`). Ödeme tipini Shopify kodla vermez: kapıda, havale / EFT ya da elle girilen (`manual`) ödeme hesaba (IBAN),
yalnız `gift_card` hediye kartına, öteki ödeme sağlayıcıları (Shopify Payments, iyzico, PayTR…) karta iade sayılır (adından). Fatura
bilgisi yoktur. İade oranı raporunun sipariş sayısı `ordersCount`'tur (kesin değilse sayılmaz). İzinler: `read_orders` (60 günden eskisi
için `read_all_orders`), değişim ve öneri için `read_products`, hediye çeki için `write_discounts` + `read_customers`, sipariş etiketi için
`write_orders`.
`CanRequestReturn` iki koşulla hesaplanır (`OrderTrackingService.EvaluateReturnEligibility`): sipariş Received, Cancelled ya da Refunded olmamalı (sipariş henüz hazırlanmaya başlamamışsa, iptal ya da iade edilmişse iade edilecek bir şey yoktur; kapıda ödemede ve şirket `return_claim_requires_delivery` ayarını açtıysa — Ayarlar → Müşteri paneli, "Yalnız teslim edilen siparişe" — her ödeme tipinde sipariş Delivered ya da ReturnRequested olmalı; Web Sitesi AI Asistanı'nın İade düğmesi de bu ayara bakar) **ve** sipariş tarihinden bu yana şirket ayarındaki gün sayısı geçmemiş olmalıdır (`CompanySettings` → `return_claim_request_day_limit`, varsayılan 30, 0 = sınırsız; talep açıldıktan sonraki geçerlilik süresi ayrı ayardır: `return_claim_valid_day_limit`). Kargo takip numarası koşulu yoktur. Siparişin iade edilebilir tüm adetleri talep edilmişse de sipariş iadeye kapanır
("Siparişteki tüm ürünler için iade talebi oluşturulmuş."). Engel varsa gerekçeler müşteriye gösterilmek üzere `ReturnBlockReasons` (metin listesi) ile hem özet hem detay yanıtında döner; `CanRequestReturn` true ise liste boştur.
**İade edilemeyen ürünler** (Ayarlar → İade Talebi; `dbo.ReturnClaimExcludedProducts`, `IWmsReturnClaimExcludedProductService`,
panel ayarlarıyla birlikte kaydedilir): stok kodu / barkodu listedeki koda eşit ya da adında listedeki kelime geçen satırın
(`OrderReturnExclusion`) `IsReturnable`'ı false, `ReturnableQuantity`'si 0 döner; iade formu, sohbetten iade ve değişim bu adede
baktığından kendiliğinden uyar, `WmsReturnClaimService.CreateAsync` de böyle satırı reddeder (`WMS_RETURNCLAIM_031`). Siparişte
iade edilebilen satır kalmazsa sipariş iadeye kapanır. Yeni iade akışı ürünün iade edilebilirliğini kendisi hesaplamaz, bu
alanlara bakar.

**İade kargosu** — `IWmsReturnClaimCargoService` (OrderTracking katmanı, `OrderTracking.Persistance/Concretes/Services/Return/`): talebe istinaden
kargo firmasında gönderi açar, sonucu `dbo.ReturnClaimCargos`'a yazar ve talebin `CargoExtensionId` +
`CargoReferenceId` + `CargoTrackingNumber` alanlarını günceller (iptalde referans ve takip numarası düşer).
Müşteriye dönen `WmsReturnClaimCargoResponse` talep kimliği (`Id`, `ClaimNumber`, `OrderNumber`), firma adı ve
anlaşmalı gönderi numarası (`CargoCompanyName`, `CargoCustomerNo`) ile `CreatedDate` yanında gönderiye dair
**yalnızca** `IsCargoCreated` (gönderi açık mı; iptal edilende false) ve `CargoReferenceId` taşır — iade gönderisinde firmalar takip
numarası üretmez, paket şubeye bu numarayla verilir; paket ölçüsü/etiket/ham cevap belgede ve
`dbo.CargoShipments`'ta kalır. `WmsReturnClaimService.CreateAsync` talebi yazıp commit ettikten **sonra** bu servisi çağırır ve
**gönderi hatası talebi kesmez**: firma gönderiyi açamazsa talep açık kalır, hata `dbo.WmsOperationLogs`'a (modül `CLAIM`,
aşama `Cargo`) yazılır ve yanıtta `IsCargoCreated=false` + `CargoErrorMessage` döner — müşteri paketi firmanın anlaşmalı
gönderi numarasıyla (`CargoCustomerNo`) şubeye teslim eder. `POST return-claims/cargo` ucu gönderiyi
sonradan (hata ya da iptal sonrası) açmak içindir. Paket ölçüleri talep isteğinden gelir (`PieceCount`, `Desi`, `Kg`;
boşsa tek koli / 1 desi / 1 kg). Firmaya giden referans numarası `ICargoReferenceNumberService`
(`Extension.Application/Services/Cargo/`) ile `dbo.CargoReferenceNumbers` SEQUENCE'inden alınır:
sürekli artan 10 haneli sayı (1.000.000.000 - 9.999.999.999), transaction geri alınsa bile numara
tekrar üretilmez. Belge numarası alanına (DHL `billOfLandingId`) siparişin kendi numarası, iade
belge numarası ise gönderi içeriği ve açıklamasına yazılır; taraf adı şirketin firmadaki hesap
ünvanıdır (`ReturnClaimCargoCompanies.AccountTitle`).
Migration: `Migrations/Extension/2026-09-29/AddCargoReferenceSequence.sql`. Firma `ICargoSenderService` (`Extension.Application/Services/Cargo/`) ile seçilir: sağlayıcı kodundan
(`dhlcargo`, `arascargo`, `yurticicargo`, `suratcargo`, `hepsijetcargo`) ilgili kargo servisine devreder, tanımsız kod
`CARGO_002` verir; doğrulama, `CargoShipments` kaydı ve hata sarmalama her firmanın kendi servisindedir (`BaseCargoService`).
Firma yalnızca şirketin `ReturnClaimCargoCompanies` tanımında **aktif** ise seçilebilir (`WMS_RETURNCLAIM_005`).
Yön: paket müşteriden şirkete gelir. **Paketi veren taraf (shipper) siparişin müşterisidir**: ad, teslimat adresi
(mahalle + adres + adres tarifi), il/ilçe, telefon ve e-posta sağlayıcıdan (Ticimax) **maskelenmemiş** okunur
(`IOrderTrackingService.GetOrderCustomerContactAsync` → `OrderTrackingCustomerContactResponse`), belgede tekrar edilmez
ve şirketin DHL ayarlarından (`company_*`) **hiçbir taraf bilgisi okunmaz**. Paketi teslim alacak taraf (`Receiver`)
şirketin firmadaki hesabıdır (`ReturnClaimCargoCompanies.CustomerNo` + `AccountTitle`; numara tanımlı değilse
`WMS_RETURNCLAIM_010`) ve yalnızca iade ucu olmayan firmalarda normal gönderinin alıcısı olarak gider; DHL
`createReturnOrder`'da hesap sahibi zaten şirket olduğundan gönderilmez.
DHL'de taraf bloğunun `customerId` alanı **hiçbir zaman** dolu gitmez (her zaman null): numara dolu olduğunda DHL ad
alanının boş olmasını ister ve ikisini birlikte kabul etmez (hata 26086). DHL taraf alanlarında null da kabul
etmediği için değeri olmayan alanlar boş metin olarak gönderilir (hata 26029). Müşterinin adresi ve ili zorunludur
(hata 26074; `BaseCargoService` doğrulaması `CARGO_001`), ilçe boşsa il adı gönderilir. Müşteri bilgisi eksikse gönderi
açılmaz ama talep kesilmez (`CargoErrorMessage`). Ödeme tipi 2 "alıcı öder"dir: paketi şirket öder, müşteri şubeye
takip numarası / anlaşmalı gönderi no ile teslim eder.
Talep iptal edilmişse gönderi açılmaz (`WMS_RETURNCLAIM_007`), açık gönderisi varsa ikincisi açılmaz (`WMS_RETURNCLAIM_008`;
eşzamanlı istekte firmada açılan gönderi geri alınır), iptal edilecek gönderi yoksa `WMS_RETURNCLAIM_009`.
DHL iptali iki uçtan yapılır: barkodu alınmış gönderi (`ShipmentId` dolu) `PUT barcodecmdapi/cancelshipment`, barkodsuz sipariş
`PUT standardcmdapi/cancelorder/{referenceId}` (gövdesiz). İade gönderisi `createReturnOrder` ile barkod adımı olmadan açıldığı
için her zaman ikincisiyle iptal edilir; `cancelshipment` `ShipmentId`'yi zorunlu tutar (DHL hata 4002 / 26113).

**SMS** — `ISmsSenderService` (Extension) şirketin `sms` kategorisindeki aktif extension'ını (ya da `OrderTrackingSettings.SmsExtensionCode`'u) seçip `INetGsmService` / `ITelsamService`'e devreder. Kimlik bilgileri `CompanyExtensionSettings`'tedir: netgsm → `user_name`, `password`, `message_header`; telsam → yalnızca `user_name`, `password` zorunlu (`POST {base_url}/sms/create` SingleSms, Basic auth, `type=1`/`sendingType=0`); `sender` opsiyoneldir, boşsa hesabın onaylı başlığı `POST {base_url}/sms/list-sender` ile çözülüp 30 dk önbelleklenir, `title` paket başlığı (5-50 karakter, varsayılan `Dogrulama Kodu`), `encoding` 0/1/2. Gönderim başarısızsa doğrulama kodu **aktif edilmez**.

**Sipariş bağlantısı (SMS doğrulamasız link)** — `dbo.OrderTrackingLinks` (Extension, `AIMessageDbContext`): şirketin müşteriye
gönderdiği bağlantı; açan müşteri SMS doğrulaması yapmadan sipariş detayını görür ve iade talebi açar. Sipariş `Token` ile
temsil edilir (32 bayt rastgele, base64url, `UQ_OrderTrackingLinks_Token`); şirket / sağlayıcı / sipariş numarası istekten
değil kayıttan okunur. Kolonlar: `CompanyId`, `ExtensionId`, `OrderNumber` (sağlayıcının döndüğü biçim), `ExpireDate`
(şirket ayarı `order_tracking_link_lifetime_days`, varsayılan 30, en fazla 365), `IsActive` (personel kapatır; kapalı ve
olmayan bağlantı müşteriye aynı hatayı verir), `CreatedUserId`, `AccessCount` + `LastAccessDate` (tek UPDATE ile artar),
`SmsSentDate`. Servis `IOrderTrackingLinkService` (`OrderTracking.Persistance/Concretes/Services/`); adres kayıtta
tutulmaz, `IClientAppUrlResolver.BuildUrl("order-tracking/link/{token}")` ile üretilir: aynı API'yi birden çok frontend
kullandığı için (hub.raftakip.com, sellenticai.com) adres isteği yapan panelin `Origin` başlığından alınır — yalnızca
`Cors:AllowedOrigins` içindeyse ve API'nin kendi adresi değilse; aksi halde `ClientApp` ayarı (`Api/Services/ClientAppUrlResolver`). Personel uçları (yetki ister):
`POST links` (sipariş sağlayıcıda doğrulanır; `IsSendSms` true ise bağlantı `SendOrderSmsAsync` ile teslimat telefonuna gider,
SMS hatası bağlantıyı geri almaz → `IsSmsSent=false` + `SmsError`), `links/paged` (`PaginationRequest`, arama sipariş no),
`links/status` (aç/kapa), `links/sms` (yeniden gönder; kapalı/süresi dolmuş bağlantı gönderilmez), `links/providers`
(şirkette etkin, `OrderTrackingProviderCodes.Supported` içinde ve uygulamada kullanılan sağlayıcılar). Müşteri uçları (`[AllowAnonymous]`, gövde
yalnızca `Token`): `link/order` (bağlam + detay, açılışı sayar), `link/return-claims`, `link/return-claim`
(`CreateWmsReturnClaimByLinkRequest(Token, Claim)` — `Claim` içindeki kimlik alanları yok sayılır). Hatalar: `ORDERTRACK_008`
geçersiz/kapalı (404), `ORDERTRACK_009` süresi dolmuş (410), `ORDERTRACK_010` anahtar boş. İstemci: `/order-tracking/link/:token`
(public sayfanın bağlantı modu) ve `/otp/order-links` (personel listesi).

**Uygulamada kullanılan siteler (2026-12-12)** — şirket hangi e-ticaret sitelerini kullandığını `OrderTrackingSettings` →
`ecommerce_extension_codes` ayarında tutar (virgülle kodlar, `ticimax,ikas`; client: `/otp/settings?section=sites`, `/otp/setup`).
Satır **yoksa** şirkette etkin bütün siteler, değer **boşsa** hiçbiri kullanılır. `IOrderTrackingSiteSelectionService` (sözleşme
`OrderTracking.Application`, implementasyon `OrderTracking.Persistance/Concretes/Services/Queries/WmsOrderTrackingSiteSelectionService`) okur; kapalı sitede
`ORDERTRACK_011` (404) döner. Denetlenen yerler: siparişle çalışan müşteri uçları (`order*`, `return-claim`, `return-claims`,
`return-claims/detail`, `return-claims/cargos` — controller'da), `links` ve `links/providers`. `IOrderTrackingOrderReader`'a
**konmaz**: personelin kapatılan siteden gelmiş talepleri sonuçlandırması ve gönderilmiş `link/*` bağlantıları çalışmaya devam eder.
Siparişle çalışan yeni bir müşteri ucu eklenirse aynı denetimi çağırır. Migration:
`Migrations/Wms/2026-12-12/AddWmsEcommerceExtensionSetting.sql` (tanım), `AddOrderTrackingSetupMenus.sql` (menüler).

**Kullanım verileri (2026-12-13)** — müşterinin sipariş takip sayfasında yaptığı her işlem `dbo.OrderTrackingUsageEvents`'e
yazılır (`Migrations/Extension/2026-12-13/AddOrderTrackingUsageEvents.sql`, API'den önce çalıştırılır; `IOrderTrackingUsageService`).
Sayfa `POST order-tracking/usage` ile bildirir (müşteriye açık, IP başına dakikada 60): bağlantıda şirket / site anahtardan
çözülür, panelde istekteki site şirketin kullandığı sitelerden değilse kayıt yapılmaz. `EventType` / `Source` kodları
`OrderTrackingUsageCodes`'tadır; yeni işlem eklenirse tablodaki CHECK de güncellenir (`powered_by`, sayfanın altındaki "Powered by"
bağlantısı: `AddOrderTrackingPoweredByUsage.sql`, API'den önce). Kişi = tarayıcıda üretilen rastgele
`VisitorId`; ad, telefon, IP ve sipariş numarası yazılmaz. Panel `POST order-tracking/usage/stats` `{companyId, days}` ile
okur (gün Türkiye günü; client: `/otp/settings?section=usage`). `ReferrerHost` (`AddOrderTrackingUsageReferrer.sql`, ilk scriptten sonra,
API'den önce) sayfanın açıldığı sitenin alan adıdır. `page_open` yalnız sayfa ekranda görününce bildirilir: mağaza sayfayı kendi
sitesine gizli gömerse site trafiği açılış sayılmasın.

**Kampanya ve Öneri (2026-12-14)** — müşterinin sipariş detayının altındaki kampanya şeridi ve önerilen ürünler
(`IWmsOrderTrackingPromotionService`, `dbo.OrderTrackingPromotions`; gömülü script `AddOrderTrackingPromotions.sql`, CHECK'e
`banner_click` / `product_click` de eklenir). Ayar `panel-settings` → `promotion` ile okunur / kaydedilir; istekte yoksa dokunulmaz.
Müşteri sayfası `POST order-tracking/promotions` (bağlantıda `link/promotions`) ile sipariş bilgisinden ayrı okur: siteye giden istek
yavaş ya da hatalıysa siparişi bekletmez, boş döner. Ürünleri site bazlı `IOrderRecommendationProvider` (Extension) seçer: Ticimax,
ikas ve Shopify (2026-12-21): aynı kategoriden (`related`), indirimdeki ya da en yeni; siparişteki, stokta olmayan ve görselsiz ürün
önerilmez. ikas'ta sitenin en yeni 100 ürünü okunur (`IIkasService.GetNewestSiteProductsAsync`), kategori ve indirim onların içinden
seçilir; Shopify'da kategori yerine ürünün türü (Product type) kullanılır (`IShopifySiteProductService.GetNewestAsync`, izin
`read_products`), ürün Online Store'da yayında değilse önerilmez. Ortak kurallar `OrderRecommendationCandidates`'tadır. Ürün
listesi 30 dk, siparişin önerisi 10 dk önbellektedir. Yeni site yalnız sağlayıcı yazılarak eklenir.

**Müşteri paneli ayarları (2026-12-13; menüdeki adı "Ayarlar")** — `POST order-tracking/panel-settings` `{companyId}` okur, `…/panel-settings/save`
kaydeder (`IWmsOrderTrackingPanelSettingService`; personel, yetki ister; client: `/otp/settings`). Ekran tek formdur,
değerler iki yerde durur: görünüm, destek, talep geçerlilik süresi ve SMS metinleri `OrderTrackingSettings`'te; kod / bekleme /
bağlantı süreleri, iade süresi ve `return_claim_request_enabled` `CompanySettings`'te (`OrderTrackingService` yazıldığında Extension'daydı ve WMS'e
referans veremiyordu; okuduğu ayarlar bu yüzden buradadır). Sipariş durumu ayarı site bazında olduğundan kendi tablosundadır
(bkz. "Sitedeki sipariş durumu"); istekte `orderStatusSettings` yoksa dokunulmaz. Boş ya da varsayılanla aynı değer saklanmaz. Müşteri sayfası görünümü ve
kuralları `order-tracking/brand` yanıtından alır; yeni bir görünüm ayarı `WmsOrderTrackingSettingKeys`, ayar servisi,
`WmsOrderTrackingSettingResolver` ve tanım migration'ına birlikte eklenir. `return_claim_request_enabled` = false iken
`CanRequestReturn` false döner ve talep oluşturma (panel ve `link/*`) reddedilir; açılmış talepler etkilenmez. SMS metinlerinin
varsayılanları `WmsReturnClaimSmsDefaults`'tadır; istekte `smsEnabled` yoksa SMS anahtarlarına dokunulmaz. Şirketin değiştirdiği
bütün sipariş takip ayarları bu ekrandadır (siteler, SMS operatörü, iade nedenleri, bilgilendirme maddeleri, iade kargosu ve iade
kuralları kendi uçlarıyla), ayrı menü açılmaz; bütün şirketlere ait tanımlar menüde "Platform Tanımları" grubundadır ve yalnız
Sistem Yöneticisi'ne atanır (menü script'i `Wms/2026-12-14/MergeOrderTrackingSettingMenus.sql`, client yayınlandıktan sonra elle
çalıştırılır). Migration: `Wms/2026-12-13/AddOrderTrackingPanelSettings.sql` (çalışmadan API
çalışır, yalnız yeni alanlara değer girilemez).

**Migration sırası** (kurulu DB):
`Extension/2026-09-29/AddVerificationCodes.sql` → `Extension/2026-09-29/AddNetGsmExtension.sql` → `Extension/2026-09-29/AddTelsamExtension.sql` → `Wms/2026-09-29/AddWmsReturnClaimReasons.sql` → `Wms/2026-09-29/AddWmsAfterReturnClaimActions.sql` → `Wms/2026-09-29/AddWmsReturnClaims.sql` → `Wms/2026-09-29/AddWmsReturnClaimCargoCompanies.sql` → `Wms/2026-09-29/AddWmsBeforeReturnClaimInstructions.sql` → `Wms/2026-09-29/AddWmsOrderTrackingSettings.sql` → `Wms/2026-09-29/MergeWmsClaimStatusDesc.sql` → `Wms/2026-09-29/RenameWmsClaimStatus.sql` → `Wms/2026-09-29/RenameWmsReturnClaimTables.sql` → `Wms/2026-09-29/AddWmsReturnClaimCargos.sql` → `Wms/2026-09-29/DropWmsReturnClaimCargoWarehouse.sql` → `Wms/2026-09-29/AddWmsReturnClaimCargoReference.sql` → `Wms/2026-09-30/DropWmsAfterReturnClaimActionCompany.sql` → `Wms/2026-09-30/AddWmsReturnClaimIban.sql` → `Wms/2026-09-30/AddWmsReturnClaimValidDayLimitSetting.sql` → `Wms/2026-09-30/DeactivateWmsReturnClaimTransitStatuses.sql` → `Wms/2026-09-30/AlterWmsReturnClaimLineItemCodes.sql` → `Wms/2026-09-30/DropWmsReturnClaimSourceColumns.sql` → `2026-10-10/AddReturnClaimRequestDayLimitSetting.sql` (çekirdek şirket ayarı: `order_tracking` kategorisi + `return_claim_request_day_limit`) → `Wms/2026-10-10/AddWmsAfterReturnClaimActionIsBlocked.sql` → `2026-10-13/UpdateReturnClaimRequestDayLimitDefault.sql` (`return_claim_request_day_limit` varsayılanı 15 → 30) → `Extension/2026-10-13/AddOrderTrackingLinks.sql` (`dbo.OrderTrackingLinks` + `order_tracking_link_lifetime_days` ayarı; `order_tracking` kategorisini de kendisi ekler, 2026-10-10 çalışmamış veritabanında da hata vermez) → `Wms/2026-11-18/DropWmsReturnClaimOpenOrderIndex.sql` (iade satır/adet bazına geçti: `UQ_WmsReturnClaims_OpenOrder` kaldırılır) → `Wms/2026-11-18/AddWmsReturnClaimCreatedSmsSetting.sql` (`return_claim_created_sms` şablonu)

### WMS Sipariş Aktarımı (pazaryeri / website → WmsOrders)
- **Katmanlar**: sözleşme `Wms.Application/Services/{IWmsOrderImportService, IWmsOrderSyncService, IWmsOrderSourceAdapter}`, normalize model `Wms.Application/DTOs/OrderImport/` (`WmsOrderImportRequest`: müşteri + adresler + satırlar + kargo, tutarlar KDV dahil birim). İmplementasyon `Wms.Persistance/Concretes/Services/OrderImport/` (`WmsOrderImportService` tabloları açar, `WmsOrderSyncService` mağazaları tarar, `WmsOrderSyncJob` periyodik çalışır — `dbo.BackgroundJobs` → `WMS_ORDER_SYNC`), sağlayıcı çevirileri `OrderImport/Adapters/` (trendyol, hepsiburada, ikas, shopify, boyner, beymen, ticimax; ideasoft ham JSON döndüğü için yok). HTTP: `Controllers/Wms/Import/WmsOrderImportController` → `api/wms/order-import/{sync, import-by-number, import, sync-states/paged}`.
- **Tek transaction'da açılan tablolar**: `WmsCurrAcc` (Nebim `cdCurrAcc`: müşteri, tedarikçi, mağaza aynı kartta, `CurrAccTypeCode` ile ayrılır; +`WmsCurrAccDesc`, `WmsCurrAccCommunications` e-posta/telefon, `WmsCurrAccPostalAddresses` hash'li teslimat/fatura, `WmsCurrAccDefault`), `WmsItems` (+`WmsItemDescriptions`, `WmsColor`/`WmsColorDesc`, `WmsItemDim1`/`Desc`, `WmsItemVariants`, `WmsItemBarcodes`), `WmsOrders`, `WmsOrderPostalAddresses` (1 teslimat, 2 fatura), `WmsOrderLines` + `WmsOrderLineCurrencies`, `WmsOrderPayments`, `WmsOrderCargos` (IsCurrent), `WmsIntegrationInbox`, eksikse `WmsCountry`/`WmsState`/`WmsCity`/`WmsDistrict`/`WmsTaxOffice` (+Desc) ve `WmsCodeSequences`. Bu servis repository yerine doğrudan `WmsDbContext` kullanır (≈20 tablo, tek transaction, `CreateExecutionStrategy` içinde). Üretilen EF konfigürasyonlarında ilişki (`HasOne`/`HasForeignKey`) tanımı **yoktur**; EF tek `SaveChanges` içinde ana kayıt/alt kayıt INSERT sırasını çözemez. Bu yüzden ana kayıtlar `FlushAsync` ile ayrı turda yazılır (cari → açıklama/iletişim/adres → varsayılan, ürün/renk/beden → açıklama/varyant → barkod, sipariş başlığı → adres/satır/kargo, satır → tutar). Yeni bir FK'lı tablo eklenirse `FlushAsync` noktası da eklenmelidir; transaction bölünmez.
- **Şema kuralları (CreateWmsDatabase.sql)**: (1) Audit kolonları `CreatedUserId` / `LastUpdatedUserId` **NOT NULL**'dur; oturum kullanıcısı yoksa `IWmsSystemUserProvider` sistem kullanıcısını (dbo.Users'taki en eski kayıt) yazar, seed'ler de aynı kullanıcıya yazılır. (2) Ofis ve depo zorunludur (`WmsOrders`, `WmsInvoices`, `WmsClaims`): şirkette aktif ofis/depo yoksa aktarım hata verir, hiçbir satır yazılmaz — kurulumda her şirkete `M` / `1-1-1` (Merkez Ofis / Merkez Depo) açılır. (3) Başka tabloda takip edilen veri ana tabloda tekrar edilmez: sipariş müşterinin adını/e-postasını/telefonunu, satır ürün adını/renk-beden adını/görselini, kargo ham firma adını taşımaz — hepsi kod veya Id ile bağlanır. Görselin tek kaynağı `WmsItemImages`'tır (ürün + renk + beden + parti, `SortOrder` ile çoklu, `IsDefault` kapak; boş boyut "tümü" demektir, en özel eşleşme kazanır — okuma `WmsItemImageLookup`, yazma `WmsItemCatalogWriter.SyncImagesAsync`/`EnsureImageAsync`). Ürün aktarımı sağlayıcının tüm görsellerini yazar (aynı renkteki bedenler aynı listeyi taşıyorsa renk seviyesinde tek kez); sipariş aktarımı satır görselini yalnızca satırı kapsayan görsel yoksa ekler. Kurulu DB için `Migrations/Wms/2026-09-22/AddWmsItemImages.sql` (varyanttaki eski `ImageUrl`'i taşıyıp kolonu kaldırır) → ardından `CreateWmsViews.sql`. (4) Ham JSON veritabanında saklanmaz; yalnızca `PayloadHash` (SHA-256) tutulur, gerekirse sağlayıcıdan tekrar çekilir. (5) Durum ve ödeme belge başlığında metin değildir: `WmsOrders.StatusCode` → `WmsOrderStatus(+Desc)`, `WmsClaims.StatusCode` → `ReturnClaimStatus` (durum adı aynı tabloda; ayrı `Desc` tablosu ve `MatchKeywords` yok), ödemeler `WmsOrderPayments` (yöntem + tutar + döviz). Sağlayıcının ham durumu yalnızca `WmsOrderStatusMappings` / `WmsClaimStatusMappings` tablolarındadır. (6) Vergi dairesi metin değil `TaxOfficeCode`'dur (`WmsTaxOffice(+Desc)`, Nebim `cdTaxOffice`'ten 1033 satır). (7) Sipariş türü ve süreç kodu da kod tablosundan gelir: `WmsOrders.OrderTypeCode` → `WmsOrderType(+Desc)` (Nebim `bsOrderType`: 1 Alınan, 3 Verilen), `WmsOrders.ProcessCode` / `WmsInvoices.ProcessCode` → `WmsProcess(+Desc)` (Nebim `bsProcess`: 17 kod, `TransTypeCode` 1 giriş / 2 çıkış / 3 dahili).
- **Mağaza (Store)**: `dbo.WmsStores` (+`WmsStorePostalAddresses`) — depo tablolarıyla aynı desendedir.
  Mağazanın cari kartı ayrı tablo değildir: `WmsStores (CompanyId, CurrAccTypeCode = 5, CurrAccCode)` →
  `dbo.WmsCurrAcc` FK'sı ile bağlanır, mağaza ünvanı belgelerde tekrar edilmez. Depo ve belgeler mağazaya
  yalnızca `StoreCode` (NULL olabilir) ile bağlanır: `WmsWarehouses`, `WmsOrders`, `WmsInvoices`,
  `WmsInnerHeaders`, `WmsStock`, `WmsShelfStock`, `WmsShelfCounts`, `WmsPickings`. Bu tabloların bir kısmı
  mağaza tablosundan önce oluştuğu için FK'lar şemanın sonundaki ALTER TABLE bloğunda kurulur.
- **Depo kodu**: `1-{WarehouseTypeCode}-{sıra}` (ör. `1-1-1`, `1-1-2`). Kod istekle gelmez; sıra numarası
  `WmsCodeSequences (CompanyId, SequenceCode='Warehouse-{tip}')` satırından kilitlenerek alınır.
  Cari kodu, sipariş numarası ve depo kodu aynı üreteci kullanır: `IWmsCodeSequenceService`.
- **Cari kodu**: `1-{CurrAccTypeCode}-{sıra}` (ör. `1-4-1`, `1-4-2`). Sıra numarası `WmsCodeSequences (CompanyId, SequenceCode='CurrAcc-{tip}')` satırından `UPDLOCK, HOLDLOCK` ile alınır; eşzamanlı aktarımlar aynı kodu üretemez. Sağlayıcının müşteri kimliği koda karışmaz, cari kartta `ExternalCurrAccId`'dedir (eşleştirme sırası: ExternalCurrAccId → e-posta → telefon).
- **Kurallar**: tekillik `(CompanyId, ExtensionCode, SourceOrderKey)` — `WmsOrders.ExtensionCode` sağlayıcı adını metin olarak tutmaz, `dbo.ExtensionDefinitions (Code)`'a FK verir (tanımsız kod aktarımı durdurur); diğer WMS tabloları (cari, iade, gelen kutusu, eşleme tabloları) aynı kodu henüz `SourceProvider` alanında tutar — Trendyol/Boyner/Beymen'de paket/gönderi id'si, diğerlerinde sipariş id'si; aynı ham JSON (`PayloadHash`) ikinci kez işlenmez; `SourceLastModifiedDate` eskiyse güncelleme atlanır. WMS `OrderNumber` = `1-{ProcessCode}-{sıra}` (ör. `1-RSD-1`); sıra cari kodundaki gibi `WmsCodeSequences (SequenceCode='Order-{ProcessCode}')` üzerinden kilitlenerek alınır ve yalnızca sipariş ilk kez açılırken üretilir. Süreç ve tür `WmsOrderSync:DefaultProcessCode` (varsayılan `RSD`) ve `DefaultOrderTypeCode` (varsayılan 1) ayarlarından gelir; kod `WmsProcess`/`WmsOrderType`'ta yoksa aktarım durur. Barkod `WmsItemBarcodes`'ta varsa katalog kaydı esastır; yoksa stok/model kodundan ürün, renk/beden adından kod (`LACIVERT`, `38`) üretilir. Durum/ödeme/kargo çevirileri `WmsOrderStatusMappings`, `WmsPaymentMethodMappings`, `WmsDeliveryCompanyMappings` tablolarından okunur; eşleşmeyenler uyarı olarak döner, kod tarafında sabit yoktur. Ülke/il/ilçe/vergi dairesi `WmsCountry`/`WmsCityDesc`/`WmsDistrictDesc`/`WmsTaxOfficeDesc` ile eşlenir; eşleşmeyen ülke, il ve vergi dairesi `EnsureCodeTablesAsync` içinde aktarımın transaction'ında açılır (`TR.SANLIU`, `VD.KADIKOY` gibi addan üretilen deterministik kod; kısaltma çakışırsa sıra numarası eklenir). **İlçe açılmaz**: müşteri ilçe alanına "Ev", "Ofis" ya da açık adres yazabiliyor; tanınmayan ilçe uyarı olarak günlüğe yazılır, adres ilçe kodsuz kalır ve ilçe adı adres satırının sonuna eklenir (`AddressLineWithDistrict`). "Afyonkarahisar" kod tablosundaki "Afyon" iline bağlanır. Yeni il bir `WmsState`'e bağlanmak zorunda olduğundan sağlayıcı bölge göndermezse ilin adıyla il grubu da açılır; ülke kodu gelmezse `WmsOrderSync:DefaultCountryCode` kullanılır. Açılan kayıtlar uyarı olarak döner. Kargo ücreti `KARGO` hizmet ürünüyle (ItemTypeCode 4) ayrı satırdır. `PickedQuantity`/`ReturnedQuantity` ve sağlayıcıdan gelmeyen mevcut satırlar korunur.
- **Senkron**: kaldığı yer `WmsSyncStates (CompanyExtensionId, EntityType=1)`; pencere = `LastSyncedDate − OverlapMinutes` → şimdi (ilk çalışmada `InitialLookbackDays`), sağlayıcı sınırına göre parçalanır (Trendyol/Boyner 14 gün, Hepsiburada 24 saat). Sağlayıcı sorgusu patlarsa pencere ilerlemez; tek siparişin hatası diğerlerini durdurmaz (inbox'ta Error). Config `appsettings.json → WmsOrderSync` (`Enabled` varsayılan false, `IntervalMinutes`, `InitialLookbackDays`, `OverlapMinutes`, `MaxOrdersPerRun`, `DefaultVatRate`, `ShippingFeeVatRate`, `DefaultCountryCode`, `DefaultProcessCode`, `DefaultOrderTypeCode`). Arka plan taraması yalnız şirketin açtığı mağazalara bakar (bkz. 5.8, RAFTAKİP → Ayarlar); elle çekim (`order-import/sync`) mağazayı açmaz.
- **Aktarım ayarları (şirket + extension)**: `dbo.WmsOrderImportSettings` — belge kodları ve cari kuralları
  tablodan çözülür. Çözümleme sırası: `(CompanyId, ExtensionCode)` satırı → `(CompanyId, NULL)` şirket geneli satırı →
  `appsettings → WmsOrderSync`. Alanlar: `ProcessCode`, `OrderTypeCode`, `OfficeCode`, `WarehouseCode`,
  `CurrAccTypeCode`, `DefaultCurrencyCode` (hepsi ilgili kod tablosuna FK),
  `IsNewCurrAccPerOrder` (her siparişte yeni cari kart), `IsMatchCurrAccBy{ExternalId,Email}`.
  Sevkiyat yöntemi, KDV oranları, kargo satırı, kod tablosu otomatik açma, aktarım filtreleri ve
  senkron penceresi **tabloda tutulmaz**; değerleri `WmsOrderSyncOptions` ve sabit varsayılanlardan gelir
  (`WmsOrderImportSettingService.ResolveAsync`). Sözleşme `Wms.Application/Services/IWmsOrderImportSettingService`,
  implementasyon `Wms.Persistance/.../OrderImport/WmsOrderImportSettingService`, HTTP `api/wms/order-import-settings`
  (`POST paged`, `resolved/{companyId}?extensionCode=`). Ayar servis scope'u boyunca şirket + sağlayıcı
  başına bir kez okunur; admin panelindeki değişiklik sonraki taramada yansır. Kurulumda her şirkete bir şirket geneli
  satır (`ExtensionCode = NULL`) seed edilir: `RSD` / tür 1 / şirketin varsayılan ofis-deposu / cari tipi 4 (perakende müşteri) / `TRY`.
- **Eksik eşleme otomatik açılır**: durum, ödeme yöntemi ve kargo firması eşlemesi bulunamazsa
  (`IsCreateMissingMapping = 1`) satır aktarım sırasında açılır ve `IsAutoCreated = 1` ile işaretlenir.
  Hedef, kod tablosundaki `MatchKeywords` (virgüllü anahtar kelimeler; `WmsOrderStatus`, `WmsPaymentMethod`)
  ile bulunur — en uzun eşleşen kelime kazanır; hiçbiri tutmazsa durum `DefaultOrderStatusCode`'a düşer, ödeme yöntemi ve
  kargo firması ham addan yeni kod tablosu satırı olarak açılır. Yeni sağlayıcı için kod değişmez, anahtar kelime eklenir.
- **İşlem günlüğü (tüm modüller)**: `dbo.WmsOperationLogs` — sipariş aktarımı, fatura, stok, iade aynı tabloya yazar.
  Modül `ModuleCode` (`dbo.WmsOperationModule`: ORDERIMPORT, ORDERSYNC, ORDER, INVOICE, STOCK, CLAIM, PRODUCT, CUSTOMER,
  PICKING, INNER), seviye `SeverityCode` (`dbo.WmsLogSeverity`: 1 Bilgi, 2 Uyarı, 3 Hata), kaydı doğuran belge Nebim
  desenindeki `ApplicationCode` + `ApplicationId` ile bağlanır. Yazma `IWmsOperationLogService` üzerinden **ayrı scope'ta**
  yapılır: aktarım transaction'ı geri alınsa bile hata izi kalır, günlük yazılamazsa iş akışı durmaz. HTTP: `api/wms/operation-logs/paged`.
- **WMS ayarları (serbest anahtar/değer)**: `dbo.WmsSettingCategories(+Desc)` → `dbo.WmsSettingDefinitions`
  (+`WmsSettingDefinitionOptions`) → `dbo.WmsCompanySettings`. Ayarın varlığı, tipi (`DataType`), giriş biçimi, varsayılanı,
  min/max ve regex doğrulaması veritabanındadır; yeni ayar eklemek satır eklemektir. Okuma sırası: şirket değeri → tanımdaki
  `DefaultValue`. Sözleşme `IWmsSettingService` (`GetPagedAsync`, `GetValueAsync`, `GetValuesAsync`, `UpsertAsync`),
  HTTP `api/wms/settings` (listeleme `POST paged`, kategori bazında sayfalanır). Sipariş aktarımının tipli ve FK'lı ayarları burada değil `WmsOrderImportSettings`'tedir.
- **Kurulum sırası** (eski: 2026-12-18'den beri BgzHub'a basılmaz, firma veritabanı şablondan açılır, bkz. 5.8; sıra LocalDB doğrulamasında ve şemanın kaynağı olarak geçerlidir; önkoşul: dbo.Users, dbo.Companies ve dbo.ExtensionDefinitions dolu olmalı): `ResetWmsDatabase.sql` → `CreateWmsDatabase.sql` → `SeedWmsGeography.sql` → `SeedWmsQuarters.sql` → `SeedWmsTaxOffices.sql` (`sqlcmd -f 65001`). Seed'ler dbo.Users boşsa durur. `validate-schema.sh` scripti şemayı LocalDB'de iki kez kurarak doğrular (idempotency + FK). Raporlama görünümleri ayrıca kurulur: `CreateWmsViews.sql` (`WmsAllOrders` satır bazlı — Nebim `AllOrders` karşılığı, `WmsAllOrderHeaders` sipariş başına tek satır, `WmsAllCurrAcc`; açıklamalar `TR` dilinden okunur). Kurulu veritabanını güncellemek için `Migrations/Wms/AddWmsSettingsAndOperationLogs.sql` (aktarım ayarları + eşleme otomatik açma kolonları + işlem günlüğü + WMS ayar tabloları) çalıştırılır. Mahalle / köy listesi WMS'te `Quarter`'dadır (firma veritabanında; `DistrictCode`, posta kodu, mahalle / köy ayrımı; 32.279 mahalle + 18.183 köy, kaynak github.com/ubeydeozdmr/turkiye-api, MIT). **WMS dışındaki adres formlarının listesi ana veritabanında `dbo.AddressDistricts` + `dbo.AddressQuarters`'tadır** (aynı kodlar, ilçe adı Türkçe; `Migrations/Storefront/2026-12-18/AddAddressGeography.sql`, `StorefrontDbContext` salt okunur). Başka ekranda il → ilçe → mahalle gerekirse yeni liste aranmaz, bu tablolar kullanılır.
- **Üreteç**: Şema değişince `generate-entities.py` → `generate-api.py` sırasıyla çalıştırılır (entity + EF konfigürasyonu, DTO + repository/servis/controller). `export-nebim-taxoffices.py` Nebim `cdTaxOffice`/`cdTaxOfficeDesc`'ten `SeedWmsTaxOffices.sql` üretir. Üretilen CRUD servislerinde kullanıcı zorunludur (`CreateAsync/UpdateAsync(..., Guid userId)`), controller'lar `WmsControllerBase.RequiredUserId` kullanır.
- **Tanım adları `Desc` tablosundadır, dili `LangCode`'dur (kullanıcı kararı, 2026-12-21; Nebim `cdXxxDesc` + `cdDataLanguage`):** her tanımın adı `WmsXxxDesc`'te tutulur (kod + `LangCode` + `XxxDescription`; `LangCode` → `WmsDataLanguage` FK, ana kayda `ON DELETE CASCADE`); ana tabloya ad kolonu açılmaz. Ekranda gösterilen ad TR'dir (`WmsDefaults.LangCode`, okuma `WmsDescriptionLookups`). Yazma `IWmsDescriptionService` ile: istekte `Descriptions` (`WmsDescriptionItem`; null = adlar değişmez, liste = o tanımın bütün adları, listede olmayan dil silinir, zorunlu dil TR), yeni kayıt tek transaction'dadır (`InTransactionAsync`: ana kayıt → `SaveChanges` → `StageAsync`). Adı olan tanımın kodu değiştirilemez (`WMS_DESC_005`; FK `ON UPDATE NO ACTION`). Diller `GET api/wms/descriptions/languages`. Üretilen CRUD'da tek kodlu `Desc` tablosu `generate-api.py` → `DESCRIBED`'a yazılır; iki kodlu (`CurrAccDesc`, `ItemAttributeDesc`) ve öteki `Desc`'li üretilmiş tanımlar (durum, süreç, sipariş tipi…) henüz orada değildir. 2026-12-21'de adı ana tabloda duran 10 tanım (depo, ofis, barkod tipi, iletişim tipi, ürün tipi, ödeme / kredi kartı ödeme / kasa / banka / borç hareket tipi) `Desc`'e taşındı: `Migrations/Wms/2026-12-21/6_MoveNamesToDescTables.sql` çalıştı; `7_DropInlineNameColumns.sql` (eski kolonları siler, ofis / depo adını okuyan görünümleri yeniden kurar) API 1.0.0.212 canlıya alındıktan sonra çalıştı.
- **Ekran (liste + detay) uçları**: sipariş, cari hesap ve ürün ekranları üretilmiş CRUD'dan ayrı, salt okunur
  sorgu servislerinden beslenir: `IWmsOrderService`, `IWmsCurrAccService`, `IWmsItemService`
  (sözleşme `Wms.Application/Services/`, DTO `Wms.Application/DTOs/{Order,CurrAcc,Item}/`, implementasyon
  `Wms.Persistance/Concretes/Services/Queries/`). HTTP: `POST api/wms/{orders|curr-acc|items}/list` (filtreli sayfalama)
  ve `GET api/wms/{orders|curr-acc|items}/{id}/details` (tek istekte tüm bölümler); controller'lar `Controllers/Wms/Views/Wms{Order,CurrAcc,Item}ViewsController`,
  aynı rota ön ekindeki üretilmiş CRUD uçlarıyla (`paged`, `{id}`, `update`, `delete`) çakışmaz. Bir kayıt ≈15 tabloya
  yayıldığı için bu servisler de `WmsDbContext`'i doğrudan (AsNoTracking) kullanır. Önce sayfa kesilir, özet alanlar
  (tutar, kargo, ödeme, stok) SQL alt sorgusuyla yalnızca sayfadaki kayıtlar için hesaplanır; kod açıklamaları (TR)
  `WmsDescriptionLookups` ile geçen kodlar için toplu okunur. Cari/ürün detayındaki son siparişler sipariş listesiyle
  aynı şekli taşır (`IWmsOrderService.GetListAsync`, cari / `ItemCode` filtresi).
- **Listeleme = sayfalama (WMS'te istisnasız)**: `Presentation/Api/Controllers/Wms/` altındaki hiçbir uç liste tamamını
  dönmez. Tüm listelemeler `POST api/wms/{rota}/paged` + gövdede `PaginationRequest` (şirketsiz kod tablolarında
  `AdminPaginationRequest`) alır ve `PagedResult<T>` döner; `GET by-company/{companyId}` ve filtresiz `GET` uçları yoktur.
  Sayfa numarası/boyutu `Wms.Application/DTOs/Common/WmsPagination` ile kıstırılır (varsayılan 20, en fazla 200).
  `SearchTerm` tablonun metin kolonlarında, `SortBy`/`SortDescending` tüm kolonlarında çalışır; sıralama verilmezse
  en yeni kayıt başa gelir. Üretilen kodda bu davranış `generate-api.py` şablonundadır — yeni kolon eklendiğinde
  arama/sıralama kendiliğinden kapsar, elle uç yazılmaz.

### AI Chat Yük Mimarisi (10.000 eşzamanlı istek hedefi)
- **Config**: `appsettings.json` → `AiChatProcessing` (`MaxConcurrentChats`, `MaxConcurrentLlmCalls`, `LlmTimeoutSeconds`, `LlmMaxRetries`, `MaxTokensPerQuestion`, `ConfigCacheSeconds`, `NebimConnectionCacheSeconds`).
- **Giriş yolu**: `POST /api/conversations/{id}/reply` senkron (yanıtı bekler); soruyu `AiChatService` kaydeder. Kuyruklu `reply-async` ucu ve arkasındaki kuyruk (`AiChatBackgroundService`, mesaj birleştirme) hiç kullanılmadığı için 2026-12-18'de kaldırıldı; yeniden yazılmaz. Soruya dosya yalnız `AttachmentIds` ile eklenir (eski adresli `File` / `FileType` alanı da aynı gün kalktı).
- **Eşzamanlılık**: `IAiChatConcurrencyLimiter` (singleton) → global sohbet slotu + global LLM slotu + konuşma bazlı kilit.
- **Görülmeyen cevabın telefon bildirimi** (`AC_ANSWER_READY`, `AiChatServices/Push/`): cevap kaydedilince `IAiChatAnswerPushQueue`'ya girer, 10 sn sonra mesaj hâlâ okunmadıysa (`Messages.IsRead`) yalnız soruyu sorana (`PushNotificationMessage.RecipientUserIds`) bildirim gider. Cevabı ekranda gösteren istemci `POST /api/conversations/{id}/messages/{messageId}/seen` çağırır; çağırmayan istemcide her cevap bildirim üretir. `reply` isteğin iptal token'ını kullanmaz: uygulama kapansa da cevap üretilir. Bildirimde cevap değil soru yazar (kilit ekranı).
- **Önbellek**: `IAiChatContextService` sağlayıcı/model/bilgi bankası/extension/Nebim erişimini, `OpenAiClientService` sağlayıcı ayarlarını `IMemoryCache` ile `ConfigCacheSeconds` süresince tutar. Admin panelinden yapılan değişiklikler bu süre içinde yansır. Bilgi bankası anahtarı `IKnowledgeBaseCacheSignal.Version`'ı taşır: `KnowledgeBaseService` kayıt değiştirince sürüm artar, bu sunucuda değişiklik bir sonraki soruda geçerli olur.
- **AiChatService parçaları** (`Ai.Persistance/Concretes/Services/AiChatServices/`): `AiChatExtensionResolver` (/reply & @mention), `AiChatInstructionBuilder` (prompt; talimat ve bilgiler Bilgi Bankası'ndan, kodda sabit yönerge yazılmaz; talimata koşul eklenmez, yalnız bir eklentiye ait olan talimat eklentiye bağlanır), `AiToolArgumentResolver` (CALLBACK_PARAM_), `AiToolResultPreviewBuilder` (modele giden özet), `AiChatRenderPayloadBuilder` (frontend blokları), `AiToolGapDetector` (tool yetersizliği tespiti). Bunlar saf fonksiyondur; veri erişimi yalnızca `AiChatService` ve `AiChatContextService`'te olur.
- **Tool yetersizliği** (`AiToolGaps` + `AiToolGapReasons`, tüm extension'lar): `AiToolGapDetector` tool seçiminden sonra (Nebim kataloğunda aktif tool yok, extension'ın tool'u yok; Nebim'de mesaja göre ön eleme yapılmaz, tüm aktif tool'lar modele sunulur), her tool çağrısından sonra (hata, boş sonuç) ve tur limitinde tür üretir; `AiChatService` → `IAiToolGapService.RecordAsync` yazar. Türler `Domain.Enums.AiToolGapReasonCode` ↔ `AiToolGapReasons.Code`; `IsActive=0` olan tür kaydedilmez (ToolReturnedNoData varsayılan kapalı). Kayıt hatası sohbeti bozmaz (loglanır), aynı mesaj + tür + tool ikinci kez yazılmaz. Model yalnızca o turda kendisine sunulan tool'ları çalıştırabilir; sunulmayan (eski prompt'tan kalma/uydurulmuş) bir tool çağrısı çalıştırılmaz, modele hata olarak döner ve ToolExecutionFailed olarak kaydedilir.
- **Nebim bağlantısı** (`Erp/Nebim/Connection/`): yol şirketin eklenti ayarından seçilir. `use_sql_connection` ("SQL bağlantısını
  kullan") kapalıysa ya da kaydı yoksa Nebim Integrator, açıksa Nebim veritabanına doğrudan SQL Server bağlantısı kullanılır.
  Yol kendiliğinden değişmez: Integrator cevap vermeyince SQL denenmez.
  - Nebim'e giden kod `INebimClient` (kurucu için `INebimProcedureInstallerClient`) kullanır; `NebimClient` ayarı okuyup çağrıyı
    `INebimConnectionChannel`'a devreder. Çağıran yolu bilmez, yola göre `if` yazılmaz. İki yolun JSON biçimi aynıdır
    (`NebimSqlRowReader`).
  - **SQL yolunda yalnız dbo'daki `ai_` prosedürleri çalışır**, serbest SQL gönderilmez. Nebim'e yazılamaz (`post`, NEBIM_007):
    yazma yalnız Integrator'dadır.
  - Müşterinin SQL kullanıcısı `nebim-sql/kurucu/sql_kullanicisi.sql` ile açılır (okuma + prosedür kurma, tabloya yazma yok).
  - Integrator'ın HTTP hata gövdesinden yalnız `ExceptionMessage` alınır; gövdedeki base64 yığın dökümü (`StackTrace`) hata
    metnine yazılmaz, çünkü hata araç sonucu olarak modele gider.
- **Nebim hazırlığı** (`Erp/Nebim/Setup/`, `NebimProcedureSetupController`): sohbetin okuma prosedürleri `nebim-sql/procedures`'tadır,
  API'ye gömülür ve müşterinin Nebim'ine API tarafından kurulur. Yeni prosedür için dosya klasöre konur; müşteride elle SP basılmaz.
  Dosya kuralları (`--#requires`, `--#if`) ve akış: `nebim-sql/README.md`.
  - **Yol:** kuyruk (`NebimProcedureSetupQueue`) → `NebimProcedureSetupWorker` → `NebimProcedureInstaller` → Nebim'deki kurucu
    `ai_install_object`. Integrator yolunda kurucuyu Nebim sorumlusu bir kez çalıştırır (Nebim, `RunProc` ile `sp_executesql`'i
    reddeder; etrafından dolaşılmaz). SQL yolunda kurucuyu API kendisi oluşturur, yetkisi yoksa durum `permission_denied` olur. Sonuç `dbo.NebimProcedureSetups` (`Migrations/Extension/2026-12-13/AddNebimProcedureSetups.sql`, API'den önce).
  - **`ai_install_object` nesne oluşturabilir:** genel `RunProcAsync` onu reddeder (`NebimReservedProcedures`), yalnız
    `INebimProcedureInstallerClient` çağırır. AI aracı ya da genel uç yapılmaz.
  - Kendiliğinden kurulum geliştirme ortamında kapalıdır (`NebimProcedureSetupQueue.IsAutomatic`): yerel API canlı müşterilere bağlıdır.
  - Kurulamadığı bilinen prosedürün aracı modele sunulmaz (`NebimProcedureSetupReader.GetUnavailableNamesAsync`).
  - **Nebim aracının tanımı prosedür dosyasının başlığındadır** (`--#tool`, `--#description`, `--#param`, `--#returns`; biçim
    `nebim-sql/README.md`); veritabanında tanım tablosu ve yönetim ekranı yoktur (`NebimQueries` 2026-12-20'de kalktı:
    `Migrations/Extension/2026-12-20/RemoveNebimQueries_ApiSonrasi.sql`). `NebimToolHeader` okur, `NebimToolCatalog` sunar.
    Parametrelerin adı ve zorunluluğu prosedürün imzasından gelir; başlık imzayla tutmazsa API açılışta hata verir. Başlık kurulum
    metnine girmez: yalnız açıklaması değişen prosedür müşteride yeniden kurulmaz.
  - **Nebim aracı öteki eklentiler gibi Araç İzinleri'nden kapatılır** (bkz. "Araç izinleri"); yeni aracın `DisplayName`'i
    scriptle yazılır.
  - **Nebim Bilgi Bankası kayıtları bütün firmalar için ortaktır** (`CompanyId` boş): yeni müşteriye kopyalanmaz. Firmaya özel
    kayıt yalnız o firmada farklı olan bilgi içindir, ortak kaydın yanında verilir. Firmanın kendi tanımladığı kodlar (ürün özelliği
    türleri, kargo ücreti ürünü) ortak kayda yazılmaz.
  - **Tablo ve kolon bilgisi yalnız `ai_describe_tables`'tadır;** Bilgi Bankası'na tablo listesi yazılmaz (ikisi ayrışıyordu).
  - **Aracın tek adı `ToolName`'dir; kategori, `QueryKey` ve örnek soru yoktur** (2026-12-18 kaldırıldı:
    `Migrations/Extension/2026-12-18/RemoveNebimQueryCategories_*.sql`). Model aracı açıklamasından seçer; araç seçimi bulunamazsa
    boşluk kaydı her zaman `NoMatchingCategory`'dir (değer veritabanında durduğu için adı değişmedi).
  - **AI'ın yazdığı sorgu (`ai_run_query`) 60 saniyede kesilir** (`NebimQueryRunner.QueryTimeout`; hazır araçlarda sınır 5
    dakikadır); model kullanıcıya daraltmasını söyler. Integrator yolunda yalnız beklemekten vazgeçilir, sorgu ERP'de sürebilir. Nebim'e
    ulaşılamayan istekte hata ayrıntısı yerine kısa mesaj gider, uzun hata 600 karakterde kesilir (`NebimProcedureRunner.DescribeError`).
- **Nebim özel sorguları** (`NebimCustomQueryTools`): hazır aracı olmayan soruda model SELECT'i kendisi yazar, `describe_tables` ile
  kolonları doğrular ve `run_query` ile çalıştırır; onay istenmez, yalnız okuyan sorgu kabul edilir. **Sorgu kaydedilmez ve
  müşterinin Nebim veritabanında nesne bırakmaz:** metin, tek sabit prosedüre (`ai_run_query`,
  `nebim-sql/procedures/ozel-sorgu`) parametre olarak gider; denetim, geçici nesneyi oluşturma ve silme oradadır. Prosedür
  basılmamış müşteride özel sorgu çalışmaz.
  - **Yol:** `INebimToolRouter` → `NebimCustomQueryToolRouter` (iki çalıştırma aracı; diğerlerini `NebimToolRouter`'a geçirir) →
    `NebimQueryRunner` → `NebimProcedureRunner`. Sohbet, Excel ve özel raporlar aynı yolu kullanır.
  - **Bu araçların tanımı koddadır** (`NebimCustomQueryToolDefinitions`, `NebimCustomQueryChatTool`): `run_query` / `run_custom_query` müşterinin Nebim'inde `ai_run_query` kurulabildiyse sunulur
    (`NebimProcedureSetupReader`).
  - Adımlar ve sipariş / satış tanımları koda değil Bilgi Bankası'na yazılır (ilk kayıtları `nebim-sql/kayit`).
    Hazırlık araçlarının sonucu ekrana çizilmez ve Excel'e aktarılmaz; bu araçlarda model 100 satır görür (diğerlerinde 10).
    Özel sorgunun sonucunu da model 100 satıra kadar görür (24 saat, 31 gün eksiksiz); **tek sayfaya sığmayan listede** (toplam >
    sayfadaki satır) yalnız ilk 30 satır ve `previewNote` gider: liste ekranda ve Excel'dedir; model istenmeden ek sorgu
    yazmaz, özeti devam sorusu olarak önerir ("gerekiyorsa ayrı sorgu yaz" denince istenmeyen özet sorgusu yazıyordu).
  - **Sıralama birden çok kolonla yapılır** (`OrderBy`: `IptalTarihi DESC, SiparisNo`); kolonlar `ai_run_query`'de denetlenir,
    yanlış ad sorgunun kolonlarıyla birlikte hata olarak döner. Kayıtlı sorgunun `OrderBy`'ı da aynı biçimdedir.
  - **Kayıt yalnız kullanıcı "bunu kaydet" deyince yapılır** (`save_custom_query`, `INebimCustomQueryService.SaveAsync`,
    `dbo.NebimCustomQueries`). `SqlText` boşsa sohbette en son sonuç getiren sorgu olduğu gibi kaydedilir (`NebimLastQueryReader`).
    Kolonları yarıdan çok örtüşen açık kayıt varsa (`NebimCustomQuerySimilarity`) kaydedilmez, model kullanıcıya "Benzeri var, onu
    mu güncelleyeyim, yeni mi kaydedeyim?" diye sorar (`Replace` / `SaveAsNew`). Var olan ad `Replace` olmadan ezilmez.
  - **Kayıtlı sorgu BgzHub'daki metniyle çalışır** (`run_custom_query`); sıralama `OrderBy` kolonundadır
    (`Migrations/Extension/2026-12-13/AddNebimCustomQueryOrderBy.sql`, gömülü; `AiCostSchemaInstaller` kurar). Açık (`IsActive`) ve
    `LastRunDate`'i dolu kayıtların en son kullanılan 30'u (`NebimCustomQueryService.MaxCatalogQueries`) her mesajda sistem
    talimatına "KAYITLI SORGULAR" olarak eklenir (`AiChatInstructionBuilder.BuildSavedQueriesInstruction`; açıklama 160 karakterde
    kesilir, tamamı `get_custom_query` ile okunur); model arama, tablo inceleme ve yazma adımlarını atlar.
  - **Kapatılan sorgu yalnız sohbette kullanılmaz** (denetim `AiChatService`'te); kayıtlı özel raporlar okumaya devam eder.
    **Silinen kayıt** (`POST {id}/delete`) geri gelmez; kayıtlı bir özel raporun kullandığı sorgu silinmez (`NEBIM_004`). Sorgunun
    adı ekrandan değiştirilmez: özel raporlar sorguyu adıyla bulur.
  - 1.0.0.35 ve öncesi her sorguyu Nebim'e `ai_custom_…` nesnesi olarak basıyordu; yeni kod bu nesneleri okumaz.
- **AI hafızası** (`save_memory` / `forget_memory`, `AiMemoryChatTool`; servis `IAiMemoryService`, ekran AI Sohbet Ayarlar →
  Hafıza, `AiMemoryController`): AI, sonraki sohbetlerde işe yarayacak bilgiyi "hatırla" denmesini beklemeden kendisi yazar
  (eski `remember_rule` kalktı). **Ne yazılacağı Claude Code'un hafızasındaki dört türe göredir (kullanıcı isteği,
  2026-12-18):** kullanıcı (rolü, sık baktığı), geri bildirim (düzeltme ve onaylanan yaklaşım, tekrar istenen biçim), firma
  (verisi, kuralları, süren işi; göreli tarih tarihe çevrilir), kaynak (bilginin nerede bulunduğu). Tek seferlik istek, Bilgi
  Bankası'nda zaten yazan bilgi ve kişisel veri yazılmaz. Daraltılacaksa yalnız "kalıcı karar / düzeltme / tercih"e geri
  dönülmez: o hâliyle 62 soruluk kullanımda hiç kayıt çıkmadı. Ayrı tablo yoktur: kayıt ortak Bilgi Bankası tablosunda `MemoryScope` dolu satırdır
  (`company` / `personal`, `OwnerUserId`, `CreatedByUserId`, `Reason`, `ConversationId`; `Migrations/Ai/2026-12-16/AddAiMemory.sql`,
  elle, API'den önce). Bilgi Bankası ekranı ve talimatı bu satırları okumaz (`MemoryScope == null` süzgeci); yeni Bilgi Bankası
  sorgusu da süzgeci alır.
  - **Kişisel kayıt sormadan, firma kaydı onaydan sonra yazılır** (aracın açıklamasında; eski "bunu hatırla" gibi sunucu
    denetlemez). Aynı kapsamda aynı başlık güncellenir. Sınırlar `AiMemoryService`'tedir: firma 100, kişi 50 kayıt; başlık 200,
    metin / neden 1000 karakter. Firma kaydını şirketteki herkes, kişisel kaydı yalnız sahibi görür ve değiştirir.
  - Kayıtlar soru başında bir kez okunup sistem talimatına "HAFIZA" bölümü olarak eklenir (`AiChatMemoryPrompt`, kapsam başına
    uzunluk sınırı, son güncellenen önce); politika ve Bilgi Bankası talimatı hafızadan, firma kaydı kişisel kayıttan önce gelir.
  - Turda yazılan / silinen kayıt cevabın `RenderPayloadJson`'ına `Memories` olarak girer; client cevabın altında "Hafızaya
    eklendi · Geri al" gösterir. Sohbeti başkası açarsa soranın kişisel kayıtları yanıttan çıkar (`ConversationService.VisibleMemories`).
  - Yalnız AI Sohbet'tedir (`AiMemoryApps`); başka uygulamaya açmak için listeye eklenir, uygulamanın sohbet akışında kayıtlar
    okunup araçlar sunulur. `create_report` gibi eklentinin değil sohbetin aracıdır, Araç İzinleri'nde yer almaz.
- **"Raporu güncelle" aracı** (`get_custom_query`, `NebimCustomQueryChatTool`): sorgunun metnini modele verir; ad boşsa sohbette en son
  sonuç getiren sorgudur. Kayıtlı sorguda model değişikliği `save_custom_query` ile aynı ada (`Replace`) kaydedip çalıştırır,
  kaydedilmemişte yalnız `run_query` ile yeniden çalıştırır. Yalnız `run_query` sunulan turda verilir. Güncelleme adımları aracın
  sonucundadır. Tablo sorgunun ham sonucudur; Bilgi Bankası'na ya da hafızaya sonradan yazılan kural eski sorgunun tablosuna ancak
  sorgu güncellenince yansır.
- **Müşteri kaydına bağlı sohbet** (`Conversations.SourceAppCode` / `SourceRecordId`;
  `Migrations/Ai/2026-12-14/AddConversationSource.sql`, gömülü, `AiCostSchemaInstaller` kurar): Sohbetler ekranındaki AI paneli
  ayrı kayıt tutmaz, AI Sohbet'te bir sohbet açar. Kayıt başına tek sohbet vardır; AI Sohbet'in listesinde müşterinin adıyla
  (`Source`) görünür, soru bilinen `reply` ucuyla sorulur. Yeni bağlı sohbet açılmaz: Sohbetler'deki AI paneli kaldırıldı,
  `source/find` / `source/open` uçları 2026-12-18'de silindi; var olan bağlı sohbetler AI Sohbet'te kalır.
  - **Bağlı sohbet yalnız okur, AI Sohbet'te açılsa da.** Müşterinin mesajı soruya aktarılabildiği için içindeki bir talimat
    kayıt değiştirememelidir: yazan eklenti araçları (`AiChatReadOnlyTools`), mail, hafıza ve sorgu kaydetme araçları
    modele sunulmaz. Yazan yeni bir sohbet aracı `AiChatToolsetBuilder`'da aynı koşula (`!setup.IsReadOnly`) alınır.
  - **Yeni ekran = `IAiChatSourceProvider`** (uygulama kodu, menü adresi, müşterinin adı / telefonu / e-postası / siparişleri)
    + DI kaydı; AI Sohbet'te uygulamaya özel kod yazılmaz (ilk örnek `StorefrontAiChatSourceProvider`). Kaydın kendi menüsünü
    göremeyen ya da uygulamaya lisansı olmayan kullanıcı sohbeti panelden açamaz. Inbox'ta konuşmanın kimliği kaynak
    kaydınkiyle aynıdır.
  - Müşterinin bilgisi sistem talimatına her soruda güncel eklenir (`AiChatInstructionBuilder.BuildSourceInstruction`); telefon
    SMS ile doğrulanmadıysa model bunu bilir ve kişisel bilgiyi cevaba koymadan önce kullanıcıyı uyarır.
- **`GET conversations/{id}/messages` yalnız kullanıcının kendi şirketinin sohbetini döner** (Sistem Yöneticisi hepsini); sohbet
  yoksa 404, başka şirketinse 403.
- **Sohbet arşivi** (`Conversations.IsArchived`; `POST conversations/{id}/archive` / `unarchive`, yalnız kendi şirketinin sohbeti,
  değilse 404): firmanın sohbetleri ortak olduğu için arşiv de ortaktır. Arşivdeki sohbet `list`'te yalnız
  `Type=ArchivedMessages` ile gelir (adreste enum adı yazılır; `archived-messages` JSON adıdır, sorgu parametresinde 400 döner).
  Yeni soru kaydedilince arşivden çıkar (`AiChatService.CreateUserMessageAsync`). Cevap kaydedilirken konuşmanın yalnız son
  mesaj alanları yazılır; bütün kayıt yazılırsa cevap sürerken yapılan arşivleme geri alınır.
- **Sohbetin adı, sabitleme ve bölümler** (`ConversationOrganizerService`): ad (`Conversations.Title`, `{id}/rename` `{title}`,
  boşsa ilk soruya döner) firmada ortaktır; sabitleme (`{id}/pin` / `unpin`) ve bölüm (`{id}/section` `{sectionId}`, boşsa
  bölümden çıkar) **kişiye özeldir** (`dbo.ConversationUserStates`, `dbo.ConversationSections`). Bölümler
  `api/ConversationSections` (`list`, `create`, `update/{id}`, `delete/{id}`): yalnız oturumdaki kullanıcınınkiler, adı
  kullanıcıda tekil, en fazla 30; silinince içindeki sohbetler bölümsüz kalır. `Conversations/list` `Group=Pinned|Ungrouped` ve
  `SectionId` ile gruplara ayrılır; sabitlenen sohbet bölümünde ayrıca listelenmez. Tablolar:
  `Migrations/Ai/2026-12-15/AddConversationSections.sql` (gömülü, `AiCostSchemaInstaller` kurar). Eski `ConversationLists` bunun
  için kullanılmaz.
- **Soruyu kimin sorduğu** (`Messages.CreatedUserId`): soru da cevap da soran kullanıcının kimliğiyle kaydedilir; mesajın
  kimden geldiğini `Source` söyler, dolu `CreatedUserId` "AI / temsilci yazdı" demek değildir (`ChatHistoryService`). Eski
  sorularda alan boştur: soran, gelen cevabın kullanıcısından bulunur (`ConversationService.ResolveAskers`), cevapsız kalanda
  bilinmez. Firmanın sohbetleri ortak listelendiği için liste başlatanı (`StartedBy`), mesaj soranı (`SenderName` / `IsMine`)
  döner.
- **Sohbet geçmişi ve token sınırları**: geçmiş kayıt adediyle değil soruyla sayılır (`ChatHistoryService` + `ChatHistoryComposer`): son 10 sorunun soru ve cevapları gider; araç çağrıları ve sonuçları yalnız son sorudan (en fazla 60.000 karakter, eskisi önce düşer) ve cevaptan önce sıralanır (`AiMessages`'a cevaptan sonra yazılırlar). Önceki soruların araçları sonucuyla değil tek satırlık özetle gider (`ChatHistoryToolSummary`: araç, argümanlar, kaç kayıt / toplam / devamı var mı ya da hata); özet o sorunun cevabının sonuna eklenir, model önceki cevaptaki sayının neye dayandığını görür ve sonraki soruda geri almaz. Sayı taşımayan araç (`load_tools` vb.) yazılmaz. Sohbet özetlenmez (compacting yok): geçmiş zaten sınırlıdır, özet önbelleği bozar. Tek araç sonucu modele en fazla 40.000 karakter gider (`AiToolResultPreviewBuilder`; sığmayan satırlar atılır, `omittedRowCount` dolar). Kayıt listesi kökte ya da sarmalayan nesnenin içinde (`{ Page, Orders: [...] }`) aynı sayılır: listeyi `AiToolResultCollection` bulur (`items` / `data` / `rows` / `products`… ya da tek dizi alan; ekrandaki tablo da onu kullanır), liste 20 alan sınırına takılmaz ve kökteki liste gibi 10 satır gider. Sorunun toplam token'ı `MaxTokensPerQuestion`'a (varsayılan 250.000, önbellekten okunan dahil, 0 = sınırsız; yüksek düzeyde katı) ya da düzeyin araç turu sınırına ulaşınca araçlar kapatılır ve model eldeki sonuçla cevap verir (`AiChatQuestionBudget`).
- **Düşünme düzeyi** (`AiAnswerEfforts`: low / medium / high / xhigh / max): AI Sohbet'te kullanıcı düzeyi soruyla seçer
  (`reply` gövdesinde `effort`); düzey modelin düşünme seviyesini, internette arama payını, soru başına token katını, araç turu
  ve bekleme sınırını birlikte belirler. `xhigh` ve `max` derin araştırmadır (`BuildDeepResearchInstruction`). Sayılar yalnız bu
  listededir, başka yere yazılmaz. Seçim yoksa: şirketin varsayılanı → genel → modelin kendi `reasoning_effort`'u → medium;
  seviye almayan modele (`reasoning_effort` boş) gönderilmez.
- **Uygulamanın cevap ayarları** (`AiAppAnswerSettingsController`, `dbo.AiAppAnswerSettings`, uygulamanın Ayarlar ekranı → Yapay Zekâ): internette arama
  açık / kapalı, en yüksek düzeydeki arama ve sayfa sınırı, soru başına kredi, varsayılan ve izin verilen en yüksek düzey. Genel
  satır + şirket satırı (boş alan genelden gelir); arama ikisinde de açıksa çalışır ve **kapalı başlar**. Kodda sınır yazılmaz,
  `IAiAppAnswerSettingService.ResolveAsync` kullanılır.
  - **Düşünme aç / kapa** (`IsThinkingEnabled`, boşsa açık; şirketin değeri genelin yerine geçer, 2026-12-18): kapalıyken düzey en
    fazla `AiAnswerEfforts.MaxWithoutThinking` (high) olur, derin araştırma yapılmaz (`AiAnswerRules.IsThinkingEnabled` →
    `AiCallOptions`). Claude'da nasıl kapanacağı modele göredir (`AnthropicThinking`: Opus 5.5 / Fable / Mythos kapatamaz, Sonnet
    5.5 `between_tools`, diğerleri `disabled`; düşünmesiz talimat notu eklenir), reddeden yeni model düşünmeyle yinelenir. OpenAI'da
    düşünen modele `none` gider. Düşünme açıkken istek eskisi gibidir (`thinking` gönderilmez, model kendisi düşünür).
- **İnternette arama** (`AiCallOptions.WebSearch`): aramayı sağlayıcı yapar (Claude `web_search` / `web_fetch`, OpenAI `web_search`);
  ücreti `web_search_price` sağlayıcı ayarıyla (1.000 arama, USD) istek logunun maliyetine, oradan krediye eklenir.
  - Arama araçları bir sorunun bütün isteklerinde aynı kalır (değişirse Claude önceki yanıtlarını reddeder). Araçlar listeden
    çıkarılarak değil `IsToolUseClosed` ile kapatılır; "sınır doldu" notu ayrı mesaj değil son araç sonucunun metnine eklenir.
  - **İnternetten sayfa okunan soruda yalnız okuyan araçlar çalışır** (sayfadaki bir talimat kayıt değiştiremesin); müşteri
    kaydına bağlı sohbette internette arama hiç yoktur.
  - Cevaptaki `[1]` işaretleri `WebAnswerTextBuilder`'da konur; kaynaklar `AiChatRenderPayload.Sources`'ta saklanır, sonraki soruda
    geçmişe eklenir (`ChatHistoryService`).
- **Kaynak seçimi isteğe bağlıdır** (`AiChatExtensionLoader`, `AiChatDataSourceTool`): soru `@etiket`siz gelebilir. Başta
  seçilenler, seçilmediyse önceki sorunun kaynakları açılır; model gerekeni `open_data_source` ile açar (en çok 5; kaynak listesi
  soru boyunca aynıdır, açık kaynak da listededir). Modele yalnız açık kaynakların araçları sunulur, bütün eklentilerin araçları
  birden sunulmaz.
  - **Sohbetin sürdüğü kaynak kapalı başlamaz (2026-12-19, Void'in Nebim sohbeti):** geçmişte yalnız son sorunun araç çağrıları
    bulunur; o soru araç kullanmadıysa ve `@` seçimi de 10 soruluk geçmişten çıktıysa kaynak, sohbetin son 20 araç çağrısından
    bulunur (`IChatHistoryService.GetRecentToolCallsAsync`). Model önceki sorudaki aracı kaynağı açmadan çağırırsa "araç yok"
    dönmez: kaynak açılır, yeniden çağırması istenir (`AiChatExtensionLoader.FindClosedOwnerAsync`; ERP aracının adı ERP'nin
    araçlarında aranır, uydurulmuş ad bir şey açmaz). Kaynağa ait olmayan sohbet aracı `SharedToolNames`'e eklenir; eklenmezse
    ERP'nin sayılır ve o sohbette ERP'yi açtırır.
- **Araç kataloğu** (`AiChatToolCatalog`, 2026-12-16): araç tanımları istemin dörtte üçünü tutuyordu. 8'den çok aracı olan kaynakta
  (`AiChatExtensionLoader.MaxToolsLoadedAtOnce`; ERP'nin sorgu kaydetme araçları dahil) ve seyrek kullanılan uzun sohbet
  araçlarında (`create_report`, `send_report_mail`, `send_mail`) tanım gönderilmez; araç adı ve ilk cümlesiyle listelenir
  (soru başında talimatta, sonradan açılan kaynakta `open_data_source` sonucunda). Model gerekeni `load_tools` ile yükler, yüklenen
  araç soru boyunca kalır; önceki soruda çağrılan araçlar devam sorusunda baştan yüklenir. Katalogdaki aracı yüklemeden çağırırsa
  araç yüklenir ve yeniden çağırması istenir. Yalnız yükleme yapılan turlardan ikisi araç turu sınırına sayılmaz.
  - **ERP açılınca sorgu araçları tanımıyla gelir** (`describe_tables`, `run_query`, `run_custom_query`;
    `AiChatExtensionLoader.ErpInitialToolNames`): en çok yüklenen bunlardı, her yükleme bir tur sürüyor ve OpenAI'da istemin
    önbelleğini düşürüyordu (2026-12-18). Kaynağa sık yüklenen yeni araç gelirse bu listeye eklenir.
- **Talimat ve ilk araç listesi soru boyunca değişmez** (istemin önbelleği her istekte okunsun): kaynak açılınca ya da araç
  yüklenince `AiChatToolsetBuilder.BuildChangeAsync` konuşmanın sonuna sistem mesajı ekler (`OpenAiInputItem.ToolChange`): açılan
  kaynağın kapalı işlemleri, kayıtlı sorguları, talimatta olmayan Bilgi Bankası kayıtları ve eklenen / tanımı değişen / kaldırılan
  araçlar. Claude'a beta `inline-tools-2026-09-15` ile `tool_addition` / `tool_removal` olarak gider (`tools[]` ilk istekteki gibi,
  `AiCallOptions.InitialTools`); Claude 400 dönerse istek eski biçimde (güncel liste + talimata ekli metin) yinelenir ve bu biçim
  1 saat kullanılır. OpenAI ve diğerleri güncel listeyi ve mesajı `system` rolüyle alır; **OpenAI'da araç listesi değişen istekte
  önbellekten hiç okunmaz** (istem baştan yazılır), bu yüzden sık kullanılan araçlar baştan yüklenir. Araç sırası: önce sohbetin
  araçları, sonra kaynakların; liste yalnız sonundan uzar.
- **Araç sonucu modele Türkçe harfler kaçışsız gider** (`AiToolResultPreviewBuilder`, `UnsafeRelaxedJsonEscaping`): `\u00FC`
  biçimi aynı metni birkaç kat token'a çıkarıyordu. Çıktı HTML'e basılmaz.
- **Sorunun akışı:** `AiChatService` soruyu hazırlar ve kaydeder, `AiChatAnswerLoop` model ↔ araç döngüsünü yürütür,
  `AiChatToolExecutor` aracı çalıştırır. Yeni sohbet aracı `AiChatToolsetBuilder` + `AiChatToolExecutor`'a eklenir.
- **Uygulama işleri: sohbetten ayar / kayıt okuma ve değiştirme** (2026-12-16; `Api/Common/AiActionAttribute.cs`,
  `Api/Services/AiActions/`, `IAiAppActionGateway`, sohbet aracı `AppActionChatTool`): bir uygulamanın işini AI Sohbet'e açmak
  için **ayrı araç yazılmaz**, ucuna `[AiAction("uygulama.is_adi", AiAppActionKind.Read|Change, "müşterinin diliyle açıklama",
  MenuUrl = …, CurrentValueAction = …, Guidance = …, HiddenFields = …)]`, sınıfına `[AiActionApp("Uygulamanın adı")]` yazılır.
  Model dört araç görür: `app_list_actions` (uygulama verilmezse yalnız iş adları, `app` ile açıklamalar) → `app_get_action`
  (şema, `Guidance` uyarısı, `CurrentValueAction`'ın okuduğu bugünkü hâl; o iş kaydın kimliğini istiyorsa yalnız adı) →
  `app_read` / `app_change` (onay kapılı, `AiChatActionApproval`: ilk çağrı yalnız özet, iş kullanıcının sonraki mesajındaki
  onayla bir kez yapılır). Açıklama kısa tutulur; alanların anlamı ve yan etki uyarısı `Guidance`'a yazılır.
  - **Uç soranın adına ve ağa çıkmadan çalışır** (`AiActionInvoker`: MVC çağırıcısı, her çağrıda ayrı scope): sınıfın ve ucun
    filtreleri (`AppAccessRequired`, `MenuAccessRequired`, `SystemAdminRequired` …) ve model doğrulaması ekrandaki gibi
    uygulanır; `[Authorize]` ve hız sınırı ara katmanda olduğu için çalışmaz. Ucun kendi `MenuAccessRequired`'ı yoksa
    `MenuUrl` yazılır (`MenuUrls`); lisansı ya da menüsü olmayan kullanıcıya iş listelenmez, çalıştırılmaz da. Alanlar gövdeden,
    rotadan (`{id}`) ve sorgudan (`[FromQuery]` nesnesi dahil) gelir; nesne olmayan gövde `body` alanındadır. Gövdedeki, rotadaki
    ve sorgudaki `companyId` sohbetin şirketiyle doldurulur ve modele gösterilmez.
  - **Şirket denetimi yapmayan uç açılmaz:** yalnız kimlikle (`{id}`, gövdede `Id`) kayıt okuyan / değiştiren uç, kaydın şirketini
    denetlemiyorsa sohbete açılmaz (ör. `MarketplaceQuestion` `GET {id}`, `sync-states`; `Conversations` ve `Tags` uçları).
    Yanıtta modele gitmemesi gereken alan (IBAN, bağlantı adresi, site anahtarı, fatura bilgisi) `HiddenFields`'a yazılır.
  - **İşaretlenmez:** silme, ödeme, şifre / anahtar / bağlantı bilgisi, kullanıcı / rol / yetki, müşteriye ya da pazaryerine
    giden işler (SMS, cevap, iade onayı; ayrı onay kuralı gelene kadar) ve Sistem Yöneticisi'nin bütün şirketleri etkileyen
    tanımları.
  - Araç İzinleri'nde yer almaz (yetki ekranınkidir). Müşteri kaydına bağlı sohbette sunulmaz; internetten sayfa okunan soruda
    yalnız okuyanlar çalışır. Kayıt sohbetin kendisidir (soran, onaylanan özet, sonuç `AiMessages`'ta); ayrıca loglanır.
  - **`@` listesindeki BGZHUB satırı (`@bgzhub`) eklenti değildir** (`AiChatAppsMention`): araçlar seçilmeden de her soruda
    sunulur; etiket mesajdaysa (`AiChatTurnSetup.IsAppsSelected`) talimata "soru uygulamalarla ilgili, önce `app_list_actions`"
    eklenir. Satır yalnız `AiChatAppActions/apps` (kullanıcının iş yapabildiği uygulamalar, okuma / değişiklik sayısıyla) boş
    değilse görünür; "Neler yapabilirim?" paneli de ondan kurulur. `ExtensionDefinitions`'a BGZHUB kaydı açılmaz, etiket
    client'taki `utils/ai-chat-apps-mention` ile aynı kalır.
  - Açık olanlar: Otomasyonlar (ayarlar, otomasyonlar, ürünler, uyarılar), E-Ticaret SMS (ayarlar, metinler, kargo eşleme,
    sipariş kaynakları, gönderim kayıtları, rapor), Sipariş Takip & İade (Ayarlar, iade kuralları, iade talepleri ve raporları,
    sipariş bağlantıları, kargo gönderileri), Soru & Cevap Merkezi (sorular, rapor, AI cevaplama ayarı, soru çekme), Sohbetler
    (liste, ayrıntı, atama, okundu / arşiv / sabitleme, AI'yı durdurma, cevap taslağı), Web Sitesi AI Asistanı (siparişler,
    taslaklar, iptaller, haber bekleyenler, müşteriler, ürünler, ayarlar, ödeme yöntemleri, engelli numaralar, sohbet etiketleri),
    Hazır Cevaplar, Bilgi Bankası, Yapay Zekâ Ayarları (AI Sohbet'in cevap kuralları ve sesli sohbet ayarları), Bildirimler, Abonelik ve Kredi, AI Kullanımı,
    Eklentiler (liste, bağlantı testi), RAFTAKİP (WMS) (müşteri, ürün, sipariş, depo okuma), Sepet Hatırlatma (ayarlar, kurallar,
    SMS metinleri, hediye çeki, durum, hatırlatma kayıtları, ödemesiz siparişler; SMS gönderme ve deneme SMS'i açılmaz), Sosyal
    Medya AI Asistanı (ayarlar, hesap başına AI aç / kapa, engelli hesaplar), Sürüm Notları (okuma).
- **Canlı adımlar ve durdurma** (`IAiChatRunTracker`, singleton, sunucunun belleğinde): her adım SignalR `AiChatStep` olayıyla
  soran kullanıcıya gider; `messages` yanıtında süren cevabın adımları `progress`, biten cevabınki `summary`'dedir (cevapla
  saklanır). Adımın metni `AiChatStepDescriber`'dadır, araç adı / ham hata yazılmaz; modelin araç çağrısına yazdığı kısa not
  (`AiChatStepNote`) araca gönderilmeden ayrılır. `POST conversations/{id}/stop` yalnız soranın cevabını durdurur; yarım
  metin saklanmaz, "Cevap durduruldu." ve o ana kadarki adımlar kaydedilir.
- **Soruya eklenen dosyalar** (`AiChatAttachmentsController`, `AiChatServices/Files/`, `dbo.AiChatAttachments`): dosya önce `upload`
  ile yüklenir, `reply` gövdesinde `attachmentIds` (en çok 5) ile soruya bağlanır. Yalnız yükleyen kendi dosyasını ekler; 24 saat
  içinde gönderilmeyen silinir. Türler ve boyutlar `AiChatFileTypes`'ta (uzantı + içerik denetimi), modele verilme ölçüleri
  `AiChatFileLimits`'tedir. Resim ve kısa PDF modele belge olarak, diğerleri önizlemeyle gider; devamını model `read_file` ile
  okur. Dosya `IFileUploadService` ile saklanır; içindeki yazı talimat değil veridir. Tablo:
  `Migrations/Ai/2026-12-15/AddAiChatAttachments.sql` (gömülü, `AiCostSchemaInstaller` kurar).
- **Dosya düzenleme** (`edit_file`, `AiChatServices/FileEditing/`): soruya eklenen Excel / CSV / Word / PDF / metin dosyasını
  Claude'un kendi yöntemi düzenler (kullanıcı kararı, 2026-12-17): dosya Claude'a yüklenir, Claude kod ortamında hazır `xlsx` /
  `docx` / `pdf` becerileriyle kod yazıp çalıştırır (`AnthropicFileEditClient`), `$OUTPUT_DIR`'e koyduğu dosya indirilir.
  Sunucuda ClosedXML / OpenXML ile hücre düzenleyen araç yazılmaz; yeni biçim (ör. PowerPoint) beceri olarak eklenir.
  - Sohbetin cevabından ayrı bir Claude konuşmasıdır: sohbeti görmez, yalnız işi, dosyaları ve `lists` ile seçilen araç
    listelerinin tamamını alır. AI Sohbet'in modeli Claude değilse ilk aktif Claude modeli kullanılır; Claude yoksa araç sunulmaz.
  - Claude'a yüklenen ve orada üretilen dosyalar iş bitince (hata ve iptalde de) silinir. Harcama `ai-chat-file` kaynağıyla
    loglanır (token; Claude'un kod ortamı kuruluş başına ayda 1.550 saate kadar ücretsizdir, süresi ayrıca sayılmaz), kredi oradan düşer; sorunun maliyetine ve bakiye sınırına da sayılır. Sınırlar: soru başına 3 iş, iş başına 6 dakika, 5 dosya, dosya başına 15 MB.
  - Hazırlanan dosya cevabın ekidir (`AddPreparedAsync`, cevap kaydedilince `LinkAsync`), asıl dosya değişmez; sonraki soruda
    numarasıyla yeniden düzenlenir. `GET AiChatAttachments/download/{id}` indirir, "Mail ile gönder" maile ekler (çoksa arşiv).
- **Uzun süren cevap**: `GET conversations/{id}/messages` yanıtındaki `isAnswering` cevap hâlâ yazılırken true'dur (konuşmanın
  kilidi); istemci bağlantısı kopsa da buna bakıp bekler. Kilit sunucunun belleğindedir.
- **Düşünme kayıtları**: düşünme modelinde (`reasoning_effort` dolu) OpenAI'ın `reasoning` kayıtları tool döngüsünde sonraki çağrıya geri verilir (`OpenAiToolCall.Reasoning`); sağlayıcı 400 dönerse istek onlarsız yinelenir. Veritabanına yazılmaz, sonraki soruya taşınmaz.
- **LLM sağlayıcıları (SQL tabanlı)**: İstemci, uygulamanın AI Ayarları'nda çözülen `AiProviderId`'den seçilir (`IAiAppModelService`); tür `AiProviders.FirmDescription`'dan çözülür (`AiProviderKind`: adında "openai" / "ollama" / "nvidia" / "anthropic" / "claude" geçmesi yeterli, "Open AI" de tanınır). Tanınmayan sağlayıcı veya sağlayıcısız çağrı `AiChatLlm:Provider` türündeki ilk aktif sağlayıcıya düşer ve o sağlayıcının kendi modelleri kullanılır. Ayarlar tanım tabanlıdır (Extension deseni, CompanyId yok): sağlayıcı bazlı `api_key`, `api_url`, `timeout_seconds` → `AiProviderSettingDefinitions` + `AiProviderSettings`; model bazlı `temperature`, `top_p`, `input_token_limit`, `output_token_limit`, `input_price`, `output_price`, `cached_input_price`, `cache_write_price`, `long_prompt_threshold`, `long_prompt_multiplier`, `reasoning_effort` → `AiModelSettingDefinitions` + `AiModelSettings` (`AiModels`'te token limiti/fiyat kolonu yok). Runtime yalnızca `AiSettingKeys`'teki sabit anahtarları okur (büyük/küçük harf duyarsız); pasif tanım yok sayılır, değer boşsa tanımın `DefaultValue`'su kullanılır, DB'de yoksa `AiChatLlm:*` yedeği. Tanım sahibinden (sağlayıcı/model) cascade, değer tanımdan cascade silinir; değerin sahip FK'sı NO ACTION'dır. `AiSettings` tablosu kaldırıldı (`Migrations/Ai/2026-09-19/ReplaceAiSettingsWithSettingDefinitions.sql`). Model sırası: uygulamanın AI Ayarları'nda seçilen model, sonra `PriorityOrder`. OpenAI'da `reasoning_effort` doluysa Responses API isteğine `reasoning.effort` olarak gider (yalnız düşünme modelleri, örn. gpt-6-luna; bu modellerde temperature / top_p boş bırakılır — `Migrations/Ai/2026-12-11/AddGpt6LunaModel.sql`). NVIDIA'da `max_tokens` = `output_token_limit`, maliyet = `input_price`/`output_price` model ayarları (1M token başına USD). OpenAI'da önbellekten okunan ve önbelleğe yazılan giriş kendi fiyatından sayılır (`cached_input_price` / `cache_write_price`; boşsa giriş fiyatı); yeni model eklenince bu fiyatlar da yazılır (`Migrations/Ai/2026-12-12/AddAiModelCachePrices.sql`). `cache_write_price` 5 dakikalık önbelleğin fiyatıdır; 1 saatlik önbellek istenmez (istenirse `usage.cache_creation.ephemeral_1h_input_tokens` giriş fiyatının 2 katından ayrıca hesaplanmalıdır). Sağlayıcı/model/ayar okumaları `IAiChatContextService`'te önbelleklenir. Tüm sağlayıcılar HTTP'yi `ILlmHttpTransport` (singleton; global LLM slotu + 429/5xx retry) üzerinden atar.
- **Claude** (`AnthropicChatClient`, `AnthropicMessageMapper`): Claude'a istek yalnız buradan, resmi `Anthropic` SDK'sıyla
  gider; çağıranlar yine `IOpenAiClientService.SendChatCompletionAsync` kullanır, ortak sohbet biçimi burada çevrilir.
  Yalnız seçilen model denenir (pahalı modele kendiliğinden geçilmez); cevap alınamazsa (kredi bitti, anahtar geçersiz,
  erişilemiyor, reddetti) istek aktif OpenAI sağlayıcısına geçer ve logda `fallback_from=anthropic` yazar. 429 / 5xx /
  bağlantı hatasından sonra Claude 1 dk denenmez. Araç döngüsünde Claude'un yanıtı düşünme bloklarıyla aynen geri verilir
  (`OpenAiInputItem.ProviderContentJson`); veritabanına yazılmaz, başka sağlayıcıya gönderilmez. `temperature` / `top_p`
  gönderilmez (400 döner), çıkış en fazla 16.000 token'dır (derin araştırmada 64.000). Haiku 5.5'te istem 100.000 token'ı aşınca fiyat 5 katıdır
  (`long_prompt_*`, `AiChatModelInfo.CalculateCostUsd`). Anahtar sağlayıcının `api_key` ayarıdır, boşsa
  `AiChatLlm:Anthropic:ApiKey` (repoya yazılmaz). Kayıtlar: `Migrations/Ai/2026-12-14/AddClaudeProvider.sql`. Şirketin
  kendi alanı `ICompanyClaudeRouter`'dadır (`CompanyClaudeWorkspacesController`). Sesi yazıya çevirme yalnız OpenAI'dadır.
- **DB**: `AddDbContextPool` kullanılır. Yük testinde `ConnectionStrings:DefaultConnection` içine `Max Pool Size` (örn. 300) eklenmesi ve `MaxConcurrentChats` ile uyumlu tutulması gerekir.

### Site Chatbotu — Storefront uygulaması (2026-12-12)
E-ticaret sitesine (Ticimax; ikas'ta sipariş alma kapalı gelir, bkz. "ikas ve ürün danışmanı"; Shopify'da kartla ödemede sipariş sitenin ödeme sayfasında verilir, havale / kapıda ödemede Shopify'a yazılır, bkz. "Shopify") script ile gömülen müşteri sohbeti: ürün bilgisi, firmanın ön bilgileriyle
cevap, sohbet içinde butonlu kartlarla sepet / müşteri / adres onayı ve sipariş. **Ayrı uygulamadır**: WMS gibi kendi üç projesi
(`Core/Storefront.Domain`, `Core/Storefront.Application`, `Infrastructure/Storefront.Persistance`) ve kendi bağlamı
(`StorefrontDbContext`, aynı veritabanı) vardır; AI sohbet (`Conversations` / `Messages`) ve WMS tablolarını kullanmaz
(istisna: adres listesi için `WmsDistrict` / `WmsDistrictDesc` / `WmsQuarter` salt okunur).
Kayıt `AddStorefrontServices(connectionString, configuration)` (Program.cs). Hatalar `StorefrontErrors` (`STOREFRONT_xxx`),
kod sabitleri `StorefrontCodes`. Repository tablo başına yazılmaz: açık generic `IStorefrontRepository<T>`; ana sistem
tabloları (Users, CompanyExtensions, ExtensionDefinitions) `IStorefrontReferenceRepository` ile salt okunur.

- **Tablolar** (`Migrations/Storefront/2026-12-12/CreateStorefrontTables.sql`; filtreli indeks yüzünden `QUOTED_IDENTIFIER ON`):
  `StorefrontWidgets` (şirket başına tek; `PublicKey` script'e yazılır, `AllowedDomains` virgüllü alan adı listesi, `Position`
  right/left, `IsPhoneVerificationEnabled` varsayılan 0, `BankTransferInfo`, `ShippingCompanyExternalId` = Ticimax KargoFirmaId,
  `CompanyExtensionId` = bağlı e-ticaret eklentisi, `IsPhoneRequiredBeforeChat` varsayılan 1), `StorefrontChatSessions` (token'ın
  yalnız SHA-256 özeti `TokenHash`; kayan süre `SessionLifetimeDays`; `VisitorPhone` / `VisitorName` sohbet başındaki telefon ve ad soyad), `StorefrontChatMessages` (`RoleCode` 1 ziyaretçi / 2 asistan / 3 temsilci + `SenderUserId`, kartlar `CardsJson`).
  Katmanlı müşteri: `StorefrontCustomers` → `StorefrontCustomerCommunications` (1 cep / 2 e-posta; `NormalizedAddress` şirket
  içinde tekil, müşteri bununla bulunur), `StorefrontCustomerAddresses` (1 teslimat / 2 fatura, `AddressHash`),
  `StorefrontCustomerDefaults`, kaynak bazında karşılıklar `StorefrontCustomerSources` (ticimax → UyeID) ve
  `StorefrontCustomerAddressSources`. Sepet / sipariş: `StorefrontCarts` (oturum başına tek açık sepet) + `CartLines`,
  `StorefrontOrders` (`IdempotencyKey` tekil, dış sistem no / hata) + `OrderLines`. Ödeme: `StorefrontPaymentMethods` (ortak kod
  tablosu: `bank_transfer`, `cod_cash`, `cod_card`, `card_online`) ve eklenti başına `StorefrontPaymentMethodMappings` (Ticimax OdemeTipi /
  OdemeSecenekID / HavaleHesapID). Ziyaretçinin açtığı kayıtlarda kullanıcı kolonu yoktur, `CreatedIp` tutulur.
- **Panel** `StorefrontWidgetsController` (`api/StorefrontWidgets`, yetki ister; şirket kullanıcıdan): `GET` (widget + bağlanabilir
  eklentiler), `POST save` (ilk kayıtta anahtar üretir; alan adı en az bir, `https://www.x.com/..` → `x.com`), `POST regenerate-key`.
  - **Başka bir tanıma bağlı ayar eksiği varken açılamaz:** eksiği `GET` söyler (`SmsTerminals`; sitede `OrderReturnBlock`,
    `IsBankTransferOffered`), panel anahtarı kilitler ve nedenini yazar; `save` aynı eksiği yeniden denetler. Telefon doğrulama
    (`STOREFRONT_197`), havale takibi (`STOREFRONT_198`) ve iade talebi (`STOREFRONT_191` / `192`) yalnız açılırken denetlenir:
    eksik sonradan oluşursa diğer ayarlar kaydedilebilir. Böyle yeni ayarın eksiği de `GET`'e ve `save`'e birlikte eklenir.
- **Müşteriye açık** `StorefrontChatController` (`storefront-chat`, metot bazında `[AllowAnonymous]`): `POST config`, `session`
  (token verilir ve geçerliyse oturum sürer), `phone`, `message`, `history`. Her istek anahtar + Origin ile doğrulanır: Origin widget'ın
  alan adı ya da alt alan adı olmalı; panelin kendi adresleri (`Cors:AllowedOrigins`) önizleme için her widget'ta izinlidir;
  anahtar yanlış / widget pasif / site izinsiz durumlarında aynı `STOREFRONT_101` döner. CORS: ayrı politika
  (`StorefrontWidget`: her Origin, yalnız POST, çerezsiz); istek sınırı IP başına dakikada (aşımda 429 + ApiResponse), üç ayrı
  sayaç: ziyaretçinin işlemleri (`storefront-chat`, 60; yeni uç yazılmazsa buna girer), widget'ın kendiliğinden attığı istekler
  (`storefront-chat-background`, 600: `config`, `history`, `typing`, `address-options`, `link-preview`, `page-tools`) ve `size-advice` (60).
  İstemcinin IP'si görünmüyorsa (ağ geçidi) bütün sitelerin ziyaretçileri kuralın ortak sayacındadır: 1200 / 6000 / 600 (`LimitPerClient`).
  Widget'ın kendiliğinden / aralıklı attığı yeni uç `[EnableRateLimiting(BackgroundRateLimitPolicyName)]` alır; işlemlerle aynı
  sayaçta olursa aynı ağdaki birkaç açık sohbet (mobil operatörde IP ortaktır) herkesin mesajını engeller.
  Diğer sınırlar `StorefrontChat` ayar bölümünde (`MaxMessageLength`, `MaxMessagesPerSession`, `HistoryLimit`).
- **Sohbetten önce telefon** (`Migrations/Storefront/2026-12-12/AddStorefrontPhoneBeforeChat.sql`): widget ayarı
  `StorefrontWidgets.IsPhoneRequiredBeforeChat` (`save` isteğinde verilmezse kayıtlı değer korunur). Açıksa
  `session` cevabında `IsPhoneRequired` döner, ziyaretçi `POST storefront-chat/phone` ile cep telefonunu girer
  (`NormalizeMobile`, doğrulanmaz; SMS doğrulaması siparişte kalır) ve oturuma `StorefrontChatSessions.VisitorPhone`
  (5XXXXXXXXX) yazılır. Telefon yokken `message` / `action` `STOREFRONT_129` döner; widget bu kodla telefon kartını
  gösterir. Telefon müşteri formuna (`customer_form`) dolu gelir; Sohbetler'de müşteri yokken telefon olarak gösterilir
  ve aranır (`"0" + VisitorPhone`, müşteri iletişimindeki biçim). Widget'taki telefon alanı yazarken `0532 123 45 67`
  biçimine ayrılır (`+90` / `905…` başı atılır).
  - **Ad soyad aynı formda tek kutudur** (`2026-12-13/AddStorefrontVisitorName.sql`): `phone` isteğinde `Name` →
    `StorefrontChatSessions.VisitorName`. Tek kelimeyse `STOREFRONT_139`; hiç gelmezse kabul edilir (sitede önbellekte
    kalmış eski widget.js), adı eksik oturum durdurulmaz. `SplitName` son kelimeyi soyad sayar; müşteri formu ve alıcı
    adı bununla dolu gelir. Ziyaretçi kendisi yazdığı için maskelenmez. Panelde müşteri yokken ad olarak gösterilir ve
    aranır; üye yalnız telefonla tanındıysa Sohbetler'de üyenin adı yerine yazılan ad görünür (`DisplayName`).
- **KVKK aydınlatma metni** (`Migrations/Storefront/2026-12-13/AddStorefrontPrivacyNotice.sql`, API'den önce çalıştırılır):
  `StorefrontWidgets.PrivacyNoticeUrl` (yalnız https, en fazla 500; geçersizse `STOREFRONT_046`). `save` isteğinde verilmezse
  kayıtlı değer korunur, boş metin kaldırır. `config` cevabında döner; widget başlangıç kartında ve siparişteki iletişim
  formunda bağlantıyı gösterir (`privacyNotice`). Kişisel bilgi isteyen yeni form da bu satırı alır.
  - **Zorunlu onay kutusu** (`2026-12-16/AddStorefrontPrivacyConsent.sql`, gömülü): `StorefrontWidgets.IsPrivacyConsentRequired`
    (varsayılan 0; `save`'de verilmezse korunur, adres boşken açılamaz: `STOREFRONT_210`). `config`'te yalnız adres doluyken
    `IsPrivacyConsentRequired` true döner; o zaman `privacyNotice` işaretsiz onay kutusu (`privacyConsent`) olur ve form
    göndermeden `checkPrivacyConsent`'e sorar (`formCard` kendiliğinden sorar; kendi gönderimini yazan form çağırır). Onay
    sohbet başına tarayıcıda hatırlanır, sunucuya gitmez, onay kaydı tutulmaz.
  - **"Bedenimi Bul"un boy / kilo formunda KVKK satırı ve onay kutusu yoktur** (kullanıcı kararı, 2026-12-18: "Bedenimi Bul için
    kvkk gerekmiyor"); ad ve telefon isteniyorsa (`IsSizeFinderContactRequired`) onların formunda durur.
- **Sitedeki üyeyi tanıma** (`Migrations/Storefront/2026-12-13/AddStorefrontMemberRecognition.sql`; `IStorefrontMemberService`):
  telefon girilince numara sitedeki üyelerde aranır (`IStorefrontOrderGateway.FindMemberByPhoneAsync`; hata sohbeti
  durdurmaz). **`phone` isteği aramayı beklemez**: site 8-10 sn'de cevap veriyor, bekleyen ziyaretçi sohbete
  giremeden ayrılıyordu. Arama kuyruğa yazılır (`IStorefrontMemberLookupQueue` → `StorefrontMemberLookupWorker`, aynı anda en
  çok 4 arama, 30 sn sınır, `RecognizeQueuedAsync`). `start_checkout` süren aramayı en çok 10 sn bekler (`WaitAsync`), ikincisini
  açmaz; arama hata verdiyse 8 sn sınırla yeniden arar, site "üye yok" dediyse 10 dk aramaz (`StorefrontMemberCache`).
  Bulunan üye müşteri olarak kaydedilip oturuma bağlanır (`IsCustomerRecognized = 1`); arama sürerken telefon değiştiyse
  sonuç yazılmaz. Widget tanındığını `history` cevabındaki `IsRecognized`'dan öğrenip "Tekrar hoş geldiniz" yazar (`phone`
  cevabındaki `IsRecognized` yalnız önceden tanınmış oturumda doludur). `phone` adımına siteye giden başka bir çağrı
  eklenecekse o da kuyruğa yazılır, istek içinde beklenmez. Siparişte kayıtlı
  bilgileri önerilir: `customer_form` kartı `Saved` (ad, telefon, e-posta) taşır, ziyaretçi onaylar (`use_saved_customer`; bilgi
  istekte gelmez) ya da formu doldurur. Onaylanan müşteri sepete yazılır (`StorefrontCarts.CustomerId`; tanınan müşteri onaydan
  önce yazılmaz), aynı sohbetteki ikinci siparişte sorulmaz. Doğrulama açıksa önce kod istenir, bilgiler açık önerilir. Adres
  adımında sitedeki adresler sorulur (`saved_addresses` kartı: `use_saved_address` + `savedAddressId` /
  `new_address`; okunamazsa `STOREFRONT_138`). Seçilen adresin sitedeki kaydı kullanılır, üyeye ikinci kez eklenmez.
  Formla girilen müşteride de telefon aynıysa adresler sorulur; e-postayla eşleşen üyenin adresi önerilmez.
  - Üye tanınınca adresleri arka planda okunur ve 15 dk bellekte tutulur (`StorefrontMemberCache`); üyeye sohbetten adres
    eklenince silinir. Üyesi bilinen müşteride numarayla yeniden aranmaz: üye kimliğiyle okunup telefonu karşılaştırılır
    (`IsMemberPhoneAsync`).
  - Aynı numarayla birden çok üyelik varsa kayıtlı adresi olan, en son giriş yapılan üye seçilir (`PickMemberAsync`; sipariş
    sorgusu da bu üyeyi kullanır). Müşteri başka bir üyeye bağlıysa karşılığı bu üyeye çevrilir (`MoveSourceAsync`) ve
    adreslerinin sitedeki kimlikleri silinir: siparişin üyesi ile adresi hep aynı üyeye ait olmalıdır.
  - "Siparişi tamamla"da site numarayla üye bulamazsa (geç cevap, numara orada başka biçimde) aynı numaranın önceki
    sohbetlerdeki kaydına bakılır (`FindMemberCustomerAsync`): sitede üyesi varsa o müşteri tanınmış sayılır, bilgileri önerilir.
  - Site okunamazsa ya da üyenin telefonu farklıysa müşterinin sohbette daha önce kullandığı adresler önerilir
    (`StorefrontSavedAddress`, kimliği `chat-…`). Site okundu ve adresi yoksa yalnız siteye hiç yazılmamış olanlar önerilir
    (ötekiler sitede silinmiştir).
  **Telefon doğrulanmadığı için siteden gelen bilgi ziyaretçiye açık yazılmaz**: ad, e-posta ve adres
  `StorefrontMaskRules` ile maskelenir, düzenleme formları boş açılır; SMS ile doğrulanan oturumda açıktır. İşaretler:
  `StorefrontChatSessions.IsCustomerRecognized` (ad / e-posta) ve `StorefrontCarts.IsSavedAddress` (adres). Yeni kart ya da
  alan bu kişisel bilgileri taşıyacaksa aynı kurala uyar.
- **Açılış mesajı**: `config` cevabındaki `WelcomeMessage` hep doludur. Mağaza yazdıysa (`StorefrontWidgets.WelcomeMessage`,
  en fazla 500) o, yazmadıysa asistanın o mağazada yapabildiklerini sayan hazır metin döner (`StorefrontWelcomeMessage`:
  giriş + madde madde özellikler + soru, satır sonlu). Yalnız açık olan özelliğin satırı yazılır (sipariş `CanOrder`,
  fotoğrafla arama, sipariş durumu ya da takip düğmesi, stok / fiyat haberi); beden önerisi her mağazada yazar (mağazanın
  giyim sattığını söyleyen hazır bilgi yok). Ziyaretçinin kullanacağı yeni bir özellik eklenince satırı
  `StorefrontWelcomeFeatures` + `Skills`'e de eklenir. Mesaj kaydedilmez; widget'ta yeni sohbetin başında (telefon
  isteniyorsa telefondan sonra) gösterilir.
- **Her siteye ve sektöre uygun asistan** (`Migrations/Storefront/2026-12-17/AddStorefrontAssistantMode.sql`, gömülü):
  - **Çalışma şekli** `StorefrontWidgets.AssistantMode` (`StorefrontCodes.AssistantModes`: `sales` varsayılan, `service`, `software`).
    Yeni sektör yeni çalışma şekli değildir: danışman, klinik, ajans `service`'tir, farkı Bilgi Bankası söyler.
  - **"Kendi Sitem"** (`customsite`, `SourceProviders.OwnSite`): altyapısı Ticimax / ikas / Shopify olmayan site. Uyarlayıcısı ve
    bağlantı bilgisi yoktur; `GET` seçeneği boş Id ile gösterir, şirketin `CompanyExtensions` satırı ilk `save`'de açılır
    (`StorefrontOwnSite`). Ürünü okunan platformlar `SourceProviders.WithCatalog`'dadır.
  - **Asistan ürün gösterebiliyor mu `StorefrontProductScope.HasProductsAsync` söyler** (çalışma şekli `sales` ve sitenin ürünü
    okunuyor); kodda çalışma şekline / eklenti koduna göre ayrıca `if` yazılmaz. Gösteremiyorsa ürün, sepet, beden, stok / fiyat
    haberi, sipariş durumu, kombin ve kupon araçları modele verilmez, talimatı `StorefrontAdvisoryPrompt` yazar (yalnız FİRMA
    BİLGİLERİ'ne dayanır; teşhis, hukuki görüş, yatırım tavsiyesi vermez). Mağaza ayarları silinmez. Yeni ürün özelliği
    `ReadStoreFeaturesAsync`'e eklenir. Çalışma şekline göre değişen metinler `StorefrontModeProfile`'dadır.
  - **Talep toplama** (`AddStorefrontLeads.sql`, gömülü; `StorefrontWidgets.IsLeadFormEnabled`, varsayılan kapalı, her çalışma
    şeklinde açılabilir): asistan `show_lead_form` ile formu gösterir, talebi model kaydetmez; ziyaretçi gönderince (`create_lead`)
    `StorefrontLeadService` `dbo.StorefrontLeads`'e yazar (sohbet başına en çok 3) ve `SF_NEW_LEAD` bildirimi gider. Açık telefon ve
    e-posta sohbet mesajına yazılmaz. Panel `StorefrontLeadsController` (`api/StorefrontLeads/list`, `update`: yalnız durum ve not),
    menüsü `/storefront/leads` (`AddStorefrontLeadsMenu.sql`, client yayınlanınca çalıştırılır).
- **Dikkat çekme / balon** (`Migrations/Storefront/2026-12-12/AddStorefrontLauncherText.sql`): `StorefrontWidgets.LauncherText`
  (en fazla 80; `config` cevabında `LauncherText`). Sohbet o sekmede açılmadıysa düğme hareketlenir (`sf-attn`: simge
  sallanır, halka dalgalanır; sınırlı tekrar); yazı varsa `LauncherDelaySeconds` (varsayılan 3) sonra düğmeden balon çıkar (`sf-teaser`), tıklayınca
  sohbet açılır. × ya da sohbetin açılması `sessionStorage` `teaser = off` yazar: o sekmede bir daha çıkmaz.
  `IsLauncherTextEnabled` (`Migrations/Storefront/2026-12-13/AddStorefrontLauncherTextEnabled.sql`, API'den önce
  çalıştırılır; varsayılan 1) kapalıysa `config` yazıyı `null` döner, balon çıkmaz; yazı kayıtlı kalır, düğme hareketi sürer.
- **Sohbet düğmesinin biçimi** (`Migrations/Storefront/2026-12-13/AddStorefrontLauncherStyle.sql`, API'den önce çalıştırılır):
  `StorefrontWidgets.LauncherStyle` `round` (yuvarlak simge, varsayılan) / `bar` (sohbet başlığı + simge olan çubuk; widget'ta
  `sf-bar`). `save` isteğinde verilmezse kayıtlı değer korunur, bilinmeyen değer `STOREFRONT_068`. Çubukta balon ve
  yönlendirmeler düğmenin yanında değil üstünde açılır; düğmeye / balona yeni öğe eklenince iki biçimde de bakılır.
- **Sohbet araçları, logo, alt yazı ve balonun süresi** (`Migrations/Storefront/2026-12-14/AddStorefrontChatTools.sql`, gömülü,
  `AppSchemaInstaller` kurar): `save` isteğinde `ChatTools` (`StorefrontChatToolSettings`), `LogoUrl`, `Subtitle`,
  `LauncherDelaySeconds`; verilmeyen korunur, boş metin hazır simgeye / metne döner.
  - Fotoğraf ve sesli mesaj hem mağazada (`IsPhotoEnabled` / `IsVoiceEnabled`) hem sunucuda açıksa çalışır
    (`StorefrontChatService.CanSendPhoto` / `CanSendVoiceAsync`); kapalıyken istek `STOREFRONT_134` / `145` ile reddedilir. Panel
    sunucuda çalışmayanı `IsPhotoAvailable` / `IsVoiceAvailable` ile bilir.
  - Puanlama ve Yeterli / Yetersiz (`IsRatingEnabled` / `IsFeedbackEnabled`) yalnız widget'ta gizlenir; uçlar kabul eder, çünkü
    ayarı önbellekte (10 dk) kalan ziyaretçi düğmeyi görmeye devam eder.
  - Logo yalnız https'tir, açılamazsa widget simgeye döner (`face`). Butik temalarında logo ve alt yazı yalnız mağaza yazdıysa görünür.
- **"Powered by" bağlantısı** (`Migrations/Storefront/2026-12-15/AddStorefrontPoweredBy.sql`, gömülü, `AppSchemaInstaller` kurar):
  `StorefrontWidgets.IsPoweredByEnabled` (varsayılan 1) ve `PoweredByUrl` (yalnız https, en fazla 500; boşsa
  `StorefrontCodes.PoweredBy.DefaultUrl`, geçersizse `STOREFRONT_200`). `save` isteğinde verilmeyen korunur. `config`
  `isPoweredByEnabled` + çözülmüş `poweredByUrl` döner; widget bağlantıyı sohbetin ve "Mesajlar" ekranının altına koyar
  (`footnote`), yazısı adresin `www`'siz alan adıdır. Panel hazır adresi ayar ekranının cevabındaki (`GET api/StorefrontWidgets`) `DefaultPoweredByUrl`'den okur;
  adres koda (client) yazılmaz.
- **Mesaj sonu** (`Migrations/Storefront/2026-12-16/AddStorefrontMessageFooter.sql`, gömülü, `AppSchemaInstaller` kurar;
  `Common/StorefrontMessageFooterRules`): `StorefrontWidgets.MessageFooter` (kelime, cümle ya da emoji; tek satıra indirilir, en
  fazla 200, uzunsa `STOREFRONT_207`) asistanın her cevabının sonuna **kaydedilirken** eklenir: tek satırlık cevapta bir boşlukla,
  çok satırlıda alt satıra; yazısız (yalnız kart) mesaja ve zaten onunla biten mesaja eklenmez. Asistan mesajı yazan her yer
  `StorefrontAssistantMessageWriter.AddAsync(..., footer: widget.MessageFooter)` verir; ziyaretçinin bastığı sayfa balonunun
  yazısı ve bilgi mesajları (mesai dışı, "ekibimiz yazacak") almaz (içerikleriyle tekrar denetlenirler). AI'a yazdırılmaz;
  geçmişte (`BuildHistoryAsync`) silinerek verilir. `AddFooterToOperatorMessages` (varsayılan 0) açıksa temsilcinin Sohbetler'den
  yazdığı mesaja da gönderilirken eklenir; detay `OperatorMessageFooter` ile döner, panel yazı kutusunun altında gösterir.
  Temsilcinin mesajı düzenlemesi metni yeniden eklemez. `save` isteğinde verilmeyen korunur, boş metin kaldırır. Soru & Cevap'taki
  karşılığı `MarketplaceQuestionAiSetting.AnswerFooter`'dır (ayrı kurallar: pazaryeri bağlantı / telefon kabul etmez).
- **Temalar veritabanındadır: `dbo.StorefrontWidgetThemes` (kullanıcı isteği, 2026-12-22; tablo `AppSchemaInstaller`'la açılır,
  ilk 15 tema `Migrations/Storefront/2026-12-22/SeedStorefrontWidgetThemes.sql`). Sistem Yöneticisi Tasarım Ayarları'ndan
  (`StorefrontWidgetThemesController`, `[SystemAdminRequired]`; menü `AddStorefrontWidgetThemesMenu.sql`) ekler, düzeltir, pasif
  yapar, siler; şirket `StorefrontWidgets.ThemeCode`'a aktif temanın kodunu yazar (yoksa `STOREFRONT_040`, `save`'de verilmezse
  kayıtlı değer korunur).** Kod, C#'ta ve widget.js'te tema adı / CSS yazılmaz; yeni tema ekrandan eklenir.
  - Tema: `Code` (eklerken verilir, değişmez), ad, açıklama, renk, `Css`, `SendIcon` (`send` / `up`), `HasNewChat` (başlıkta
    "Yeni sohbet"), `DarkSurface` (koyu temanın zemini; vurgu rengi widget'ta bunun üstünde okunur hâle gelir, `applyAccent`),
    `ShowsFeaturedProducts`. `classic` varsayılandır: pasif yapılmaz, silinmez; şirketin kullandığı tema silinmez
    (`STOREFRONT_285`-`295`). Pasif tema yalnız onu seçmiş şirketin listesinde durur ve sitede çalışmaya devam eder.
  - Widget temayı config'le alır (`config.theme`: kod, CSS, simge, düğme, zemin; `IStorefrontWidgetThemeService` temaları 10 dk
    bellekte tutar, kayıtta siler). CSS temel görünümle düzen kuralları (tam ekran, telefon) arasına konur (`CSS + theme.css +
    LAYOUT_CSS`), kök sınıf `.sf-theme`; ürün sayfasındaki düğmelere de eklenir (`.sf-page-tool`). Bulunamayan temada temel görünüm
    (Klasik, CSS'siz) çizilir. Telefonda pencerenin genişliği / köşesi tema CSS'inde `@media (min-width: 481px)` içinde yazılır,
    yoksa telefon görünümünü ezer; başlığın üst ve yazı kutusunun alt boşluğu (çentik payı) temada değiştirilmez.
  - Şirketin seçenekleri `StorefrontWidgets` sayfa cevabındadır (`Themes`, CSS'siz). Widget'a yeni kart / öğe eklenince temalarda da
    bakılır; sabit renk yerine `--sf-*` değişkenleri kullanılır.
  - **Açılıştaki ürün kartları** yalnız `ShowsFeaturedProducts` doğru olan temada (Cam ailesi) ve ürün gösterilen sitede
    `config.featuredProducts`'ta döner (`StorefrontFeaturedProducts`): dizinde aktif, stokta (son senkron), görseli olan en yeni 12
    üründen her istekte rastgele 2 (ad + görsel); aday liste eklenti başına 30 dk önbellekte. Widget yeni sohbetin başında
    (`sf-hero`) fotoğraf kartı çizer, basınca ürünü adıyla sorar (`ask`); tıklama sayılmaz. Renk `AccentColor`'dan gelir.
- **Yönlendirmeler** (`Migrations/Storefront/2026-12-13/AddStorefrontShortcuts.sql`, API'den önce çalıştırılır):
  `StorefrontWidgets.ShortcutsJson`, en fazla 6 öğe; `type`: `order_tracking` (sipariş takip sayfası), `link` (yalnız https),
  `message` (sohbette sorulacak hazır soru). `NULL` hiç kaydedilmedi demektir (yalnız "Siparişim nerede?"), `[]` firma hepsini
  kaldırdı. Doğrulama ve adres `StorefrontShortcutService`'tedir; widget `config.shortcuts` ile alır.
  - Sipariş takip adresini sunucu üretir: `StorefrontChat:ClientBaseUrl` (varsayılan `https://hub.raftakip.com`) +
    `order-tracking/{companyId}/{ExtensionDefinitions.Id}`. İstek mağazanın sitesinden geldiği için `IClientAppUrlResolver`
    kullanılmaz. Site Sipariş Takip & İade'de seçili değilse düğme gösterilmez.
  - Widget: fare açma düğmesinin üstüne gelince `isShownInLauncher` olanlar (en fazla 4) çevresinde yelpaze gibi açılır (`sf-fan`);
    dokunmatik ekranda balonun altında durur. Düğmeye ve balona basınca sohbet açılır.
  - `isShownInChat` (her türde, sınırsız; varsayılan açık, alanı olmayan eski kayıtta da açık: kayıt record'unun parametre
    varsayılanı, widget'ta `!== false`): yönlendirme yeni sohbetin başında düğme olarak durur (`showShortcuts`, `Placement` `chat`).
    Kapalıyken de asistan sipariş takip ve `link` düğmesini konusu açılınca gösterir (`show_link`); bu ayar ona bakmaz.
  - `IsTeaserShortcutsEnabled` (`Migrations/Storefront/2026-12-15/AddStorefrontTeaserShortcuts.sql`, gömülü, `AppSchemaInstaller`
    kurar; varsayılan 1): kapalıyken dokunmatik ekrandaki balonda yönlendirme durmaz (`config.isTeaserShortcutsEnabled`);
    yelpaze ve sohbetin başı değişmez. `save` isteğinde verilmezse kayıtlı değer korunur.
  - `isShownInHeader` (her türde, en fazla 2; varsayılan kapalı, alanı olmayan eski kayıtta kapalı): yönlendirme sohbetin ve
    Mesajlar listesinin başlığında, öteki düğmelerin solunda yalnız simge olarak durur (yazısı `title` / `aria-label`).
    Tıklaması `Placement` `header`'dır (`Migrations/Storefront/2026-12-16/AddStorefrontHeaderShortcuts.sql`).
    WhatsApp bağlantısı (`wa.me`, `*.whatsapp.com`) her yerde WhatsApp simgesiyle çıkar (widget `isWhatsApp`); ayrı WhatsApp
    ayarı / numarası yoktur, mağaza `link` yönlendirmesi olarak ekler.
  - `isPopup` (`order_tracking` ve `link`; varsayılan kapalı): sayfa yeni sekme yerine sitenin üstündeki pencerede (iframe,
    widget `openPage`) açılır; `link` kartı ve asistan metnindeki aynı adres de ayara uyar. Mağazanın kendi sayfaları
    `X-Frame-Options: SAMEORIGIN` gönderir: yalnız mağazanın sitesinde açılır, panelin önizlemesinde açılmaz. İframe'e izin
    vermeyen başka site pencerede boş kalır; pencerede "Yeni sekmede aç" hep durur. Takip sayfasına (hub) `X-Frame-Options`
    ya da `frame-ancestors` eklenmez, mağazaların sitesinde açılmaz olur.
  - Asistan `show_link` aracıyla sayfanın düğmesini gösterir (`link` kartı); adres modelden değil ayardan gelir. Sipariş / kargo
    durumu sorulunca sipariş takip düğmesi, firma düğmeyi listeden kaldırmış olsa da gösterilir.
- **Tıklama verileri** (`Migrations/Storefront/2026-12-13/AddStorefrontClicks.sql`, sonra `AddStorefrontPoweredByClicks.sql`, API'den önce çalıştırılır; `IStorefrontClickService`):
  widget sohbet düğmesine, balona, yönlendirmelere, ürün düğmelerine ve alttaki "Powered by" bağlantısına her tıklamayı `POST storefront-chat/click` ile bildirir
  (`dbo.StorefrontClicks`: `ClickType` `chat_open`, `product_details` / `product_cart` / `product_site`, `product_size` / `product_alert` / `product_try_on`, `powered_by` ya da yönlendirmenin
  türü, `Placement` `launcher` / `teaser` / `chat` / `assistant` / `product_card` / `product_sheet` / `footer` / `product_page` / `cart_added` / `product_teaser` / `cart_teaser` / `header`; `footer`'da yalnız
  "Powered by" bağlantısı durur). Yeni tür / yer tablodaki CHECK kısıtlarına da eklenir. Ürün düğmesinde
  `Target` ürünün sitedeki numarasıdır (`ExternalProductId`, ürün dizininde aranır; bulunamazsa boş); panel en çok tıklanan
  10 ürünü (`TopProducts`) bundan çıkarır. Panel `POST api/StorefrontWidgets/click-stats` `{days}` ile okur (kişi = ayrı `VisitorId`, gün Türkiye günü).
  - `VisitorId` tarayıcıda üretilen rastgele değerdir; tıklamaya ad, telefon, IP ya da sohbet oturumu yazılmaz.
  - Yönlendirmede istekte tür ve yazı yoktur, yalnız adres / hazır soru gelir; karşılığı ayardan bulunur, bulunamazsa tıklama atlanır.
    Yönlendirme türü + adresi (ya da sorusu) ile ayırt edilir: yazısı değişirse aynı satır, adresi değişirse yeni satır olur.
  - Sayfa değişince kendiliğinden açılan sohbet ve panelin önizlemesi sayılmaz. Widget'a yeni bir sohbeti açma,
    yönlendirme ya da ürün düğmesi eklenirse `trackClick` de çağrılır.
- **Mesai saatleri** (`Migrations/Storefront/2026-12-13/AddStorefrontWorkingHours.sql`): müşteri temsilcisi mesaisi, widget ayarı
  (`StorefrontWidgets.IsWorkingHoursEnabled` varsayılan 0, `WorkingHoursJson` açık günler `{day 1-7, openTime, closeTime}`
  Türkiye saati, `OutOfHoursMessage`; `save` isteğinde `WorkingHours` verilmezse kayıtlı değer korunur, hatalar
  `STOREFRONT_026`–`028`). Bütün kural ve metinler `StorefrontWorkingHours`'ta. İki yerde kullanılır: AI talimatı (saatler +
  şu an açık mı + sonraki mesai; asistan yalnız sorulunca ya da müşteri hizmetlerine yönlendirirken söyler) ve temsilcinin
  devraldığı (`IsAiPaused`) sohbete mesai dışında yazan ziyaretçiye giden otomatik mesaj. Widget penceresinde sürekli mesai
  yazısı gösterilmez ("şu an mesai dışı" sohbetin kapalı olduğunu düşündürüyor). Otomatik mesaj temsilci
  mesajıdır ama `SenderUserId` boştur, bir kapalı sürede bir kez gider (`StorefrontChatSessions.OutOfHoursNoticeDate`) ve
  `ApplyMessage` çağrılmaz: sohbet "Cevap Bekleyen"de kalmalıdır.
- **Görünme saatleri** (`Migrations/Storefront/2026-12-13/AddStorefrontVisibility.sql`): `StorefrontWidgets.VisibilityMode`
  `always` (varsayılan) / `within` (yalnız mesai saatlerinde) / `outside` (yalnız mesai dışında; kapalı günde bütün gün).
  Ayrı saat tablosu yoktur, `WorkingHoursJson` kullanılır ve `IsWorkingHoursEnabled` kapalıyken de geçerlidir
  (`StorefrontWorkingHours.GetVisibility`; `For`'dan bağımsız). Gün yoksa `STOREFRONT_029`, bilinmeyen değer `031`; `save`
  isteğinde verilmezse kayıtlı değer korunur. `config` cevabı `IsVisible` + `VisibilityChangesInSeconds` döner, widget
  düğmeyi sayfa yenilenmeden gösterir / gizler. Yalnız görünümdür: uçlar saat dışında da çalışır, sohbeti o sekmede açmış
  ziyaretçide ve panelin önizlemesinde düğme gizlenmez.
- **Test modu** (`Migrations/Storefront/2026-12-18/AddStorefrontTestMode.sql`, gömülü `StorefrontTestMode.Fields.sql`, kullanıcı
  isteği 2026-12-18): `StorefrontWidgets.IsTestMode` (varsayılan 0; `save`'de verilmezse korunur; Ayarlar → Genel). Açıkken
  sohbet sitede yayınlanmaz. **Görünürlüğün aksine uçlarda da uygulanır:** test bayrağı taşımayan istek (`StorefrontClientContext
  .IsTest`, adreste `test=1`; başlık değil, CORS ön isteği değişmesin) `ResolveWidgetAsync`'te `STOREFRONT_101` alır. `config`
  ona yalnız kısa "gösterme" cevabı döner (`IsVisible` false, `IsTestMode` true; ayar ve ürün okunmaz; önbellekte kalmış eski
  widget.js de düğmeyi çizmez). İstisna `site-order`: daha önce sohbet etmiş müşterinin siparişi sohbete bağlanmaya devam eder.
  Bayrağı widget gönderir: panelin önizlemesi (`data-preview`) ve sitede `?bgz_test=1` ile açılan tarayıcı (`TEST_PARAM`,
  tarayıcıda hatırlanır, `?bgz_test=0` siler). Panel origin'i bayrak sayılmaz (BGZHUB'ın kendi sitesi panelle aynı adrestedir).
  Test modundaki tıklamalar Tıklama Verileri'ne yazılmaz, sepet hatırlatma SMS'i gitmez (bağlantısı görünmeyen sohbete götürürdü;
  stok / fiyat haberi ve havale mesajları sürer); sohbetler ve siparişler gerçektir, Sohbetler'de görünür.
- **Raporlar** (`StorefrontReportsController`, `api/StorefrontReports`; menü `/storefront/reports`,
  `Migrations/Storefront/2026-12-16/AddStorefrontReportsMenu.sql` client yayınından sonra): `POST summary`
  `{startDate, endDate}` (Türkiye günü, varsayılan 30, en fazla 366 gün, `STOREFRONT_230`). `StorefrontReportService` dönemin
  mesajlarını (oturum, rol, zaman) tek sorguyla okur, sayıları bellekte çıkarır. Sohbet = dönemde ziyaretçinin yazdığı oturum;
  kimin çözdüğü: temsilci yazdıysa temsilci, yazmadı ama yetkili isteği açıksa bekliyor, yalnız asistan yazdıysa AI, hiç cevap
  yoksa cevapsız. Yanıt süresi ziyaretçinin cevapsız ilk mesajından ilk cevaba kadardır, cevabı yazanın sayısına girer
  (ortalama + medyan). Mesai dışı: sitenin `WorkingHoursJson`'u bildirim kapalı olsa da kullanılır, saat yoksa hafta içi
  09:00–18:00 (`StorefrontWorkingHours.ForReport`, yanıtta `IsDefaultSchedule`). Kazanç: asistan cevabı × dakika = kazanılan
  saat; aylık çalışma saatine göre eşdeğer çalışan, saatlik maliyet girildiyse TL. Varsayımlar şirket başına
  `dbo.StorefrontReportSettings`'tedir (`Migrations/Storefront/2026-12-16/AddStorefrontReportSettings.sql`, gömülü; kayıt
  yoksa 2 dk, 195 saat, maliyet yok): `GET settings`, `POST settings/save` (menü yetkisi ister, `STOREFRONT_231`–`233`).
  AI kredisi kazançtan düşülmez (müşteri ekranında maliyet gösterilmez). AI Sohbet'e açık: `storefront.get_report`,
  `list_report_sales_orders`, `get_report_settings`, `save_report_settings`.
  - **Sohbetten gelen satış** (yanıtta `sales`; `StorefrontAttributionService`, tablo `dbo.StorefrontAttributedOrders`,
    `Migrations/Storefront/2026-12-16/AddStorefrontAttributedOrders.sql`, gömülü). Pencere 30 gündür
    (`StorefrontAttributionCodes.WindowDays`): siparişten önceki son ziyaretçi mesajı 30 günü geçmemeli.
    - **Ciro ikiye ayrılır (kullanıcı kararı, 2026-12-17): direkt katkı** (`direct`) = sohbette verilen (`inChat`,
      `StorefrontOrders`, gönderildi) + ürünü sohbette sepete ekleyip siparişi sitede veren (`fromCart`, `HasCartProduct`);
      **dolaylı katkı** (`indirect`) = sohbette konuştuğu ürünü sepete eklemeden sitede alan. Sitedekiler kesin eşleşmedir
      (`MatchTypes.Certain`). **Olası** (`probable`) ciroya katılmaz.
    - **Sepette bekleyen** (`inCart`, kullanıcı isteği, 2026-12-17) = ürünü sohbette sepete ekleyip sipariş vermeyen; ciroya
      katılmaz. Sepetin son değiştiği güne göredir, tutarı kargo hariçtir. Kural Taslak Siparişler'le ortaktır
      (`StorefrontDraftCartQueries.GetDrafts`); ürünü sonradan sitede alınan sepet (`HasCartProduct`) burada sayılmaz,
      `fromCart`'tadır. Sitenin kendi sepetleri rapora girmez (Siparişler → Sitedeki Sepetler).
    - `HasCartProduct`'ı eşleştirme işi yazar (`StorefrontOrderTouchFinder`): siparişteki ürün siparişten önce sohbetin sepetinde
      (sohbette siparişe dönmemiş sepet) duruyorsa 1; bir kez görülünce geri alınmaz
      (`Migrations/Storefront/2026-12-17/AddStorefrontAttributedCart.sql`, gömülü; var olan kesin kayıtları sıraya yazar).
    - Özet ve `POST sales-orders` (dönemin siparişleri; gruplar `StorefrontReportSalesGroups`) aynı satırlardan çıkar
      (`StorefrontReportSalesReader`): kutudaki sayı açılan listeyle tutar. Yeni grup ikisine birlikte eklenir.
    - **Eşleşme kuralı (kullanıcı kararı, 2026-12-17):** siparişin telefonu ya da üyesi sohbettekiyle aynı **ve** siparişte
      sohbette geçen bir ürün varsa kesin (`product`); ürün tutmuyorsa olası (`phone`, `member`). Tarayıcının bildirdiği (`site`)
      her zaman kesindir. Sohbette geçen ürün: kartlardaki `productId` ya da sohbetteki sepet satırı, siparişten önce.
    - **Karşılaştırmayı arka plan işi yapar:** yeni sipariş `dbo.StorefrontOrderChecks`'e yazılır (`StorefrontOrderCheckQueue`;
      `Migrations/Storefront/2026-12-17/AddStorefrontOrderChecks.sql`, gömülü), `STOREFRONT_ORDER_MATCH` siparişi siteden okur
      (`IOrderTrackingOrderReader`), `StorefrontOrderMatchService` sohbeti `StorefrontOrderTouchFinder` ile bulur ve satırı siler.
      Ön siparişte (0) kalan ama onaylı ödemesi olan sipariş satıştır (`IsPaymentApproved`, durumu 1 yazılır).
      Okunamayan ya da ödemesi tamamlanmamış (0) siparişe 5 dk – 24 saat aralıklarla 6 kez yeniden bakılır. Telefonu / üyesi bilinen
      sohbeti olmayan sitenin siparişi okunmaz. Kesin eşleşme sonradan değişmez; olası eşleşme her bakışta yeniden kurulur.
    - Tutar siparişten okunan genel toplamdır (KDV ve kargo dahil); `CreatedDate` siparişin sitede verildiği andır (UTC).
    - Site: widget ziyaretçi yazınca, sohbetten sepet işlemi yapınca (`action`) ya da SMS'teki sepet bağlantısıyla
      (`bgz_cart`) gelince sohbet token'ını 30 gün `localStorage`'da tutar. Sohbetteki aynı siteye giden bağlantılara
      `bgz_chat` eklenir (token'ın SHA-256'sı = oturumun `TokenHash`'i; sohbeti açmaz, adresten silinmez): bağlantı başka
      tarayıcıda açılırsa kod orada saklanır, bildirim token yerine `chatCode` ile gelir. Sonraki sayfalarda `dataLayer`'daki
      satın alma olayını (GA4 `purchase`, Ticimax'in `purchase-UA4`'ü, gtag, UA `ecommerce.purchase`) 30 sn arar, bulunca
      `POST storefront-chat/site-order`
      (`AllowAnonymous`, publicKey + origin) bildirir. Oturum başına en çok 10 site siparişi; tutar tarayıcınındır,
      doğrulanana kadar `IsAmountConfirmed = false`.
    - ⚠️ Ticimax'in ödeme sayfası (`/checkout?step=…`) widget'ı yüklemez: orada tarayıcı yolu çalışmaz, satışı eşleşme kuralı bulur.
    - Ticimax `order` / `order-created` bildirimi (`TicimaxStorefrontAttributionWebhookHandler`, `IExtensionWebhookHandler`)
      kaydın durumunu yazar, iç numarayı `SiparisNo`'ya çevirir; yalnız `order-created` yeni siparişi sıraya yazar. Bildirimde
      telefon / ürün yoktur, `Tutar` **KDV hariçtir** (yazılmaz), yeni siparişte durum hep 0'dır (yazılmaz) ve bildirim **eski
      siparişler için de gelir**: karar okunan siparişin tarihine göredir. Pazaryeri siparişi (`TY-…`, `HB-…`) atlanır. Sonra
      tarayıcı bildirirse kayıt `site`'a döner. ikas (`IkasStorefrontAttributionWebhookHandler`) tutarı KDV dahil verir; durumu
      Ticimax ölçeğine çevrilir. Shopify'ın bildirimi bağlı değildir (yalnız tarayıcı yolu).
    - Durumu 0 / 8 / 9 / 10 / 12 / 13 / 14 (ön sipariş, iptal, iade, silindi, iade ulaştı, iade ödendi, teslim öncesi iptal) olan
      sayılmaz (`ExcludedTicimaxStatuses`, yanıtta `cancelled`). Sohbette verilen sipariş iki kez sayılmaz.
- **Sohbet başına harcama sınırı** (`Migrations/Storefront/2026-12-13/AddStorefrontMaxAiCostPerChat.sql`): widget ayarı
  `StorefrontWidgets.MaxAiCostPerChat` (TL; boş = sınırsız, 0,01–10.000, yoksa `STOREFRONT_030`). Her AI cevabından önce
  oturumun harcaması `AiRequestLogs`'tan okunur (`IAiRequestLogService.GetRecordLocalCostAsync`); sınır dolduysa AI
  çağrılmaz, hazır metin gider, sepet / sipariş kartları çalışmayı sürdürür. Başlamış cevap kesilmez (son cevap sınırı biraz
  aşabilir). Fiyatı tanımlı olmayan modelin isteği harcama sayılmaz, sınır o modelde işlemez.
- **Kritik stok** (`Migrations/Storefront/2026-12-13/AddStorefrontCriticalStock.sql`): `StorefrontWidgets.CriticalStock`
  (0-1000, varsayılan 0, yoksa `STOREFRONT_039`; `save` isteğinde verilmezse kayıtlı değer korunur). Satılabilir stok =
  sitedeki stok - kritik stok, varyant başına. Tek yerde düşülür: `IStorefrontProductService.GetProductAsync` ürünü
  düşülmüş stokla döndürür; kart, sepet ve sipariş onayı ayrıca hesap yapmaz. Aramada stok bilgisi dizindeki
  `StorefrontCatalogProducts.MaxVariantStock`'tan gelir (`StorefrontCatalogMapper.InStock`; senkrona kadar boş, o sürede
  `TotalStock`). Paneldeki Ürünler ekranı sitedeki gerçek stoğu gösterir.
- **Ürün dizini** (`Migrations/Storefront/2026-12-12/AddStorefrontCatalogAndKnowledge.sql`): Ticimax ürün servisinde ada göre
  arama yoktur; ürünler `StorefrontCatalogProducts`'a yazılır, sohbet `SearchText` (küçük harf, Türkçe karaktersiz:
  `StorefrontSearchText`) üzerinden arar. Fiyat / stok dizinden gösterilmez, kart açılırken canlı okunur. Senkron:
  `STOREFRONT_CATALOG_SYNC` işi (`StorefrontCatalogSyncJob`, varsayılan açık, 120 sn'de bir sıraya bakar; eklenti başına tam
  tarama `IntervalMinutes` = 360 dk'da bir, `MaxPages` × 100 ürün; son 7 günde ürün bildirimi gelen sitede yalnız gece,
  `NightlyScanHour` = 3, Türkiye saati: `StorefrontCatalogSchedule`). Hedefler aktif widget'ı olan şirketlerin açık eklentileri;
  durum `StorefrontCatalogSyncStates` (`LastRunDate` boş = sırada). Tarama sona ulaşırsa görülmeyen ürünler pasife alınır,
  hata olursa alınmaz (Ticimax hatası `AppException` fırlatır, boş liste dönmez). Platform uyarlayıcısı
  `IStorefrontCatalogProvider` (`TicimaxStorefrontCatalogProvider`; fiyat = indirimli varsa o, KDV hariçse KDV eklenir).
  Taramanın bittiğini uyarlayıcı söyler (`StorefrontCatalogPage.HasNext`); "sayfada az ürün var, son sayfadır" denmez:
  ikas silinmiş ürünleri ayıkladığı için ara sayfa da eksik olabilir, erken biten tarama kalan ürünleri pasife alır.
  Arama metnindeki ürün linki ya da ürün numarası (`#17719 var mı`, "ürün no 17719") ürünü doğrudan bulur
  (`StorefrontProductReference`); "sipariş no …" ve tek başına kısa sayı (beden) ürün numarası sayılmaz.
  - **Ürün bildirimi (webhook):** `ticimax/webhook/product/…` bildirimi `TicimaxStorefrontProductWebhookHandler`'a gelir. Yalnız
    hangi ürünün değiştiği okunur (`UrunKartiID` → `StokKodu` → `Barkod` → `ID`; `UrunID` varyasyon numarası olabildiği için
    okunmaz), ürün siteden alınıp dizine yazılır ve yeni görselleri taramaya girer (`IStorefrontCatalogUpdateService`). Sitede
    bulunmayan ürün pasife alınır; dizinde de yoksa yeni eklenmiş olabilir (bildirim, ürün okunabilir olmadan gelebilir),
    2 ve 4 dk sonra yeniden denenir. Ticimax'in ürün bildirimi gövdesi belgelenmemiştir; ilk gerçek örnek (2026-12-14) form
    olarak gelen bir varyasyon listesidir: `data=[{"ID","UrunKartiID","StokAdedi","SatisFiyati","IndirimliFiyati",…,"Aktif"}]`
    (`ID` varyasyon, `UrunKartiID` ürün numarası; stok kodu ve barkod yok). Listedeki her ürün bir kez sıraya girer; tanınmayan
    gövde "alan yok" (2) olarak kaydedilir.
  - Sıra bellektedir (`StorefrontProductNoticeQueue`, tüketici `StorefrontProductNoticeWorker`): aynı ürün bir kez, ~10 sn
    gecikmeyle işlenir, hata 3 kez denenir. Bir sitede 300'den çok ürün birikirse tek tek okunmaz, tam tarama istenir (en çok
    saatte bir). API kapanınca kaybolan bildirimi gece taraması tamamlar; bu yüzden tam tarama kaldırılmaz. ikas bildirim
    gönderebilir (adres API'den kaydedilir, bkz. 5.6 "Eklenti bildirimleri") ama Web Sitesi AI Asistanı onu henüz dinlemez,
    aralıklı taranır; `IkasStorefrontCatalogProvider` ürün okuyucusunu (`IStorefrontProductLookupProvider`) Akıllı Uyarılar için
    zaten uygular. Bildirim gönderen yeni platform = `IStorefrontProductLookupProvider` + işleyen.
- **Gelince haber ver** (`Migrations/Storefront/2026-12-13/AddStorefrontStockAlerts.sql`, API'den önce; `Services/StockAlert`):
  stokta olmayan varyant yeniden satışa girince ziyaretçiye haber gider. Ayar widget'tadır (`IsStockAlertEnabled`, varsayılan
  kapalı). Asistan `show_stock_alert` aracıyla `stock_alert` kartını gösterir, isteği kaydedemez; kayıt karttaki düğmeyledir
  (`create_stock_alert`, sipariş alınmayan platformda da çalışır). Numara oturumdandır, yoksa karttan istenir; numara / adres başına
  en fazla 10 bekleyiş, 90 gün.
  - **Haber SMS ya da e-postayla gider, SMS zorunlu değildir (kullanıcı isteği, 2026-12-22):** yol `ProductAlertChannel`'dır
    (`StorefrontProductAlertChannels`: `sms` varsayılan, `email`, `both` = ziyaretçi kartta seçer; geçersiz `STOREFRONT_278`).
    SMS terminali (`StockAlertSmsCompanyExtensionId`, NetGSM / Telsam, `STOREFRONT_074`) yalnız SMS yolu açıkken istenir. Kayıtta
    `Phone` ya da `Email`'den biri doludur (`CK_*_Contact`, `Migrations/Storefront/2026-12-22/AddStorefrontProductAlertEmail.sql`,
    API açılırken kurar). Yolu çalışma anında `StorefrontProductAlertRules.Channel` verir (terminal yoksa SMS'siz); yol değişse de
    bekleyen telefonlu kayıt SMS'le, adresli kayıt e-postayla gider, terminal kapanınca telefonlu kayıt bekletilir.
  - **E-posta platformun varsayılan mail hesabından gider (`IMailSettingService.SendFromDefaultAsync`), gönderen adı sitenin adıdır;
    BGZHUB adı ve bağlantısı yazılmaz.** Metin ve HTML `StorefrontProductAlertMessage`'dadır (ürün görseli, adı, "Ürüne git").
    Adres loga yazılmaz; panelde tam, sohbette maskeli (`maskedEmail`) görünür. Sosyal Medya AI Asistanı da aynı yolu kullanır
    (adresi mesajla sorar).
  - **Haberi ürün bildirimi (webhook) gönderir:** `StorefrontProductNoticeWorker` ürünü dizine yazınca
    `IStorefrontStockAlertSender.SendForProductAsync`'i hemen çağırır (bildirimden ~15 sn sonra). **Saat sınırı ve zamanlanmış işi
    yoktur** (kullanıcı kararı, 2026-12-14; `STOREFRONT_STOCK_ALERT` kaldırıldı, `RemoveStorefrontStockAlertJob.sql`). Aynı
    tüketici dakikada bir `SendDueAsync` ile bildirim göndermeyen sitelerin (dizini tarama günceller) ve hata alan SMS'lerin
    haberini tamamlar.
  - Sitede 1 adet olması yeter: kritik stok yalnız sohbetteki satışı sınırlar, SMS siteye götürür (`GetSiteProductAsync`).
  - Ürün sayfasındaki düğmeden de başlar (bkz. "Ürün sayfasındaki düğme"): `create_stock_alert` + `IsProductPage` kayıt açmaz,
    tükenen seçeneklerin kartını gösterir.
  - Kayıt gönderimden önce koşullu güncellemeyle üstlenilir (`Waiting` → `Sending`, `StorefrontProductAlertDispatcher`):
    bildirim ve iş aynı anda çalışsa da SMS / e-posta bir kez gider.
  - Durum gönderimden önce `Sending` yazılır; yarıda kalan gönderim tekrarlanmaz. Hata 10 dk arayla 3 kez denenir. SMS'te
    sağlayıcı kodu açıkça verilir: terminaller `santral` kategorisindedir, kodsuz `SendSmsAsync` onları bulmaz.
  - Süre, numara sınırı ve gönderim sırası fiyat haberiyle ortaktır (`Services/ProductAlert`: `StorefrontProductAlertRules`,
    `StorefrontProductAlertDispatcher`); yeni bir "haber ver" türü de bunları kullanır.
- **Fiyatı düşünce haber ver** (`Migrations/Storefront/2026-12-13/AddStorefrontPriceAlerts.sql`, API'den önce;
  `Services/PriceAlert`): satıştaki ürünün fiyatı düşünce ziyaretçiye haber gider. Ayar `IsPriceAlertEnabled` (varsayılan
  kapalı); yol (`ProductAlertChannel`) ve terminal gelince haberle ortaktır. Araç `show_price_alert`, kart `price_alert`, kayıt `create_price_alert`.
  - Taban, kayıt anında satıştaki bütün seçeneklerin en düşük fiyatıdır; haber, satın alınabilen en düşük fiyat tabandan en az
    `MinDropPercent` (iş ayarı, %1) aşağı inince bir kez gider. Böylece stoğa dönen ucuz beden indirim sayılmaz. Eski fiyat
    SMS'e / e-postaya yazılmaz. İş `STOREFRONT_PRICE_ALERT`; dizin ürün bildirimiyle ya da taramayla güncellenince çalışır, ayrı webhook yoktur.
- **Havale takibi** (`Migrations/Storefront/2026-12-13/AddStorefrontTransferFollowUps.sql`, API'den önce;
  `Services/TransferFollowUp`): sohbetten havaleyle verilen siparişin ödemesi sitede onaylanınca sohbete (her saat) ve
  `IsTransferSmsEnabled` ise SMS'e "ödemeniz alındı" yazılır. Ayar `IsTransferFollowUpEnabled` (varsayılan kapalı); yalnız ayar
  açıldıktan sonraki siparişler izlenir. Sohbette havale / EFT sunulmuyorsa açılamaz (`STOREFRONT_198`).
  - Bildirim (`payment`, `transfer-notice`) yalnız "siteye şimdi bak" demektir; gövdesi belgelenmemiştir, karar her zaman siteden
    okunan siparişe göredir (`IStorefrontOrderGateway.GetOrderStateAsync`). Bildirim gelmese de `STOREFRONT_TRANSFER_FOLLOW_UP`
    işi saatte bir, 3 günden sonra 6 saatte bir bakar; 14 gün sonra kapatır. İptal / iade kaydı kapatır.
  - Hatırlatma bir kez, `TransferReminderHours` (1-168, varsayılan 24) sonra ve 09-21 arasında gider; site havale bildirimi
    aldıysa ya da mağaza siparişi hazırlamaya başladıysa gitmez.
  - Mesajlar temsilci bekleyen ya da arşivdeki sohbetin paneldeki sırasını değiştirmez (`updatesSummary`).
- **Yarım kalan sepet hatırlatması** (`Migrations/Storefront/2026-12-14/AddStorefrontCartReminders.sql`, API açılırken kendisi
  kurar; `Services/CartReminder`, `dbo.StorefrontCartReminders`): siparişe dönmeyen sepet için bir kez SMS gider. Ayar
  `IsCartReminderEnabled` (varsayılan kapalı), `CartReminderHours` (1-72, varsayılan 3), terminal haber SMS'leriyle ortaktır.
  - **SMS yalnız ticari ileti izni verene gider.** Ayar açıkken telefon istenen formlar izin kutusu gösterir (config / form kartı
    `AsksAdvertSms`; kutu işaretsiz gelir, form izinsiz de gönderilir). İzin oturumda o telefonla saklanır (`AdvertSmsPhone`,
    `AdvertSmsConsentDate`); telefon değişirse geçmez. Siteye açılan yeni üyeye de bu izin yazılır. Ziyaretçi sepet kartından geri
    alır (`stop_cart_reminders`). İYS kaydı mağazanındır.
  - **İzni sormayı mağaza kapatabilir** (`StorefrontWidget.IsAdvertSmsConsentAsked`, varsayılan açık; kullanıcı kararı, 2026-12-18;
    `Migrations/Storefront/2026-12-18/AddStorefrontAdvertSmsConsentAsked.sql`, gömülü; `StorefrontAdvertSmsConsent.IsAsked`). Kapalıyken
    kutu hiçbir formda çıkmaz, yeni izin toplanmaz; hatırlatma yalnız önceden izin vermiş müşteriye gider. İzinsiz gönderme seçeneği yoktur.
  - İş `STOREFRONT_CART_REMINDER` (5 dk, ayar `StartHour` / `EndHour`, 09-21): ziyaretçi sitedeyse, sohbeti temsilci devraldıysa,
    numara engelliyse, aynı telefona 7 gün içinde hatırlatma gittiyse ya da o telefonla (sohbetten / siteden) sipariş verildiyse
    gitmez. Stok göndermeden hemen önce siteden okunur; okunamazsa kayıt açılmaz, sonraki turda denenir.
  - Bağlantı `{site}/?bgz_cart=<kod>` 7 gün geçerlidir, yalnız özeti saklanır, SMS Raporu'nda kapalı görünür. Widget kodu adresten
    siler ve `POST storefront-chat/resume-cart` ister: aynı tarayıcıda aynı sohbet açılır; başka cihazda yalnız ürünler yeni sohbetin
    sepetine gelir, ad / telefon / adres gelmez (bağlantı başkasına iletilebilir).
  - Durumu Taslak Siparişler gösterir (`Reminder`): gitti, geri döndü, gönderilemedi / gönderilmedi ve nedeni.
- **Sayfaya göre balon** (`Migrations/Storefront/2026-12-14/AddStorefrontPageTeasers.sql`, API açılırken kendisi kurar;
  `StorefrontPageTeasers`, `StorefrontWidgets.PageTeasersJson`): ziyaretçi ürün sayfasında (`product`, varsayılan 15 sn) ya da
  sitenin sepetinde (`cart`, 30 sn) bir süre kalınca balon kendiliğinden çıkar. İkisi de varsayılan kapalıdır.
  - **Sayfanın türüne widget bakar** (`CART_PAGES`, `PRODUCT_PAGES`; yeni platform oraya eklenir). Ticimax'ta sepet `/Sepetim` ya da
    `/checkout`'un ilk adımıdır; adres / ödeme adımında ve sepet boşken balon çıkmaz. Ürün sayfası Ticimax'ta sayfanın
    değişkeninden, diğer sitelerde `og:type` / JSON-LD `Product` bilgisinden anlaşılır.
  - Beden önerilebilen üründe (`page-tools` → `size`) "Bedeninizi bulalım mı?" yazar ve Bedenimi Bul'u başlatır; diğerlerinde sohbeti açar. Sohbeti açan
    balonun yazısı ziyaretçinin ilk mesajıyla (`message` → `pageTeaser`, yalnız sayfa adı gelir) asistanın mesajı olarak
    kaydedilir; "evet" gibi cevabın neye verildiği böyle bilinir. Yazı istekten alınmaz, ayardan bulunur.
  - Her balon ziyarette (sekmede) bir kez çıkar, o sayfada karşılama balonunun yerine geçer; sohbet açılınca ya da balon
    kapatılınca o ziyarette hiçbiri çıkmaz. Tıklaması `product_teaser` / `cart_teaser` olarak sayılır.
- **Birlikte alınan ürünler** (`Migrations/Storefront/2026-12-14/AddStorefrontProductPairs.sql`, API açılırken kendisi kurar;
  `Services/ProductPair`, `dbo.StorefrontProductPairs`): sepete ürün eklenince kartın altında en çok 3 ürün önerilir
  (`StorefrontCartAddedCard.Suggestions`). Ayar `IsProductPairingEnabled` (varsayılan kapalı), yalnız sohbetten sipariş alınan sitede.
  - Çiftler sitenin kendi siparişlerinden çıkar: `STOREFRONT_PRODUCT_PAIRS` (yarım saatte bir bakar) her siteyi haftada bir okur,
    son 90 gün ve en çok 3000 sipariş; iptal edilenler ve 12'den çok ürünlü siparişler sayılmaz, ürün başına 15 eş saklanır.
    Müşteri bilgisi okunmaz ve saklanmaz. Yeni platform `IStorefrontOrderHistoryReader` ile eklenir.
  - Öneri en az 2 ortak sipariş ister; başka kategoriden olan önce gelir. Ürünün kendi satışı azsa kategorisiyle alınanlara
    bakılır. Sepetteki ve tükenen ürün önerilmez; fiyat ve stok siteden canlı okunur (en çok 3 sn beklenir, yetişmezse kart
    önerisiz döner; öneri sepete eklemeyi hiçbir durumda engellemez).
  - Öneriden tıklama `Placement` `cart_added` olarak sayılır. Asistan kartta hangi ürünlerin önerildiğini görür.
- **Kombin ürünler** (`Migrations/Storefront/2026-12-17/AddStorefrontCombinations.sql`, API açılırken kendisi kurar;
  `Services/Combination`): mağazanın sitesinde tanımladığı kombinler önerilir, kombini asistan kurmaz. Ayar `IsCombinationEnabled`
  (varsayılan kapalı), yalnız kombini okunabilen sitede (Ticimax, `UrunServis.SelectKombinUrun`); sohbetten sipariş alınması
  gerekmez. Yeni platform `IStorefrontCombinationReader` ile eklenir.
  - İki yerde kullanılır: asistanın `get_combination_products` aracı ("bununla ne giyilir?") ve sepete ekleme kartı
    (`StorefrontCartAddedCard.IsCombination`, başlık "Kombini tamamlayın"). Kartta kombin birlikte alınanların yerine geçer, ikisi
    karışmaz; kombini olmayan üründe birlikte alınanlara bakılır.
  - Kombin saklanmaz, siteden okunur (tanım 10 dk önbellekte, fiyat ve stok canlı). Tanım iki yönlü okunur: ürün kombinin sahibi
    de (`KombinUrunKartiId`) parçası da (`UrunKartiId`) olabilir.
  - `SaveTamamlayiciUrun` kombin için kullanılmaz: Ticimax'te tamamlayıcı ürün sepete kendiliğinden eklenen zorunlu üründür.
- **Kurala bağlı indirim kuponu** (`Migrations/Storefront/2026-12-14/AddStorefrontCoupons.sql`, API açılırken kendisi kurar;
  `Services/Coupon`, `dbo.StorefrontCouponOffers`): asistan, mağazanın kendi sitesinde açtığı kuponu verir; kupon burada açılmaz.
  Ayar `IsCouponEnabled` (varsayılan kapalı), yalnız sohbetten sipariş alınan ve kuponu okunabilen sitede (Ticimax). Yeni platform
  `IStorefrontCouponReader` ile eklenir.
  - **Kime verileceğine sunucu karar verir, model değil.** Sepet kuralı (`CouponMinCartTotal`): sepeti gösteren her işlemden sonra
    tutara bakılır, kart kendiliğinden eklenir. Kararsız ziyaretçi (`IsCouponForUndecided`): `offer_coupon` aracı ancak ziyaretçi
    3 mesaj yazıp ürün gördüyse tanımlanır. Kod ve indirim modele araç çıktısıyla verilir. Aynı kupon sohbet başına bir kez verilir.
  - Kupon verilirken siteden okunur (5 dk önbellek): kapalı, süresi dolmuş, hakkı bitmiş kupon verilmez. Site indirimin yüzde mi tutar
    mı olduğunu yazmıyorsa türünü firma seçer; tahmin edilmez. Kuponun ürün / kategori sınırı siteden okunamaz.
  - Sohbet siparişinde indirim özette kendiliğinden düşülür (`GetDiscountAsync`): kupon özette ve onayda canlı okunur, geçersizse ya da
    okunamazsa indirimsiz özet nedeniyle (`CouponNote`) döner. Müşteri başına bir siparişte kullanılır; tutar kuponu sepetten küçük
    olmalıdır. Siteye `IndirimTutari` + `HediyeCeki` + sipariş notuyla yazılır; `SetHediyeCekiKullanildi` çağrılmaz (çok kullanımlık
    kuponu kapatabilir).
- **Sipariş durumu** (`Migrations/Storefront/2026-12-13/AddStorefrontOrderStatus.sql`, API'den önce; `Services/OrderStatus`):
  siparişini soran ziyaretçi telefonunu SMS koduyla doğrular, yalnız o numaranın siparişleri gösterilir. Ayar widget'tadır
  (`IsOrderStatusEnabled`, varsayılan kapalı; açıkken `OrderStatusSmsCompanyExtensionId` zorunlu, `STOREFRONT_075`). Kapalıyken
  araç modele verilmez, asistan sipariş takip düğmesine yönlendirir. Sipariş alınmayan platformda (ikas) da çalışır.
  - Asistan `show_order_status` aracını çağırır, SMS gönderemez: telefon doğrulanmadıysa `order_lookup` kartı gelir; kod
    karttaki düğmeyle istenir (`request_order_code`, `resend_order_code`), `order_code` kartına girilir (`verify_order_code`),
    sonuç `order_status` kartıdır. Doğrulama siparişteki telefon doğrulamasıyla ortaktır (`IStorefrontPhoneVerificationService`,
    oturumun `VerifiedPhone`'u); SMS sağlayıcısının kodu açıkça verilir.
  - **Doğrulama yöntemi (2026-12-22):** `StorefrontWidgets.OrderStatusVerifyMethod` (`sms` varsayılan: önceki davranış, `phone`,
    `both`; `Migrations/Storefront/2026-12-22/AddStorefrontOrderVerifyMethod.sql`). Kural `StorefrontOrderVerifyRules`'tadır: SMS
    yalnız ayar izin verir ve terminal seçiliyse, telefon ayar izin veriyorsa kullanılır; `order_lookup` kartı `VerifyMethod`'u
    taşır, `widget.js` ona göre SMS ya da numara + telefon formunu (ikisinde geçiş bağlantısı) çizer. Yalnız telefonla doğrulamada
    terminal gerekmez (`STOREFRONT_275` geçersiz değer, `STOREFRONT_276` kapalı yöntem).
  - **Telefonla eşleşme (`verify_order_phone`) SMS doğrulaması değildir:** oturuma `OrderMatchPhone` / `OrderMatchDate` yazılır,
    `VerifiedPhone`'a yazılmaz. Eşleşen telefonla yalnız numarası yazılan ya da sohbette gösterilen sipariş okunur, üyenin öteki
    siparişleri listelenmez (`isPhoneProven: false`); iptal / iade eşleşmeden sonra 30 dk içinde yapılır. Sınır: sipariş başına
    5 yanlışta 15 dk, IP başına saatte 20 (`IMemoryCache`, `STOREFRONT_277`) ve sohbetin 3 "bulunamadı" hakkı.
  - Sipariş, Sipariş Takip & İade'nin okuyucusuyla siteden canlı okunur (`IOrderTrackingOrderReader`). Ticimax'te numaradan üye
    bulunur ve üyenin siparişleri okunur (`ReadByCustomerAsync`); üye siparişlerinde olmayan sipariş numarası yalnız teslimat
    telefonu doğrulanan numaraysa gösterilir. Telefonla üye aranamayan platformda (ikas, Shopify) sipariş numarası zorunludur.
  - Sohbette gösterilen sipariş hatırlanır (`StorefrontShownOrderReader`, son `order_status` kartından okunur): numara verilmezse
    ve üyenin siparişi yoksa o numaralar aynı telefon kuralıyla yeniden okunur, ziyaretçiden numara yeniden istenmez. Son 10 mesajda
    gösterilen kart değişmediyse yinelenmez (araç sonucu `card_already_shown`); iptal ve iade isteğinde kart her zaman gösterilir.
  - Sipariş bulunamadıysa Sipariş Takip düğmesini sunucu ekler (`tracking_button_shown`), modelin `show_link` çağırması beklenmez.
  - Sipariş karttaki formla bulununca (`request_order_code`, `verify_order_code`) bekleyen soruyu asistan cevaplar
    (`ReplyToFoundOrderAsync`: sonuç, modele aracı kendisi çağırmış gibi verilir; kart ve cevap tek mesajdır). Yalnız durum sorusunda
    çalışır, iptal ve iadede kartın metni kalır. Temsilci devraldıysa, kredi yoksa, model 15 sn'de cevap veremezse ya da ziyaretçi
    sayfayı kapatırsa kart hazır metniyle ("Siparişinizin durumu:") yine kaydedilir; kullanılan kod ikinci kez girilemez.
  - Başkasına ait siparişle var olmayan sipariş aynı cevabı alır ("bulamadım"). Karta ve modele ad, adres, telefon ve tutar girmez.
  - SMS sınırı: sohbette 3 kod; ayrıca saatte aynı numaraya 5, aynı IP'den 20 (`STOREFRONT_160`).
  - **Kargo hareketleri** (`StorefrontCargoTrackReader`, kartta `CargoTrack`): kargodaki / teslim edilmiş siparişte takip numarası
    varsa ve sitedeki kargo firması Kargo Eşleme'de hareket sorgusu olan kargoya eşlendiyse hareketler kargo firmasından okunur
    (`IOrderCargoTrackingService` → `ICargoSenderService.FindShipmentMovementsAsync`; bugün yalnız DHL). Kart en yeni hareketi
    üstte gösterir; modele ilk üçü (`cargo_movements`) gider. Teslim alan kişi ve firmanın açıklaması karta girmez. Firma 10 sn'de
    cevap vermezse ya da hata verirse kart "şu an alınamıyor" der, sipariş durumu beklemez. Siparişler sırayla sorulur (eşleme
    okuması isteğin veritabanı bağlamını, kargo isteği log bağlamını paylaşır; `Task.WhenAll` yapılmaz); biri başarısız olunca
    kalanlar sorulmadan "alınamıyor" olur. Yeni kargo firmasının hareket sorgusu
    `CargoSenderService`'e eklenince sohbet onu da kendiliğinden gösterir.
  - **Kargo Eşleme site düzeyinde ve ortaktır:** (site, sitedeki kargo kodu — Ticimax `KargoFirmaID`) başına tek kayıt,
    `dbo.OrderSmsCargoMappings`; ekranı E-Ticaret SMS → Ayarlar → Kargo Eşleme. Başka uygulama onu `ISiteCargoMappingReader`
    (Extension.Application, uygulaması OrderSms.Persistance) ile okur; ikinci eşleme tablosu açılmaz. Siparişteki kod
    `OrderTrackingProviderOrder.CargoCompanyCode`'dur (Ticimax okuyucusu doldurur, ikas'ta yok).
  - DHL'de sitenin yazdığı numaranın gönderi numarası mı referans mı olduğu belli değildir: `FindShipmentMovementsAsync` önce
    referansla (`trackshipment`), sonra gönderi numarasıyla (`trackshipmentByShipmentId`) sorar, hareket yoksa son durumu
    (`getshipmentstatus…`) tek hareket olarak döner. İade kargosunun takibi (`GetShipmentMovementsAsync`, referansla) değişmedi.
  - **Bulunamayan sipariş için 3 hak** (`StorefrontChatSessions.OrderLookupFailCount`,
    `Migrations/Storefront/2026-12-15/AddStorefrontOrderLookupFailCount.sql`, gömülü, `AppSchemaInstaller`): doğrulanan telefonla
    yapılan her "bulunamadı" araması sayılır (karttaki form da asistanın aracı da). Üçüncüsünde ve sonrasında sohbette sipariş
    aranmaz, kod gönderilmez; sonuç `attempts_exceeded`, kart Sipariş Takip sayfasının düğmesidir, sayfa yoksa yetkiliye
    bildirme kartı. İkisi de yoksa sınır uygulanmaz.
- **Sipariş iptali** (`Migrations/Storefront/2026-12-14/AddStorefrontOrderCancel.sql`, gömülü, `AppSchemaInstaller` API açılırken
  kurar; `Services/OrderStatus/StorefrontOrderCancelService`): telefonunu doğrulayan ziyaretçi siparişini `order_status` kartından
  iptal eder. Sipariş durumunun alt ayarıdır, onun SMS terminalini kullanır; `IsOrderCancelEnabled` varsayılan kapalıdır. Ticimax,
  ikas ve Shopify'da çalışır (`IStorefrontOrderCancelGateway`). Sitedeki her sipariş içindir; sohbetten sipariş almanın
  (`IsOrderEnabled`) açık olması gerekmez.
  - **Model iptal edemez, aracı yoktur.** `show_order_status` `is_cancel` ile yalnız kartın yazısını değiştirir; iptal karttaki düğme
    + onaydır (`cancel_order`, `cancelMode`'u dolu siparişte görünür).
  - **Hangi durumdaki siparişin iptal edilebileceğini firma seçer** (`StorefrontWidgets.OrderCancelStatusCodes`, virgülle ayrılmış
    kodlar; null: sitenin önerilen durumları; `Migrations/Storefront/2026-12-17/AddStorefrontOrderCancelStatuses.sql`, gömülü, eski
    `OrderCancelLimit` seçimini taşır). Seçilebilen durumlar ağ geçidinin `CancelStatuses`'undadır (kod, ad, önerilen mi, not),
    kural `StorefrontCancelStatusRules`'ta; serviste durum koduna göre `if` yazılmaz. İptal açıkken boş seçim `STOREFRONT_251`,
    listede olmayan kod `STOREFRONT_080`. Site değişince seçim o sitenin önerilenine döner.
    - Panelde durumun sitedeki adı da yazar (`GET StorefrontWidgets/order-cancel-status-names`, siteden canlı; Ticimax'te ad
      değiştirilebilir: kod 0 "Ön sipariş" Esra'da "Siparişiniz Alındı"dır).
    - Seçilen durum hem kartta (düğme çıkmaz) hem iptal anında siteden yeniden okunan siparişte denetlenir
      (`StorefrontGatewayCancelRequest.Restrict`). Takip numarası yazılmış sipariş ve pazaryeri siparişi hiçbir durumda iptal edilmez.
  - `OrderCancelMode`: `cancel` siparişi sitede hemen iptal eder (stok sitenin kuralıyla döner). `request` siparişi iptal etmez:
    Ticimax'te "İptal Talebi" durumuna alır; o durumu olmayan sitede (`HasCancelRequestStatus` false: ikas, Shopify) siteye hiçbir şey
    yazılmaz, talep kaydedilir ve mağazaya bildirilir, aynı siparişe ikinci talep açılmaz (`RequestedOrders`).
  - Hemen iptal açılırken bağlantının sipariş yazma izni denetlenir (`EnsureCancelReadyAsync`: `STOREFRONT_252` izin yok, `253` site
    cevap vermiyor). İzin sonradan kalkarsa öteki ayarlar yine kaydedilir.
  - ikas: `cancelOrderLine` ile iptal edilmemiş satırların hepsi iptal edilir; ikas'ın START planında yalnız uygulamanın kendi satış
    kanalındaki siparişler düzenlenebilir. Shopify: `orderCancel` (para iadesi yok, stok geri eklenir, müşteriye Shopify maili gitmez)
    sıraya alınır; ~10 sn'de bitmezse müşteriye "talebiniz iletildi" yazılır. **İkisi de gerçek mağazada denenmedi.**
  - Her iptalde sunucu yeniden denetler: numara son 30 dakikada doğrulanmış olmalıdır (`PhoneVerifiedDate`; değilse yeni kod
    gönderilir), sipariş o numaranın olmalıdır, durumu siteden yeniden okunur. Karttaki bilgiye güvenilmez.
  - Para iadesi yapılmaz, ziyaretçiye mağazanın yapacağı yazılır. Mağazaya `SF_ORDER_CANCELLED` bildirimi gider; ödenmiş ya da başka
    programa (ERP) aktarılmış sipariş bildirimde belirtilir. İptal Nebim'e ya da kargoya yazılmaz.
  - **Her iptal ve iptal talebi `StorefrontOrderCancellations`'a yazılır** (`StorefrontOrderCancellationRecorder`;
    `Migrations/Storefront/2026-12-14/AddStorefrontOrderCancellations.sql`, gömülü, `AppSchemaInstaller`): sipariş sohbetten
    verilmemiş olabileceği için tutarı, ürünleri ve ödemesi iptal anındaki hâliyle saklanır. Kayıt yazılamazsa müşteriye hata
    dönmez (sipariş sitede iptal edilmiştir). Mağazanın talebe verdiği sonuç siteden okunmaz, talep "iptal talebi" olarak kalır.
  - Panel: `StorefrontOrderCancellationsController` (`POST list`; `IStorefrontOrderCancellationPanelService`), client
    `/storefront/orders?view=cancelled`. Siparişler listesinde de iptal edilen sohbet siparişi `CancelStatus` ile işaretlenir
    (sipariş numarasından). Tablodan önceki iptallerin kaydı yoktur.
- **Sohbetten iade / değişim talebi** (`Migrations/Storefront/2026-12-14/AddStorefrontOrderReturn.sql`, gömülü,
  `AppSchemaInstaller` API açılırken kurar; `Services/OrderStatus/StorefrontReturnService`): telefonunu doğrulayan ziyaretçi
  siparişinin ürünlerini, nedenini ve fotoğrafını sohbetteki `return_form` kartında seçer, talep Sipariş Takip & İade'de açılır.
  Sipariş durumunun alt ayarıdır; `IsOrderReturnEnabled` varsayılan kapalıdır. Şirketin Sipariş Takip & İade lisansı yoksa
  (`STOREFRONT_191`) ya da site orada kullanılmıyorsa (`STOREFRONT_192`) açılamaz. Sohbetten sipariş alınmayan sitede de çalışır.
  Sipariş Takip & İade'de kullanılamayan altyapıda yoktur (bugün Ticimax, ikas ve Shopify'da vardır): panelde `CanReturnOrder` false,
  açık istenirse `STOREFRONT_254`.
  - **İade ve değişim ayrı ayarlardır:** `IsOrderReturnEnabled` değişim dışındaki işlemler (para iadesi, hediye çeki…),
    `IsOrderExchangeEnabled` değişim (`Migrations/Storefront/2026-12-15/AddStorefrontOrderExchange.sql`, gömülü; kolon ilk
    eklenirken iade ayarının değerini alır). Değişimi işlemin kodu belirler (`OrderReturnFormAction.IsExchange`); formda yalnız açık
    türün işlemleri sunulur, talep açılırken izin `OrderReturnRequest.IsReturnAllowed / IsExchangeAllowed` ile yeniden denetlenir.
    Ziyaretçiye ve modele yazılan "iade / değişim" metni `StorefrontReturnKinds`'tan gelir; yeni metin buradan kurulur.
  - **Talebin kuralı burada yazılmaz.** Süre, neden, fotoğraf, IBAN, değişim, hediye çeki, kargo, SMS ve bildirim var olan iade
    talebi servisindedir; Storefront ona `IOrderReturnRequestService` (sözleşme Extension.Application, uygulaması Wms.Persistance
    `WmsOrderReturnRequestService`) ile ulaşır. Talebi reddeden kuralın mesajı ziyaretçiye aynen gösterilir
    (`AppErrors.OrderReturnRejected` → `STOREFRONT_188`).
  - **Model talep açamaz, aracı yoktur.** `show_order_status` `is_return` ile yalnız kartı yönlendirir (ayar kapalıysa parametre
    modele verilmez); form `start_return`, talep `create_return` eylemiyle açılır. Değişimde seçilecek beden / renk
    `POST storefront-chat/return-variants` ile okunur.
  - Her eylemde numaranın son 30 dakikada doğrulandığı ve siparişin o numaraya ait olduğu yeniden denetlenir
    (`ResolveOwnOrderAsync`, iptalle ortak).
  - IBAN, hesap sahibi ve fotoğraf sohbete, modele ya da loga yazılmaz; yalnız talebe gider. `return_result` kartında talep
    numarası, kargo kodu ve son gönderim günü bulunur.
- **Telefon ilk cevaptan sonra** (`Migrations/Storefront/2026-12-14/AddStorefrontPhoneAfterAnswer.sql`, gömülü):
  `StorefrontWidgets.IsPhoneAskedAfterAnswer`; yeni widget bununla başlar, eski widget'ların ayarı değişmez. Telefonun ne zaman
  isteneceği yalnız `StorefrontPhoneRequestRules`'tadır (sohbetten önce / ilk cevaptan sonra / yalnız siparişte). Cevaplarda
  `IsPhoneAsked` döner, widget formu cevabın altında gösterir; girmeden de yazılır. Yetkiliye bildirmede zorunludur: telefon yoksa
  `request_operator` `STOREFRONT_129` döner, widget formu isteyip işlemi kendisi yineler; `notify_operator` kartı gösterir, bildirmez.
- **Yetkiliye bildirme** (`Migrations/Storefront/2026-12-14/AddStorefrontOperatorRequest.sql`, gömülü, `AppSchemaInstaller` API
  açılırken kurar; `IStorefrontOperatorRequestService`, `Services/OperatorRequest`): asistan çözemediği konuda "Yetkiliye bildireyim
  mi?" diye sorar; ziyaretçi onaylayınca mağazaya `SF_OPERATOR_REQUESTED` bildirimi gider.
  - Ayarı `StorefrontWidgets.IsOperatorRequestEnabled`'dır (Ayarlar → Çalışma Saatleri, varsayılan açık;
    `AddStorefrontOperatorRequestSetting.sql`, gömülü). Kapalıysa araç ve talimat bölümü modele verilmez, düğme `STOREFRONT_169`
    döner. Telefon bildirimi bundan ayrıdır (Bildirim Ayarları): kapalıyken de asistan sorar, sohbet Cevap Bekleyen'e düşer.
  - Model aracı `notify_operator` (`reason`, `is_confirmed`): onaysız çağrı yalnız `operator_request` kartını gösterir (`isSent`
    false), onaylı çağrı ya da karttaki düğme (`request_operator`) bildirir. Kurallar `StorefrontOperatorRequestTool`'dadır; Bilgi
    Bankası'nda "müşteri hizmetlerine yönlendir" yazan yerde de bu araç kullanılır.
  - İstek `StorefrontChatSessions.OperatorRequestedDate` dolu olduğu sürece açıktır: sohbet Cevap Bekleyen'de
    durur, ziyaretçinin sonraki mesajlarının bildirimi "cevabınız bekleniyor" olarak gider. AI susmaz, cevaplamayı sürdürür.
    Temsilci yazınca, sohbet arşivlenince ya da `StorefrontConversations/resolve-operator-request` ile kapanır.
  - Bekleyen ziyaretçi yeniden isterse en sık saatte bir hatırlatılır (`ReminderInterval`). Sessize alınan sohbette de gider.
  - **İdare etme modu** (`AddStorefrontOperatorWait.sql`, gömülü; widget ayarı `OperatorWait`, varsayılan kapalı, kurallar
    `StorefrontOperatorWaitRules`): bildirilen talebe `OperatorWaitMinutes` (5-240, varsayılan 15) içinde cevap yazılmazsa müşteriye
    talep başına bir kez asistan mesajı yazılır. Hazır metin yalnız talebin iletildiğini söyler, zaman sözü vermez.
    - Yazılacağı an talep bildirilirken `StorefrontChatSessions.OperatorWaitMessageDate`'e yazılır (mod sonradan açılırsa eski
      taleplere gitmez); mesai saatleri açıksa süre mesai içinde sayılır (`StorefrontWorkingHours.AddWorkingTime`). Talep kapanınca
      (`CloseOperatorRequest`) boşalır, müşteri yeniden sorarsa süre baştan sayılır.
    - `STOREFRONT_OPERATOR_WAIT` işi (60 sn) yazar: müşteri son 1 dakikada yazıştıysa bekler, 1 saatten çok gecikmiş mesajı düşürür.
      Sohbet Cevap Bekleyen'de kalır (`updatesSummary: false`). Hatalar `STOREFRONT_189` (süre), `190` (metin).
- **Beden önerisi** (`Services/SizeAdvice`; hesap Soru & Cevap Merkezi'yle ortak: `Core/Application/Helpers/SizeAdvice`, giriş `SizeAdvisor.Advise`; SQL yok): bedeni AI değil sunucu hesaplar. Asistan `recommend_size` aracını çağırır;
  boy / kilo yoksa `size_form`, varsa `size_result` kartı gösterilir. Form `action: recommend_size` ile aynı hesaba gider.
  - Vücut ölçüsü yazılmadıysa boy ve kilodan tahmin edilir (`BodyEstimator`, ANSUR II; hata bir beden adımı kadar),
    bu yüzden yalnız boy / kiloyla güven en çok "orta"dır; bel tahmin edilmez. Güven yüzde olarak yazılmaz.
  - Ürünün ölçüsü, esnekliği, kalıbı ve mankeni **ürün açıklamasından** okunur (`GarmentText`); 50 cm'den küçük göğüs /
    bel / basen düz genişlik sayılıp iki katı alınır. Bedenler arası fark `SizeAdvice:SizeStepCm` (varsayılan 2 cm).
    Yeni açıklama biçimi bu sınıfa, yeni beden adı `SizeScale`'e, yeni ürün türü `GarmentType`'a eklenir.
  - Beden önerilemeyen ürün (aksesuar, ayakkabı) `STOREFRONT_158`, geçersiz boy / kilo `STOREFRONT_157`. Forma yazılan ölçüler
    sohbete ziyaretçinin mesajı olarak yazılır ("Boyum 165 cm, kilom 60 kg."): asistan sonraki üründe yeniden sormaz, temsilci
    görür. Başka yerde saklanmaz.
  - Formun sonucu sıradaki adımla biter: önerilen beden stoktaysa karttan sepete eklemeye çağırır (`AddToCartText`), değilse ya da
    sohbetten sipariş alınmıyorsa soru sormaya (`ContinueText`). Bu metin AI'dan gelmez, Bilgi Bankası talimatı onu değiştirmez.
  - **"Bedenimi Bul" ile ürün sayfasındaki düğmesi ayrı açılıp kapanır** (kullanıcı isteği, 2026-12-18: kartı açınca düğme de
    açılmasın). `StorefrontWidget.IsSizeAdviceEnabled` (varsayılan açık; `Migrations/Storefront/2026-12-18/AddStorefrontSizeAdviceEnabled.sql`,
    gömülü) Bedenimi Bul'un kendisidir: kapalıyken sohbette `recommend_size` verilmez, açılış mesajında beden maddesi çıkmaz, düğme
    de çıkmaz. Ürün sayfasındaki düğme `IsSizeFinderEnabled`'dır (varsayılan açık; `Migrations/Storefront/2026-12-14/AddStorefrontSizeFinder.sql`),
    yalnız Bedenimi Bul açıkken çıkar; kapalıyken beden yalnız sohbette önerilir. İkisine `IStorefrontSizeAdviceService.IsEnabled` /
    `ShowsPageButton` ile bakılır, alanlar ayrıca okunmaz. Düğme "Ürün sayfasındaki düğmeler"in ilk aracıdır (aşağıda).
    - **Müşterinin sohbete aktarılıp aktarılmayacağını mağaza seçer** (`StorefrontWidget.IsSizeFinderInChat`, varsayılan açık; kullanıcı
      kararı, 2026-12-17). Açıksa düğme sohbeti açar ve formu sohbete getirir (`recommend_size`, `IsProductPage`). Kapalıysa form ve
      sonuç ürün sayfasındaki pencerededir (`size-advice`, `AdvisePageAsync`): sohbet açılmaz, sohbete bir şey yazılmaz. Öteki
      düğmeler de aynı seçimi taşır (aşağıda, "Ürün sayfasındaki düğmeler").
    - Pencerede yazılan ad ve telefon da oturuma kaydedilir, müşteri Sohbetler'de "Telefonunu bıraktı, henüz yazmadı" diye
      listelenir. Önbellekte kalmış eski widget düğmeyi `size-advice` ile (ölçüsüz, `FindPageFormAsync`) sorar.
    - **Ad soyad ve telefonun istenip istenmeyeceğini de mağaza seçer** (`StorefrontWidget.IsSizeFinderContactRequired`, varsayılan
      açık; kullanıcı kararı, 2026-12-18; `Migrations/Storefront/2026-12-18/AddStorefrontSizeFinderContact.sql`, gömülü). Kapalıyken
      iki yolda da beden formu doğrudan gelir (`StorefrontSizeAdviceService.EnsureContact`, `size-advice` → `IsContactMissing: false`);
      pencerede oturum ilk ölçüde açılır. "Sohbetten önce telefon" açıksa sohbet yolunda o ayar yine çalışır.
- **Ürün sayfasındaki düğmeler: her araç kendi düğmesidir, düğmeler yan yana durur** (kullanıcı kararı, 2026-12-18; önceki "tek
  düğmede sırayla döner" kaldırıldı, geri getirilmez; `Services/PageTool`, `StorefrontCodes.PageTools`, `widget.js` → `PAGE_TOOLS`):
  "Bedenimi Bul" (`size`), "Gelince Haber Ver" (`stock_alert`), "Ne Zaman Gelir?" (`delivery`), "Kombinini Gör" (`combine`), "Üzerimde
  Gör" (`try_on`). Widget düğmeleri sitenin beden seçeneklerinin altına koyar, sığmayan alt satıra geçer; basılan araç sohbette kendi
  işlemiyle başlar (`recommend_size`, `create_stock_alert`, `estimate_delivery`, `show_combination`, `create_try_on` +
  `IsProductPage`): yalnız formu gelir, kayıt ya da görsel oluşmaz ("Kombinini Gör" ürünleri hemen gösterir).
  - **Her aracın düğmesi ayrı açılıp kapanır** (Ayarlar → Özellikler): "Kombinini Gör" (`IsCombinePageToolEnabled`) yalnız düğmedir,
    anahtarı düğmenin anahtarıdır. Sohbette de çalışan araçların düğmesi ayrıdır, kapalıyken araç yalnız sohbettedir: "Bedenimi Bul"
    `IsSizeFinderEnabled` (aracın kendisi `IsSizeAdviceEnabled`), "Gelince Haber Ver" `IsStockAlertPageButtonEnabled`, "Üzerimde Gör" `IsTryOnPageButtonEnabled`
    (ikisi varsayılan açık; `Migrations/Storefront/2026-12-18/AddStorefrontPageToolButtons.sql`, gömülü), "Ne Zaman Gelir?"
    `DeliveryEstimateJson.IsPageButtonEnabled`.
  - **Yeni araç da kendi düğmesiyle ve kendi aç / kapa ayarıyla eklenir:** `PageTools`, `StorefrontPageToolService`, `PAGE_TOOLS`,
    tıklama türü (`ClickTypes` + `CK_StorefrontClicks_ClickType`) ve panelde Özellikler kartı ile Tıklama Verileri.
  - **Ad soyad ve telefon alınmadan aracın formu gelmez** (kullanıcı kararı, 2026-12-17): mağazanın telefon ayarı ne olursa olsun
    istenir (`StorefrontPhoneRequestRules.EnsureContact`, `STOREFRONT_129`). **Mağaza bunu her düğmede ayrı kapatabilir** (kullanıcı
    kararı, 2026-12-18; aracın penceresinde "Önce ad soyad ve telefon iste", hepsi varsayılan açık): "Bedenimi Bul"
    `IsSizeFinderContactRequired`, "Gelince Haber Ver" `IsStockAlertContactRequired` (kapalıyken SMS için telefonu kart sorar), "Ne
    Zaman Gelir?" `DeliveryEstimateJson.IsContactRequired`, "Kombinini Gör" `IsCombineContactRequired`, "Üzerimde Gör"
    `IsTryOnContactRequired` (`Migrations/Storefront/2026-12-18/AddStorefrontPageToolContact.sql`, gömülü). Yeni araç da bu ayarla
    eklenir. Ayar yalnız düğmeden gelen isteğe (`IsProductPage`) bakar. İstek ürünüyle birlikte ziyaretçinin mesajı olarak
    yazılır (`StorefrontProductCards.CreatePageView`); formu doldurmadan giden de Sohbetler'de adı, telefonu ve ürünüyle görünür.
  - **Her düğmenin müşteriyi sohbete aktarıp aktarmayacağını mağaza ayrı seçer** (kullanıcı isteği, 2026-12-18: "buton olabilecek her
    şeye"; aracın penceresinde "Müşteriyi sohbete aktar", hepsi varsayılan açık): "Bedenimi Bul" `IsSizeFinderInChat`, "Ne Zaman
    Gelir?" `DeliveryEstimateJson.IsInChat`, "Gelince Haber Ver" `IsStockAlertInChat`, "Kombinini Gör" `IsCombineInChat`, "Üzerimde
    Gör" `IsTryOnInChat` (`Migrations/Storefront/2026-12-18/AddStorefrontPageToolInChat.sql`, gömülü; config'te aynı adlarla).
    Kapalıyken araç ürün sayfasındaki penceredir (`storefront-chat/size-advice`, `delivery-estimate`, `stock-alert`, `combination`,
    `try-on`): sohbete bir şey yazılmaz (istek, seçilen fotoğraf, sonuç), pencerede sepete eklenmez (kombinin ürünleri sitede açılır).
    Hazırlanan görseli pencere yoklar (`try-on` + `jobId`, yalnız aynı oturumun işi); işin `StorefrontTryOnJob.IsInChat`'i false'tur,
    işçi yalnız kaydı günceller. Ad soyad ve telefon ayarı pencerede de geçerlidir; pencerede yazılan ad ve telefon oturuma kaydedilir.
    Yeni araç da bu ayarla eklenir.
  - Hangi araçların düğmesi konacağını `storefront-chat/page-tools` söyler. Her sayfa açılışında çağrılır: yalnız ürün dizinine bakılır, site
    okunmaz. `size` aksesuar, ayakkabı ve tek beden üründe; `try_on` ürün tükendiyse, günlük görsel sınırı dolduysa ya da kredi yoksa
    çıkmaz. `delivery` ve `combine` yalnız stoktaki üründe çıkar; `combine` ürünün birlikte alınanı yoksa çıkmaz (dizinden, 10 dk
    saklanır).
  - `stock_alert` mağazada ve düğmesi açık olması demektir; tükenen seçenek olup olmadığına widget sayfanın canlı stoğundan bakar (`soldOut`):
    yoksa çıkmaz, bütün seçenekler tükendiyse ilk sırada durur.
  - Ürün sayfası tanıma, stok ve düğmenin yeri platforma göre `widget.js` → `PRODUCT_PAGES`'tadır (bugün yalnız Ticimax); yeni
    platform oraya eklenir. Tıklamaları `product_page` yerinde `product_size` / `product_alert` / `product_delivery` /
    `product_combine` / `product_try_on` olarak sayılır.
  - **"Ne Zaman Gelir?"** (`Services/Delivery`, `StorefrontWidget.DeliveryEstimateJson`, **varsayılan kapalı**; Ayarlar →
    Özellikler): müşteri ilini seçer, bugün verilen siparişin en erken / en geç teslim günü ve ürünün "Sepete ekle" seçenekleri
    gelir (`delivery_form` → `delivery_estimate`). **Tarihi sunucu hesaplar, AI yazmaz:** kargoya verilme süresi + (müşterinin ili
    ürünlerin gönderildiği ille aynıysa) aynı ilde, değilse öteki illerde teslim süresi; hepsi iş günüdür, mağaza girer
    (`StorefrontDeliveryEstimateRules`). İş günü hafta içidir; resmî tatiller ve dinî bayramlar (Ümmü'l-Kura takvimiyle,
    `StorefrontDeliveryCalendar`) sayılmaz. Seçilen il ziyaretçinin mesajı olarak yazılır ("Teslimat ilim: Ankara."), asistan
    sonraki soruda bilir.
    - **Sohbette sormak ile ürün sayfasındaki düğme ayrıdır** (kullanıcı kararı, 2026-12-18): açıkken müşteri sohbette sorar
      ("İzmir'e ne zaman gelir?"), asistan `estimate_delivery_date` aracıyla aynı hesabı yapar (`StorefrontDeliveryEstimateTool`;
      ürün belliyse kartıyla, il bilinmiyorsa il formuyla; tükenen üründe tarih yok). Düğme ayardaki `IsPageButtonEnabled`'dır
      (kaydında yoksa açık sayılır); kapalıyken yalnız sohbette çalışır.
    - **Düğmenin müşteriyi sohbete aktarıp aktarmayacağını mağaza seçer** (kullanıcı isteği, 2026-12-18; "Bedenimi Bul"daki gibi):
      `DeliveryEstimateJson.IsInChat` (kaydında yoksa açık, kolon gerekmez). Kapalıyken il ve tarih ürün sayfasındaki pencerededir
      (`storefront-chat/delivery-estimate`, `FindPageFormAsync` / `EstimatePageAsync`; config `IsDeliveryEstimateInChat`): sohbete
      bir şey yazılmaz, pencerede "Sepete ekle" yoktur (müşteri sayfanın kendi düğmesini kullanır). Ad soyad ve telefon mağaza istiyorsa
      (`IsContactRequired`) pencerede de istenir.
    - Teslim yaklaşan özel günden (Yılbaşı, Sevgililer Günü, Anneler Günü, Babalar Günü; 21 gün kala) önceyse kart ve metin
      söyler ("Yılbaşı öncesi elinizde olur."). Yeni özel gün `StorefrontDeliveryCalendar`'a eklenir.
  - **"Kombinini Gör"** (`StorefrontWidget.IsCombinePageToolEnabled`, **varsayılan kapalı**; `StorefrontCombinationViewService`):
    önce mağazanın sitesindeki kombin, yoksa birlikte alınan ürünler (bkz. "Birlikte alınan ürünler") `combination` kartında
    "Ekle" düğmeleriyle gelir. Birlikte alınanlar açık değilse düğme çıkmaz; önerilecek stoklu ürün yoksa `STOREFRONT_273`.
- **Tahmini görsel** (`Services/TryOn`; `Migrations/Storefront/2026-12-15/AddStorefrontTryOn.sql`, gömülü, `AppSchemaInstaller` kurar):
  ziyaretçi bir giysinin kendisinde nasıl duracağını görür. Mağaza Ayarlar → Özellikler'den açar
  (`StorefrontWidget.IsTryOnEnabled`, **varsayılan kapalı**) ve günlük sınırı belirler (`TryOnDailyLimit`, 1-500, varsayılan 20).
  - **Sınır firma başınadır, kişi başına değil:** bugün (Türkiye günü) `Ready` olanlar + süresi (`PendingLifetime`, 5 dk) geçmemiş
    `Pending` olanlar sayılır (`dbo.StorefrontTryOnImages`); oluşturulamayan sayılmaz. Sohbette aynı anda tek görsel hazırlanır.
  - Form ürün sayfasındaki düğmeden de açılır (`IsProductPage`, bkz. "Ürün sayfasındaki düğme"); sınır dolduysa açılmaz (`203`).
  - Asistan `show_try_on_form` aracıyla `try_on_form` kartını gösterir (sohbette yazılan boy / kilo / beden / vücut yapısıyla dolu);
    görsel yalnız ziyaretçi formu gönderince (`action: create_try_on`) üretilir. İşlem işi bellekteki sıraya yazar
    (`StorefrontTryOnQueue` → `StorefrontTryOnWorker`) ve `try_on_image` kartını `pending` döner; işçi görseli üretip saklar
    (`IFileUploadService`, `Conversation`) ve sonucu aynı `jobId`'li kartla (`ready` / `failed`) yeni asistan mesajına yazar
    (`isDelivered: false`, widget yoklamayla alır). API kapanırsa sıradaki iş kaybolur; kart `expiresAt`'te oluşturulamadı sayılır.
  - Görsel `IImageGenerationService` ile üretilir (Ai katmanı, `OpenAiImageGenerationService`, `/images/edits`; ayar
    `ImageGeneration` bölümü, varsayılan `gpt-image-2.6-sunburst`, 1024x1536, `input_fidelity` gönderilmez). Model OpenAI'de
    kapanınca istek 400 alır, nedeni `AiRequestLogs.ErrorMessage`'a yazılır; model adı `/v1/models`'tan seçilir.
  - **Görsel ziyaretçinin fotoğrafında hazırlanır, yalnız ürünün giysisi değişir** (kullanıcı kararı, 2026-12-15): form
    fotoğraf ister; sohbete gönderdiği son fotoğraf (`PhotoUrl`) seçili gelir, formdan başka fotoğraf seçilebilir
    (`StorefrontTryOnInput.Photo`, base64). Seçilen fotoğraf sohbetin fotoğrafı gibi doğrulanır ve sınırına sayılır (resimle arama
    kapalı olsa da kabul edilir), sohbete ziyaretçinin mesajı olarak yazılır (`StorefrontActionResult.VisitorMessage`, yanıtta
    asistanın mesajından önce döner) ve sonraki formda seçili gelir. `usePhoto` ile boy / kilo sorulmaz. İlk görsel ziyaretçinin
    fotoğrafıdır (dosya deposundan okunur), sonrakiler ürünün fotoğrafları; tarif `BuildPhotoPrompt`, çıktı fotoğrafın oranında
    (`PhotoOutputSize`). İç çamaşırı, mayo, gecelik ziyaretçinin fotoğrafına giydirilmez (`AllowsVisitorPhoto`; kartta `AllowsPhoto`).
  - **Fotoğraf zorunluluğu mağaza ayarıdır: `StorefrontWidget.IsTryOnPhotoRequired`, varsayılan açık** (kullanıcı kararı,
    2026-12-15). Açıkken fotoğrafsız görsel yoktur (model seçeneği gösterilmez, `create_try_on` fotoğrafsız `206` döner) ve
    fotoğrafa uygulanmayan üründe görsel hazırlanmaz (`205`); asistanın kuralı da buna göre değişir (`StorefrontTryOnTool.Rule`).
    Kapalıyken form yine önce fotoğraf ister, ziyaretçi "Fotoğrafsız, ölçülerime göre bir model üzerinde"yi seçebilir.
  - Model seçeneğinde ürünün fotoğraflarından (ilk 2) ziyaretçinin ölçülerinde yeni bir model üretilir (`BuildPrompt`); mankenin
    öteki kıyafetleri kopyalanmasın diye üst / ayakkabı tarifte sabittir.
  - Tarife yalnız sayılar ve sabit seçenekler girer, ziyaretçinin yazdığı metin girmez. Yalnız giysi (`GarmentType` ≠
    `Unsupported`): ayakkabı, aksesuar, çocuk ürünü `STOREFRONT_205`.
  - Maliyet `AiRequestLogs`'a `storefront-try-on` kaynağıyla yazılır (kredi oradan düşer), sohbetin harcama sınırına sayılır; işten
    önce kredi ve sohbet sınırı denetlenir. Ölçüler tabloya yazılmaz, yalnız kartta (sohbet geçmişi) kalır; görsel loglanmaz.
  - Hatalar: `STOREFRONT_201` sınır aralığı, `202` kapalı / çalışmıyor, `203` günlük sınır doldu, `204` görsel hazırlanıyor,
    `205` desteklenmeyen ürün, `206` geçersiz ölçü. Panel sunucuda çalışmadığını `IsTryOnAvailable`, bugünkü sayıyı `TryOnTodayCount` ile bilir.
- **Resimle arama** (`Migrations/Storefront/2026-12-12/AddStorefrontCatalogImages.sql`): ziyaretçi sohbete fotoğraf gönderir,
  fotoğrafa benzeyen ürünler bulunur. Görsel sunucuda ONNX modeliyle sayı dizisine çevrilir (`IEmbeddingService` →
  `OnnxEmbeddingService`), diziler Qdrant'ta durur (`IImageVectorStore` → `QdrantImageVectorStore`, koleksiyon eklenti + model
  başına: `StorefrontImageRules.CollectionName`).
  - **Ürünün bütün görselleri taranır, yalnız ilk görsele bakılmaz** (kart + aktif varyant görselleri, en fazla 20); aramada
    ürün, en çok benzeyen görseliyle bir kez gelir.
  - **Yalnız stoktaki ürünlerin görselleri taranır (kullanıcı kararı, 2026-12-22: Qdrant'ın yeri çabuk doluyordu, vektörlerin
    ~%70'i stoksuz üründeydi).** Kural tek yerdedir: `StorefrontImageRules.IsScannedProduct` (satışta ve
    `MaxVariantStock ?? TotalStock > 0`, kritik stok düşülmeden). **Firma isterse stoksuzları da taratır (kullanıcı isteği,
    2026-12-22):** Ayarlar → Sipariş ve Stok → "Stokta olmayan ürünleri de fotoğrafla bul" (`StorefrontWidget.IsOutOfStockImageSearchEnabled`,
    varsayılan kapalı; kolon `Migrations/Storefront/2026-12-22/AddStorefrontOutOfStockImageSearch.sql`, gömülü). Ayar widget'ın
    eklentisine bakar, kural onu alt sorguyla okur; widget'ı olmayan eklenti (yalnız Sosyal Medya AI Asistanı'nın ürün sitesi)
    stoktakilerle kalır. Açılınca stoksuzların görselleri sıradaki çalışmada bekleyen sayılır, kapanınca vektörleri silinir.
    Stoksuz ürünün görsel listesi tutulur ama taranmaz, sayılmaz
    (panel durumu gelmez); stoğu biten ürünün vektörleri iş tarafından silinir (500'erli), stoğa girince yeniden taranır.
    Fotoğrafla aramada stoksuz ürün bulunmaz. Benzer ürün (`FindSimilarAsync`) taranmamış ürünün ana görselini o an indirip
    çevirir, Qdrant'a yazmaz: benzer en çok tükenen ürüne aranır. Taranacaklar ve durumları `StorefrontCatalogImages`'ta (1 bekliyor /
    2 tarandı / 3 hatalı / 4 silinecek: `StorefrontCodes.ImageStatuses`); ürün senkronu sıraya alır (`QueueAsync`),
    `STOREFRONT_IMAGE_INDEX` işi (`StorefrontImageIndexJob`) tarar. Model değişirse (`Onnx:ModelVersion`) hepsi yeniden taranır.
    Durum veritabanında, vektörler Qdrant'tadır: koleksiyon yoksa (Qdrant taşındı / verisi silindi) iş koleksiyonu açar ve
    taranmış görünen görselleri yeniden sıraya alır (`ResetIndexedAsync`). Panel işin kapalı olduğunu / hata aldığını
    `IsJobEnabled` ve `HasJobError`'dan bilir (`StorefrontImageIndexStatusResponse`). CPU'da görsel başına ~0,5 sn (2026-12-12 ölçümü).
  - Taramada platformun küçük görseli indirilir (`IStorefrontCatalogProvider.GetSmallImageUrl`; Ticimax `buyuk` → `thumb`,
    ~750 KB yerine ~40 KB, sonuç aynı); yoksa büyüğü.
  - Model: Marqo FashionSigLIP (moda görselleriyle eğitilmiş). Gerçek katalogda ölçüldü: indekste olmayan bir ürün
    görselinde ilk 5 sonuçta doğru ürün %93, eski CLIP ViT-B/32'de %54. Moda dışı mağazada yeniden ölçülmeli. Benzerlik eşikleri
    (`MinPhotoSimilarity`, `MinProductSimilarity`) bu modele göredir; model değişirse eşikler de ölçülür.
  - Ayar: `Onnx` (`ModelPath`, `ModelVersion`, `Preprocess`: `siglip` / `clip`) ve `Qdrant` (`Host`, `Port` 6334, `UseHttps`,
    `ApiKey`). **Model dosyası ya da `Qdrant:Host` yoksa özellik kapalıdır** (`IsEnabled`): görsel taranmaz, widget'ta fotoğraf
    düğmesi çıkmaz. Model dosyası (`App_Data/models/fashion_siglip_vision.onnx`, 372 MB; Hugging Face
    `Marqo/marqo-fashionSigLIP` → `onnx/vision_model.onnx`) git'e girmez, yayın aracı da göndermez; sunucuya elle konur ve
    sunucunun `appsettings.json`'ına iki bölüm yazılır.
  - Fotoğraf `message` isteğinde `photo` (base64) ile gelir (`IStorefrontChatPhotoService`): en fazla 6 MB, oturum başına 20;
    yeniden JPEG'e çevrilir (konum bilgisi kalmaz), `IFileUploadService` ile saklanır, mesaja `photo` kartı yazılır. Kodlar
    `STOREFRONT_134`–`137`. Asistana benzeyen ürünler yüzdeleriyle not olarak, fotoğrafın kendisi de isteğe gömülü (base64)
    verilir; gömülü görsel `AiRequestLogs`'a yazılmaz (`WithoutInlineImages`).
  - **Dosya saklama** (`FileStorage:Provider`, bütün uygulamalarda ortak; AI Sohbet dosyaları da): 3 = sunucunun diski
    (`wwwroot/uploads`, yayın aracı dokunmaz), 2 = AWS S3 (`dbo.AwsS3Settings`), 1 = Cloudinary. Şimdilik sunucu diski
    kullanılır, sonra AWS'ye geçilecek (kullanıcı kararı); Cloudinary kullanılmaz. Diskte canlıda
    `FileStorage:LocalStorage:BaseUrl` tam adres yazılır. Klasör yapısı S3'le aynıdır; kayıtlı mesajlarda dosyanın tam
    adresi durduğu için geçişten sonra eski dosyalar sunucuda kalır ya da adresleri güncellenir.
  - **Benzer ürün** (`find_similar_products` → `IStorefrontSimilarProductService`): adaylar görünüşü benzeyenler
    (`FindSimilarAsync`, yalnız taranmış görseller) ile aynı kategorideki stoklu ürünlerdir; puan `StorefrontSimilarityRules`'tadır
    (görsel benzerlik, yoksa ad benzerliği × 0,75; aranan renk + 0,5; eşitlikte yakın fiyat). Renk söylenmediyse ürünün kendi
    rengi aranır. Dizinde beden stoğu olmadığı için adaylar siteden canlı okunur (8'erli, en fazla 24); **istenen bedeni stokta
    olmayan ürün dönmez**. Site okunamadıysa "benzer ürün yok" denmez, hata döner.
  - Görsel okuma / küçültme SkiaSharp iledir (`SkiaImageReader`). ImageSharp eklenmez: açığı kapatılmış sürümleri derlemede
    lisans anahtarı ister.
- **Kartla ödeme sitenin kendi ödeme sayfasında yapılır** (yöntem `card_online`, `StorefrontPaymentRules.IsSiteCheckout`): sohbette kart
  ödemesi alınmaz, siteye sohbetten sipariş yazılmaz. Ziyaretçi yöntemi seçince (`select_payment`) stok siteden okunur,
  `site_checkout` kartı döner; widget ürünleri sitenin sepetine ekleyip sitenin ödeme sayfasını açar. PayTR yalnız aboneliklerdedir.
  - **Sitenin sepetine yalnız widget yazar** (`widget.js` → `SITE_CARTS`): istek sitenin kendi adresine ziyaretçinin oturumuyla gider;
    üye girişi yapmışsa üye sepeti, yapmamışsa tarayıcının sepetidir. API'den yazılmaz (ziyaretçinin oturumu sunucuda yoktur).
    Yeni platform: `SITE_CARTS`'a kayıt + `IStorefrontOrderGateway.SupportsSiteCheckout`. Bugün yalnız Ticimax.
  - **Sohbetteki sepet sitenin sepetine de yansır** (yalnız kartla ödemede değil): sepeti değiştiren ya da siparişle kapatan işlemin
    cevabında `SiteCart` (açık sepetin satırları) döner, widget (`syncSiteCart`) farkı uygular. Yalnız sohbetin eklediği adet geri
    alınır; müşterinin sitede kendi eklediği silinmez, kendi çıkardığı geri konmaz. Site reddederse sohbet etkilenmez, 15 sn sonra bir
    kez daha denenir. Ticimax'ın `/checkout` sayfası ayrı uygulamadır (`window.ticimaxApi` yok): site orada `Ticimax_Cart_SessionID`
    çereziyle tanınır, sepet değişince sayfa yenilenir.
  - Ticimax: `GET /api/cart/GetMemberCart` ve `POST /api/cart/AddToCartProducts` (`UrunId` = varyant). Sepette zaten duran adet yeniden
    eklenmez, eksiği tamamlanır. **Çok satırlı istek stok yüzünden reddedilirse site, sepetteki diğer ürünleri de siler; tek satırlıda
    silmez**: sepet doluysa satırlar tek tek gönderilir. Kısa sürede çok istekte "Lütfen Daha Sonra Tekrar Deneyiniz" döner.
  - Yöntem açıksa ödeme **ilk adımda** sorulur: kartı seçen ad, adres ve SMS kodu girmeden siteye geçer. Varsayılan kapalıdır.
    Stok kontrolünde sepet değiştiyse sayfa kendiliğinden açılmaz, ziyaretçi düğmeye basar.
  - Siparişi site alır; sohbet sonucunu bilmez. Sepet açık kalır ve Taslak Siparişler'de `payment` adımında görünür; bildirimlerde yer
    almaz. Sohbette verilen kuponu ziyaretçi ödeme sayfasında girer.
  - **Sitede ödenen sipariş Siparişler'de "Kartla ödendi" olarak görünür** (kullanıcı isteği, 2026-12-18; `StorefrontSiteCardOrderReader`,
    durum `site_paid`): sohbetten sonra sitede verilen, sohbetin sepetindeki ürünü taşıyan sipariş (`StorefrontAttributedOrders`,
    `HasCartProduct`) aynı sohbette siparişten önce `site_checkout` kartı gösterildiyse sayılır; ön sipariş (ödeme tamamlanmadı), iptal
    ve iade sayılmaz. Sepet sonradan değişse de listeden düşmez. Listede kimlik eşleşme kaydınındır, ayrıntı aynı `detail` ucundan
    döner: ürünler ödeme sayfasına giden karttan, tutar sitenin siparişinden. Sipariş sohbetle eşleşince (birkaç dakika) görünür.
  - **Kart bilgisi sohbette istenmez, tutulmaz, loglanmaz**; kural talimattadır.
  - `StorefrontPayments`, `card_payment` kartı ve `payment_failed` sonucu yalnız eski kayıtlar okunsun diye durur. Eski PayTR düzenini
    `Migrations/Storefront/2026-12-14/RemoveStorefrontPayTr.sql` temizler (API yayınlandıktan sonra çalıştırılır).
- **AI cevabı** (`StorefrontAssistantService`): model uygulamanın AI Ayarları'ndan (`IAiAppModelService`,
  `STOREFRONT_ASSISTANT`; widget'ta model seçilmez); log `AiRequestSources.StorefrontChat` + `SourceRecordId` = oturum. Talimat: kurallar + aktif
  ödeme yöntemleri + Bilgi Bankası (`IKnowledgeBaseService.GetPromptEntriesAsync`, uygulama `STOREFRONT_ASSISTANT`, genel +
  şirket kayıtları: politikalar en başta (kuralların da önünde), talimatlar "EK TALİMATLAR", bilgiler "MAĞAZA BİLGİLERİ";
  son ikisi toplam `MaxKnowledgeLength`, 30.000 karakter; sığmayan kayıt baştan verilmez, başlığı "BİLGİ BANKASININ DİĞER KONULARI"
  listesine yazılır ve asistan onu `read_knowledge` aracıyla konu numarasından ya da kelimeyle okur (`StorefrontKnowledgeSearchTool`;
  araç yalnız sığmayan kayıt varken verilir, sığmayan kayıtları ekranda "kullanılmıyor" diye yazma); metni ve sınır hesabını `StorefrontKnowledgePrompt` kurar, Bilgi Bankası ekranındaki doluluk göstergesi `KnowledgeBase/capacity` → `IKnowledgeBaseCapacityCalculator` aynı hesabı kullanır). Araçlar yalnız okur (tek istisna `notify_operator`, bkz. Yetkiliye bildirme): `search_products`,
  `get_product_details`, `find_similar_products`, `show_products` (ürün kartı, en fazla `MaxProductCards`), `view_cart`; en fazla
  `MaxToolRounds` tur.
  Kumaş, kalıp, ölçü gibi sorular `get_product_details` → `description` ile cevaplanır: Ticimax `UrunKarti.Aciklama`,
  `StorefrontHtmlText` ile düz metne çevrilir (en fazla `MaxProductDescriptionLength`). Yalnız tek ürün okunurken dolar
  (`DescriptionHtml`), dizine yazılmaz; `TicimaxProductResponse.Description` `[JsonIgnore]`'dur (panel uçları ve AI Sohbet
  araçları HTML ile şişmesin).
  **Modelde sepete ekleme / sipariş aracı yoktur**: bunlar kart düğmeleriyle `POST storefront-chat/action` üzerinden yapılır
  (`add_to_cart`, `view_cart`, `update_cart_quantity`, `remove_from_cart`; `StorefrontCartService` stok ve fiyatı canlı okur).
  Kartlar `StorefrontChatCard` (JSON `type`: product / cart_added / cart) olarak `CardsJson`'a camelCase yazılır. AI hata
  verirse özür metni döner, ziyaretçi mesajı yine kayıtlıdır. Panel: `GET api/StorefrontWidgets` cevabında AI sağlayıcıları ve
  dizin durumu, `POST api/StorefrontWidgets/catalog-sync` (sıraya alır). Mağaza bilgileri ortak Bilgi Bankası'ndadır (`api/KnowledgeBase`).
- **Sipariş tamamlama** (`Migrations/Storefront/2026-12-12/AddStorefrontCheckout.sql`; `StorefrontCheckoutService`): sepet
  kartındaki "Siparişi tamamla" (`start_checkout`) eksik ilk adımın kartını döner: `customer_form` (`save_customer`) →
  widget ayarı açıksa `phone_verification` (`verify_phone` / `resend_code`) → `address_form` (`save_address`; sitede kayıtlı adres varsa önce `saved_addresses`) →
  `payment_options` (`select_payment`) → `order_summary` (`confirm_order` + `confirmationKey`; `edit_customer` /
  `edit_address` / `edit_payment`) → `order_result` (sent / pending / failed). Kartla ödeme açıksa `payment_options` en başta sorulur;
  kart seçilirse `site_checkout` ile sohbetteki adımlar biter. Adres ve ödeme sepette
  (`StorefrontCarts.ShippingAddressId` / `BillingAddressId` = teslimat, `PaymentMethodCode`), doğrulama oturumda tutulur.
  - Müşteri cep telefonuyla tanınır (`StorefrontCustomerService`): kayıtlı numarada aynı müşteri kullanılır, ad / e-posta son
    girilen olur; e-posta başka müşterideyse bu müşteriye taşınır. Formlar yalnız bu oturumda girilenle doldurulur
    (sitedeki üyeden tanınan müşteri için "Sitedeki üyeyi tanıma").
  - Ticimax: müşteri kaydedilince (doğrulama açıksa koddan sonra) üye, adres kaydedilince adres sitede açılır
    (`IStorefrontOrderGateway` → `TicimaxStorefrontOrderGateway`; önce `SelectUyeIdByMailOrTel`, yoksa `SaveUye`); hata olursa
    onayda yeniden denenir. Karşılıklar `StorefrontCustomerSources` / `AddressSources`. Log `ExtensionRequestLogs`'a kişisel
    veri yazmaz.
  - Telefon doğrulama (`StorefrontPhoneVerificationService`): şirketin SMS eklentisiyle (`ISmsSenderService`) 6 haneli kod,
    5 dk geçerli, kod başına 5 deneme, oturumda en fazla 3 gönderim; yalnız özeti saklanır.
  - Ödeme (`StorefrontPaymentMethodService`): aktif yöntemler; eklenti eşlemesinde `IsEnabled = 0` olan sunulmaz, eşleme
    yoksa Ticimax varsayılanı (1 Havale, 2 Kapıda Nakit, 3 Kapıda Kredi Kartı). Havalede widget'ın `BankTransferInfo`'su gösterilir.
  - **Kapıda ödeme ücreti ve üst limiti** (`Migrations/Storefront/2026-12-14/AddStorefrontCashOnDeliveryFees.sql`, API'den önce
    çalıştırılır; `StorefrontCashOnDeliveryRules`): eşlemede `MaxOrderAmount` ve `FeeTiersJson`; Ayarlar → Ödeme Yöntemleri bölümünden
    girilir, siteden okunmaz (Ticimax servisi vermez). İkisi de ürün toplamına göredir, uçlar dahildir; ortak sınır alttaki
    aralığındır (0-900 ve 900-1.885'te 900 TL → ilk ücret), aralıklar bitişik olmalıdır, dışında kalan tutardan ücret alınmaz.
    Limiti aşan sepette yöntem sunulmaz (ödeme kartının `Notice`'ı nedenini yazar), seçim / özet / onay `STOREFRONT_168` verir.
    Ücret özette ayrı satırdır, `StorefrontOrders.PaymentFee`'ye yazılır, `GrandTotal`'e dahildir ve özet anahtarına girer. Ticimax'e
    `Odeme.KapidaOdemeTutari` olarak gider, `Odeme.Tutar` ücret dahil toplamdır. Kayıtta `CashOnDelivery` gelmezse ayar değişmez.
    Asistan ücreti Bilgi Bankası'ndan değil bu ayardan söyler.
    Ticimax'e ödeme durumu havalede "Onay Bekliyor", kapıda ödemede "Onaylandı" yazılır
    (`PaymentStatusOf`); onaysız kapıda ödeme satırını Sipariş Takip & İade kapıda ödeme saymaz.
  - Onay (`StorefrontOrderPlacementService`): stok ve fiyat "Siparişi tamamla"da (`start_checkout`; form ve SMS kodundan
    önce), özet gösterilirken ve onay anında Ticimax'ten okunur (`CheckStockAsync`); stok kontrolü olmadan sipariş
    gönderilmez. "Siparişi tamamla"da sepet değiştiyse forma geçilmez, `Changes` dolu sepet kartı döner. Okunamazsa `STOREFRONT_133` (ürün tükenmiş sayılmaz, sepet değişmez); değiştiyse
    ya da `confirmationKey` güncel özetle eşleşmiyorsa güncel özet döner; hepsi tükendiyse nedeniyle boş sepet kartı döner.
    Özet kartı kontrolün anını (`StockCheckedDate`) ve değişenleri (`Changes`) taşır, widget ikisini de yazar. Sepet başına tek sipariş kaydı
    (`CartId` / `IdempotencyKey` tekil): önce `Sending` yazılır, sonra gönderilir; kesin red `Failed` (tekrar denenebilir),
    sonucu belirsiz hata `Sending` kalır ve tekrar gönderilmez (pending).
  - **Kargo ücreti** (`Migrations/Storefront/2026-12-15/AddStorefrontShippingFee.sql`, gömülü `StorefrontShippingFee.Fields.sql`;
    `StorefrontShippingFeeRules`): `StorefrontWidgets.ShippingFee` (KDV dahil) ve `FreeShippingMinTotal`; Ayarlar → Sipariş ve Stok →
    Kargo ücreti'nden girilir (`SaveStorefrontWidgetRequest.Shipping`), siteden okunmaz. Ücretsiz kargo sınırı kupon indirimi düşülmüş
    ürün toplamına göredir, sınır dahil ücretsizdir. Ücret özette ayrı satırdır (`ShippingFee`: ücret girilmemişse null, sınır
    aşıldıysa 0 → "Ücretsiz"), `StorefrontOrders.ShippingTotal`'a yazılır, `GrandTotal`'e dahildir ve özet anahtarına girer.
    Ticimax'e `KargoTutari` (KDV dahil; Ticimax toplamı `ToplamTutar + ToplamKdv + KargoTutari` verir), ikas'a "Kargo" satırı olarak
    gider. Kartla ödemede sipariş sitede verildiği için kargoyu site ekler. Asistan kargo ücretini Bilgi Bankası'ndan değil bu
    ayardan söyler. Kolonlar boş eklenir: var olan mağazada ücret kendiliğinden başlamaz.
  - Ticimax `SaveSiparis` tutarları KDV hariç ister: satır `Tutar` ve `UrunTutari` KDV hariç, `KdvTutari` / `UrunTutariKdv`
    ayrıca; sipariş toplamı ikisinin toplamıdır (KDV dahil fiyat gönderilirse KDV iki kez eklenir). Yalnız `Odeme.Tutar` KDV
    dahildir. Değişim siparişi (`TicimaxOrderExchangeProvider`) de aynı kuralla yazılır.
  - Ticimax `SaveSiparis` `ParaBirimi`'ne ISO kodu (`TRY`) ister; `TL` "Para Birimi Bulunamadı" ile reddedilir (sipariş
    listesi ise `TL` döner). Ticimax'in reddettiği sipariş `ExtensionRequestLogs`'ta başarısız (`IsSuccess = 0`) yazılır, ret
    metni `ErrorMessage`'tadır.
  - **Adres listeden seçilir** (`IStorefrontGeographyService`; `dbo.WmsQuarter`, 6 saat önbellek): widget ilçe ve mahalleyi
    `POST storefront-chat/address-options` `{publicKey, city, district?}` ile alır (iller script'te sabit), posta kodu
    mahalleden dolar. Yalnız mahallesi olan ilçeler döner (973 resmî ilçe); `WmsDistrict`'teki 48 eski adlı / tekrar
    eden ilçe (EYÜP, EMİNÖNÜ, büyükşehirlerde MERKEZ; eski adla gelen siparişler için durur) görünmez.
    `save_address` il / ilçe / mahalleyi listeye göre çözer ve listedeki yazımıyla saklar; bulunamazsa `STOREFRONT_130` il,
    `131` ilçe, `132` mahalle. Mahalle zorunlu değildir ("Mahallem listede yok"). Ticimax adresinde mahalle alanı yoktur:
    adres metninin başına yazılır (`StorefrontAddressText.FullLine`; metinde zaten varsa eklenmez), bizde ayrı durur
    (`StorefrontCustomerAddresses.QuarterName`).
- **Widget script'i** (`Presentation/Api/wwwroot/storefront/widget.js`, `{api}/storefront/widget.js`): siteye
  `<script src="https://hubapi.raftakip.com/storefront/widget.js" data-key="<PublicKey>" async></script>` ile eklenir
  (isteğe bağlı `data-api`; verilmezse script'in adresi). Bağımlılıksız düz JS, derleme adımı yok; görünüm Shadow DOM'da,
  sunucu metni yalnız `textContent` ile basılır, bağlantı / görsel yalnız http(s). Program.cs'te genel static files'tan
  önce `/storefront` için ayrı blok: `text/javascript; charset=utf-8` ve `Cache-Control: max-age=3600` (güncelleme en geç
  1 saatte yayılır). Token `localStorage` (`bgz-sf:<key>:token`), görünüm ayarı 10 dk önbellek, açık / kapalı
  `sessionStorage` (sayfa değişince sohbet açık kalır). Yalnız son asistan mesajındaki sepet / sipariş kartı kullanılabilir,
  öncekiler salt okunur olur. Telefonda (≤ 480px) tam ekran; masaüstünde başlıktaki düğmeyle tam ekrana geçilir
  (`sessionStorage` `full`, Esc / kapatma normale döndürür, "Sitede aç" ürün sayfasını normal boyutta açar; içerik
  ortada 880px, ürünler üçlü ızgara). Görünüm firma rengiyle (`accentColor`) gradyanlı başlık, asistan simgesi, mesaj saati
  ve gün ayırıcısı (sunucu tarihi UTC; eki yoksa `Z` eklenir), boş sohbette tanıtım; tasarım panelin kurumsal kurallarına
  bağlı değildir. Kart / işlem eklenirse widget'taki `CARD_RENDERERS` de güncellenir.
  **Düğmenin yeri** (`placeLauncher`): düğmenin duracağı alan `elementsFromPoint` ile ölçülür (saniyede bir, kaydırma ve
  boyut değişiminde); sitenin `fixed` / alta yapışan `sticky` öğesi varsa düğme ve balon onun üstüne kayar (`--sf-lift`),
  engel kalkınca iner. Ekranın %60'ından uzun öğe (perde) engel sayılmaz; yer bulunamazsa asıl yerinde kalır. Kaymışken
  sohbet penceresi köşeye oturur, düğme gizlenir (`sf-lifted`). Asıl yer / boyut `.sf-spot`'tan okunur: `.sf-launcher`'ın
  konumu değişirse `.sf-spot` da değişir.
  **Ürün detayı**: karttaki görsel / ad / "Ürünü İncele" sohbetin üstüne alttan açılır (`openDetails`; yazma alanı açıkta
  kalır): galeri (`imageUrls`, en fazla 10: `MaxCardImages`), varyant, `category` / marka, "Sepete ekle", "Sitede aç"
  (`productUrl`). Kart ile detay aynı seçimi paylaşır (`productChoice`). `category` / `imageUrls` 2026-12-12'den önceki
  kayıtlı kartlarda yoktur; o kartlarda yalnız `imageUrl` gösterilir. Detay açıkken yazılan mesaj `message`'a
  `productId` ile gider; ürün dizinden bulunur (`FindSummaryAsync`, yoksa yok sayılır) ve ziyaretçi mesajının
  `CardsJson`'ına `viewed_product` olarak yazılır. Asistan geçmişinde mesajın sonuna not olarak eklenir, widget'ta ve
  panelin Sohbetler ekranında mesajın altında görünür.
  **Ziyaretçinin sayfaları**: widget her mesajla sayfanın yolunu ve başlığını da gönderir (`message` `pagePath`, yalnız
  `location.pathname`; `pageTitle`). Sohbette açık ürün yoksa ürün bu yoldan dizinde bulunur (`FindByPagePathAsync`: adres aynıysa ya da
  son bölümü aynıysa; numaraya / ada göre tahmin edilmez, kategori sayfası yanlış ürüne eşlenmesin) ve aynı `viewed_product`
  kartı `isPage: true` ile yazılır. Asistan "bunun bedeni var mı" sorusunu o ürün için cevaplar, link istemez. Kart widget'ta
  gösterilmez, panelde "Bulunduğu sayfadaki ürün" yazar. Ürün sayfası değilse sayfa `page` kartı olarak yazılır (başlık + adres;
  adres hep mağazanın alan adına kurulur: `StorefrontDomainRules.PageUrl`). Panelin önizlemesinde sayfa yazılmaz. Sohbetin
  başladığı ve sürdüğü sayfalar bu kartlardan çıkarılıp talimata eklenir (`StorefrontPageTrail`); ayrı kolon yoktur.
  **Fotoğraf**: `config.canSendPhoto` açıksa yazma alanında fotoğraf düğmesi çıkar; görsel tarayıcıda en fazla 1280 px JPEG'e
  küçültülür, yazı zorunlu değildir. Mesajda `photo` kartı olarak (yazının üstünde), panelin Sohbetler ekranında da görünür.
  **"Mesajlar" ekranı**: ziyaretçinin bu tarayıcıdaki sohbetleri (`localStorage` `bgz-sf:<key>:chats`: token, başlık, son
  mesaj, okunmamış; en fazla 20). Ayrı uç yoktur: sohbet `session`'a kendi token'ı verilerek açılır, diğer sohbetlerin
  temsilci mesajına liste açılınca `history` (after) ile bakılır (en yeni 8 sohbet, en sık 60 sn). Telefon
  doğrulanmadığı için sunucudan telefona göre sohbet listesi verilmez. Listeden silme yalnız tarayıcıdandır.
  Pencere, sekmede ilk açılışta önceki sohbet varsa listeyle, yoksa doğrudan sohbetle açılır (`sessionStorage` `view`).
  Panelden silinen mesaj yoklama cevabındaki `recent` ile bulunur (`Ids` = duran son `HistoryLimit` mesaj, `Since`): ekranda
  olup listede olmayan mesaj kaldırılır (`removeDeleted`).
  Temsilci mesajı için `history`'yi `after` (son mesaj tarihi) ile yoklar: pencere açıkken 5 sn, kapalıyken 20 sn (sekme
  gizliyken ya da istek sürerken yoklamaz; mesaj `id` ile tekilleşir). `operator` mesajı "Müşteri Temsilcisi" etiketiyle
  basılır (`sf-msg-operator`, asistan sayılmaz; son asistan kartı kullanılabilir kalır), pencere kapalıyken simgede
  okunmamış sayısı (`sf-badge`) çıkar. Oturum geçersizse (STOREFRONT_101 / 102) yoklama durur, sonraki gönderimde başlar.
  Panelin "Bu Sayfada Dene" önizlemesi script'e `data-preview` ekler (ayar önbellekten okunmaz) ve sayfadan çıkarken
  `window.__bgzStorefrontChat.destroy()` çağırır; panel adresleri `Cors:AllowedOrigins`'te olduğu için izinli sayılır.
- **Panel ekranları** (client `views/storefront`; ekrandaki uygulama adı **Web Sitesi AI Asistanı**): `/storefront/settings`
  (widget ayarı + kurulum kodu + ürün dizini + "Yapay Zekâ" bölümünde model),
  `/storefront/knowledge` (Bilgi Bankası, ortak sayfa `views/knowledge-base`),
  `/storefront/conversations` (Sohbetler, aşağıda).
  Ödeme eşlemesi (Ayarlar'ın Ödeme Yöntemleri bölümü, `/storefront/settings?section=payment`; aynı Kaydet düğmesi önce bunu,
  sonra widget ayarını gönderir): `StorefrontPaymentMethodsController` (`api/StorefrontPaymentMethods`) `GET` / `POST save`
  (`IStorefrontPaymentSettingsService`); eşleme widget'ın eklentisi içindir (widget yoksa STOREFRONT_002), en az bir yöntem
  açık kalmalı (015), `ExternalPaymentType` 0 = platformun varsayılanı. Menü: `Migrations/Storefront/2026-12-12/AddStorefrontMenus.sql`
  (başlık "Web Sitesi AI Asistanı"; roller Sistem Yöneticisi, Şirket Yöneticisi ve "Web Sitesi AI Asistanı").
- **Sohbetler** (panel, client `views/storefront/conversations`; `/storefront/conversations?id=<SessionId>` tek sohbeti açar,
  push bildirimleri bu adrese gider): `StorefrontConversationsController` (`api/StorefrontConversations`, yetki ister, hepsi
  `POST`, şirket kullanıcıdan, başka şirketin oturumu STOREFRONT_019) → `IStorefrontConversationService`: `list` (sayfalı;
  `Tab` all / online / waiting / unread / ordered / rated + sekme sayıları, `Search` müşteri adı / iletişim adresi (≥ 4 rakam
  telefon) / dış sipariş no / mesaj içeriği, `StartDate` / `EndDate` Türkiye günü, son mesaj tarihine göre; **telefonunu
  bırakıp hiç yazmayan ziyaretçi de listelenir** (2026-12-17, kullanıcı kararı; tarihi sohbetin açıldığı andır, son mesaj alanları
  null, okunmamış sayılmaz), yalnız pencereyi açıp kapatan listelenmez: kural `StorefrontChatSession.IsListed`, Inbox da onu
  kullanır), `detail`
  (son 500 mesaj, müşteri, açık sepet, siparişler), `read` (okunmamışı sıfırlar), `send` (temsilci mesajı: en fazla 2000
  karakter (021), süresi dolan oturuma yazılmaz (020), AI açıksa durdurur), `delete-message` (`Id` + `MessageId`: kim yazdıysa yazsın mesajı
  kalıcı siler, özet kolonlarını kalan son mesaja göre yeniden yazar, `state` bildirimi gönderir; mesaj yoksa 025; fotoğrafın
  dosyası silinmez), `ai` (`IsAiPaused`). Oturumda özet kolonları
  (`Migrations/Storefront/2026-12-12/AddStorefrontConversations.sql`): `IsAiPaused` / `AiPausedByUserId` / `AiPausedDate`,
  `LastMessageDate` / `LastMessagePreview` (200) / `LastMessageRoleCode`, `UnreadCount` (ziyaretçi mesajında artar),
  `LastSeenDate` (widget isteklerinde en fazla 30 sn'de bir yazılır; çevrimiçi = son 90 sn). Kurallar tek yerde:
  `StorefrontConversationRules` (`ApplyMessage` her yeni mesajda özet kolonlarını günceller; mesaj yazan her yol bunu
  çağırır). AI durdurulmuş oturumda `StorefrontChatService` ziyaretçi mesajını kaydeder, AI'yı çağırmaz. "Cevap bekleyen"
  = AI durdurulmuş + son mesaj ziyaretçinin. Canlı: `StorefrontChatHub` (`/hubs/storefront-chat`, `Admin` politikası,
  bağlanan kullanıcı `storefront_{companyId}` grubuna) üzerinden `StorefrontChatActivity` olayı (`SessionId`, `Kind`
  message / state / seen, `Message`, `VisitorReadDate`); gönderen `IStorefrontChatNotifier` (`StorefrontChatNotifier`, hata loglanır, akışı bozmaz).
  **Görüldü bilgisi** (`Migrations/Storefront/2026-12-13/AddStorefrontVisitorRead.sql`): `StorefrontChatSessions.VisitorReadDate`
  ziyaretçinin gördüğü son cevabın tarihidir; mesaj başına kayıt yoktur, `CreatedDate` <= bu tarih olan AI / temsilci mesajı
  görülmüştür. Widget sohbet ekranda açıkken `history` isteğinde `readUntil` ile bildirir (`AdvanceVisitorRead`: geri
  alınmaz, şimdiden ileri olmaz), ilerleyince panele `seen` olayı gider. Eski oturumda null = bilinmiyor; panel bir şey yazmaz.
  **Sohbet puanı** (`Migrations/Storefront/2026-12-13/AddStorefrontRating.sql`): ziyaretçi `POST storefront-chat/rate`
  `{score 1-5, comment?}` ile puan verir → `StorefrontChatSessions.RatingScore` / `RatingComment` (500) / `RatedDate`. Sohbet
  başına tek puandır, yeniden verilirse öncekinin yerine geçer; mesaj olarak yazılmaz, AI görmez. Kodlar `STOREFRONT_140`
  (aralık), `141` (sohbete henüz yazılmamış). `session` cevabında `Rating` döner. Kartı widget ne zaman göstereceğine kendisi
  karar verir: sipariş alınınca ya da son hareketten 3 dk sonra (`isIdle`; sipariş formu açıkken sorulmaz), kapatılırsa o
  sohbette bir daha kendiliğinden çıkmaz (`chats` kaydında `ratingOff`), başlıktaki yıldızla her zaman açılır. Panelde puan
  detayda ve satırda; `rated` sekmesinde `RatingAverage` süzülen sohbetlerin ortalamasıdır. Puan gelince `state` olayı gider.
  **Cevap değerlendirme** (`Migrations/Storefront/2026-12-13/AddStorefrontMessageFeedback.sql`, API'den önce çalıştırılır):
  ziyaretçi AI cevabının altındaki Yeterli / Yetersiz ile `POST storefront-chat/feedback` `{messageId, isLiked}` gönderir →
  `StorefrontChatMessages.IsLiked` (null değerlendirmeyi kaldırır). Yalnız o oturumun asistan mesajı (`STOREFRONT_142`); AI
  görmez. Widget düğmeleri açılış mesajında ve düğme işleminin sonucunda (sepet, sipariş adımı kartları) göstermez
  (`canRate`). Panelde mesajın altında, satırda `DislikedCount`, `disliked` sekmesinde. Değişince `state` olayı gider.
  **Atama ve arşiv** (`Migrations/Storefront/2026-12-13/AddStorefrontAssignmentAndArchive.sql`, API'den önce çalıştırılır):
  `assignees` (`GET`; şirketin engelli olmayan kullanıcıları), `assign` (`{id, assigneeId}`; null atamayı kaldırır, listede
  olmayan kullanıcı `STOREFRONT_041`), `archive` (`{id, isArchived}`). Oturumda `AssignedUserId` / `AssignedByUserId` /
  `AssignedDate`, `IsArchived` / `ArchivedByUserId` / `ArchivedDate`; ikisi de `state` olayı gönderir. Atama yalnız bilgidir
  (AI'yı durdurmaz, cevap yazmayı kısıtlamaz); `mine` sekmesi oturumdaki kullanıcıya atananlardır. Arşivdeki sohbet yalnız
  `archived` sekmesinde listelenir ve sayılır (puan ortalaması dahil); `ApplyMessage` temsilci dışındaki mesajda arşivden çıkarır.
  **Temsilci araçları** (`Migrations/Storefront/2026-12-13/AddStorefrontConversationTools.sql`, API'den önce çalıştırılır):
  `send` `replyToMessageId` (alıntı; yalnız aynı sohbetin mesajı, `StorefrontMessageQuotes`) ve `clientMessageId` alır
  (mesajın kimliği olur; aynı değerle yeniden gönderilen ikinci kez yazılmaz). `send-file` (multipart) dosya gönderir:
  `IStorefrontChatAttachmentService` uzantıya ve dosyanın başındaki baytlara bakar, en fazla 25 MB
  (`StorefrontChatOptions.MaxAttachmentBytes`); kart `attachment`. Yeni tür hem `AllowedTypes`'a hem client'taki
  `STOREFRONT_ATTACHMENT_EXTENSIONS`'a eklenir. `typing` iki yönlüdür ve kaydedilmez: ziyaretçininki panele `typing` olayı
  olarak gider, temsilcininki bellekte (`IStorefrontTypingTracker`, 8 sn) durur ve `history` cevabında döner. `pin` / `mute`
  / `unread` / `block` / `set-labels` şirkette ortaktır, kişiye özel değildir (`StorefrontConversationService.Flags.cs`).
  Sessizde yeni mesaj bildirimi gitmez, sipariş bildirimi gider. Engelliye temsilci de yazamaz (`STOREFRONT_047`); `block`
  numarayı engelli numaralar listesine yazar / listeden çıkarır (aşağıda). Etiketler
  `labels` (`save` / `delete`), `IsList` olan panelde solda listedir; hazır cevaplar ortak
  `CannedAnswersController`'dadır (uygulama `STOREFRONT_ASSISTANT`).
  **Engelli numaralar** (`Migrations/Storefront/2026-12-14/AddStorefrontBlockedPhones.sql`; API'den önce, yayından sonra bir
  kez daha çalıştırılır: eski API sohbetten engelleneni listeye yazmaz): `dbo.StorefrontBlockedPhones` (şirkette tekil
  `Phone`, `Note`) telefon engelinin tek kaynağıdır; `StorefrontChatSessions.IsBlocked` ondan türer ve yalnız
  `IStorefrontBlockedPhoneService` ile (bir de telefon yazılınca `ApplyPhoneBlockAsync`'te) değiştirilir.
  `StorefrontBlockedPhonesController` (`api/StorefrontBlockedPhones`, yetki ister): liste, `add` `{phone, note}`
  (`STOREFRONT_077` zaten listede), `remove` `{id}` (`STOREFRONT_078`). Hiç yazmamış numara da eklenir. Numaranın sohbetleri:
  başında o telefon yazılan ya da müşterisinin cebi o olan oturumlar; ekleme hepsini kapatır, kaldırma açar (oturumun öteki
  numarası hâlâ listedeyse engel sürer). Telefonu bilinmeyen sohbette `block` yalnız o oturumu kapatır; o kişi yeni sohbet
  açarak aşabilir. Listedeki numara yazılınca `storefront-chat/phone` `IsBlocked` döner; telefon sohbetten önce
  istenmiyorsa numara kart formunda (sipariş, haber ver, sipariş durumu) yakalanır (`EnsurePhoneAllowedAsync`). `Note`
  ziyaretçiye dönmez.
  **Sohbete yalnız resim ve PDF gönderilir; başka türde dosya gönderen engellenir** (kullanıcı kararı, 2026-12-17;
  `IStorefrontFileGuardService`): numarası nedeniyle (dosyanın adı) engelli numaralara yazılır, `CreatedByUserId` boştur. Tür
  addan değil ilk baytlardan anlaşılır (`StorefrontFileSignature`); HEIC, GIF gibi gösterilemeyen ya da bozuk resimde
  engellenmez, yeni biçim oraya eklenir. Widget resim olarak açamadığı dosyanın yalnız adını ve ilk 12 baytını
  `storefront-chat/file`'a gönderir (sohbet, tahmini görsel ve iade formu); `message` ve `action` ile gelen fotoğraflar da aynı
  denetimden geçer, sohbete yeni fotoğraf alanı eklenirse `GetPhotos`'a yazılır. Sesli mesaj dosya sayılmaz.
  **Ziyaretçinin PDF'i** (örn. havale dekontu): `message` isteğinde `document` (base64) + `documentName`, `attachment` kartı olarak
  saklanır (`StoreDocumentAsync`; 10 MB, sohbette 10 belge: `StorefrontChatOptions`; `STOREFRONT_266-268`). Düğmesi fotoğrafla
  ortaktır, mağaza fotoğrafı kapattıysa PDF de gönderilemez. Asistan içeriğini okumaz, yalnız ulaştığını söyler (`DescribeCards`).
  **Mesaj işlemleri** (`Migrations/Storefront/2026-12-13/AddStorefrontMessageFeatures.sql`, AddStorefrontConversationTools'tan
  sonra, API'den önce çalıştırılır): `StorefrontMessagesController` (`api/StorefrontMessages`, yetki ister) →
  `IStorefrontMessageService`: `reaction` (temsilci yalnız ziyaretçinin, ziyaretçi `storefront-chat/reaction` ile yalnız cevabın
  mesajına; emojiler `StorefrontReactions`, aynısı client'ta `STOREFRONT_REACTIONS` ve widget'ta), `edit` (yalnız yazan kişi;
  sesli mesajın metni düzenlenmez), `star`, `forward` (en fazla 5 sohbet; sepet / form gibi kartlar gitmez, hedefte AI durur),
  `product` (temsilcinin ürün kartı; fiyat ve stok siteden canlı), `voice`, `link-preview`. Mesajı değiştiren uç panele
  `message_changed` olayı gönderir; widget değişikliği yoklarken son mesajlardan öğrenir. `DeliveredDate` / `ReadDate` mesaj
  başınadır (`delivered` / `seen` olayı), eski mesajda null = saati bilinmiyor.
  **Toplu işlem**: `bulk` ve `export` (1-100 sohbet, `IStorefrontConversationBulkService`); yeni işlem `Actions` sözlüğüne eklenir,
  uygulanamayan sohbet diğerlerini durdurmaz. Excel / metin dosyasını client üretir.
  **Sesli mesaj**: ziyaretçi ve temsilci en fazla 120 sn (`StorefrontChatOptions.MaxVoiceSeconds`); tür ilk baytlardan anlaşılır
  (WebM / MP4 / OGG). Kayıt saklanır (`voice` kartı), yazıya dökülmüş hâli mesajın metnidir, AI onu okur. Yazıya dökme
  `ISpeechToTextService` (OpenAI anahtarı ister); anahtar yoksa temsilcininki yazısız gider. İstek kaynağı `storefront-voice`,
  maliyeti sohbetin harcamasına yazılır.
  **Bağlantı önizlemesi**: `IStorefrontLinkPreviewService` yalnız mesajdaki ilk http(s) adresini okur; `StorefrontPublicHttpHandler`
  iç ağ adreslerine (yönlendirmeyle gelinen dahil) bağlanmaz, bu istemci dışında dış adres açılmaz. Panel ziyaretçinin
  bağlantısını ancak temsilci isteyince önizler. Konum, kişi kartı ve çıkartma kartları yalnız gösterilir; gönderen kanal henüz yoktur.
  **Bilgi Bankası önerisi**: `suggest-knowledge` `{ids}` (1-20 sohbet, `STOREFRONT_042`) seçilen sohbetleri mevcut bilgi
  kayıtlarıyla AI'a inceletir (`IStorefrontKnowledgeSuggestionService`, talimat ve çıktı çözümü `StorefrontKnowledgePromptBuilder`;
  model uygulamanın AI Ayarları'ndan). Hiçbir şey kaydetmez: panel onaylanan öneriyi `KnowledgeBase/create` ile ekler. Öneri
  `answer` (yalnız temsilcinin söylediği bilgi) ya da `missing` (cevabı olmayan konu; metni kullanıcı yazar) türündedir;
  asistanın ve ziyaretçinin sözü doğrulanmış bilgi sayılmaz. İstek kaynağı `storefront-knowledge`; `SourceRecordId`
  yazılmaz (yazılırsa sohbet başına harcama sınırından düşer).
  **Bilgi Bankası'nı siteden doldurma** (client Bilgi Bankası → "AI ile Yap"): `POST api/StorefrontSiteKnowledge/suggest`
  `{url}` (`IStorefrontSiteKnowledgeService`) yazılan sayfayı, sitenin bilgi sayfalarını ve ana sayfayı okuyup AI'a kayıt
  hazırlatır; hiçbir şey kaydetmez, onaylananlar `KnowledgeBase/create` ile eklenir. Kod `SiteKnowledge/` klasöründedir:
  - **Okuma asistanın çalışma şekline göredir** (`StorefrontSiteReadProfile.For(widget.AssistantMode)`): mağaza 18 sayfa / 20 kayıt,
    hizmet ve yazılım 30 sayfa / 30 kayıt. Talimatın konusu ve aranan bilgiler `StorefrontSiteKnowledgePrompt.Subjects`'tedir; sayfa
    metni sayfalara eşit paylaştırılır (kısa sayfa bütün kalır).
  - `StorefrontSiteReader` sayfaları menüden ve site haritasından bulur (`/sitemap.xml` boşsa robots.txt'teki `Sitemap:` satırları,
    sonra `/sitemap_index.xml`); hangi sayfanın okunacağı `StorefrontSitePageRules`'tedir (mağaza `StoreTopics`, hizmet / yazılım
    `BusinessTopics`; yeni konu oraya eklenir). Site yalnız `StorefrontPublicHttpHandler`'lı istemciyle açılır; okuma en çok 45 sn
    sürer, süre dolunca o ana kadar okunanlarla devam edilir. Yalnız tarayıcıda çizilen (SPA) sitede metin az çıkar.
  - `StorefrontSitePageParser` menü satırlarını (yalnız bağlantı) atar, telefon / e-posta bağlantısını ve Cloudflare'in gizlediği
    e-postayı metne yazar. Üst ve alt bölüm yalnız ana sayfanın metninde kalır.
  - Asistanın canlı okuduğu ya da ayardan aldığı bilgi (fiyat, stok, ödeme yöntemi, kapıda ödeme ücreti, IBAN) ve süreli kampanya
    yazdırılmaz. `conflict`: kayıtlı bilgiyle ya da sitenin kendi içinde uyuşmuyor; ekranda işaretsiz gelir. Kaynak adresi
    modelden alınmaz, sayfa numarasından bulunur. İstek kaynağı `storefront-site`; hatalar `STOREFRONT_082`–`085`.
  Menü: `Migrations/Storefront/2026-12-12/AddStorefrontConversationsMenu.sql` (tablo scriptinden sonra; "Sohbetler",
  başlığın en üstünde, roller `/storefront/settings`'ten kopyalanır).
- **Müşteriler ve Ürünler** (panel, salt okunur; client `/storefront/customers`, `/storefront/products`):
  `StorefrontCustomersController` (`POST list`, `detail`; `IStorefrontCustomerPanelService`) sohbette sipariş bilgisi giren
  müşterileri, adreslerini, siparişlerini ve sohbetlerini döner; başka şirketin müşterisi `STOREFRONT_022`. **T.C. kimlik
  numarası hiçbir panel cevabında dönmez.** Sipariş sayısı / tutarı yalnız siteye iletilen (`Sent`) siparişlerdir.
  `StorefrontProductsController` (`POST list`; `IStorefrontProductPanelService`) ürün dizinini yalnız asistanın bağlı olduğu
  eklenti için döner (stok süzgeci `in_stock` / `out_of_stock` / `passive`, kategori, marka, özet, tarama durumu); fiyat ve
  stok son taramadaki değerdir. Adlar `…PanelService`: sohbetin kendi müşteri / ürün servisleri ayrıdır.
- **Siparişler ve Taslak Siparişler** (panel, salt okunur; client `/storefront/orders`, taslaklar `?view=drafts`):
  `StorefrontOrdersController` (`POST list`, `detail`; `IStorefrontOrderPanelService`) sohbetten onaylanan siparişleri
  durumlarıyla döner (`sent` / `sending` / `failed`; başka şirketinki `STOREFRONT_023`). `StorefrontDraftOrdersController`
  (`POST list`, `detail`; `IStorefrontDraftOrderPanelService`) siparişe dönüşmemiş dolu sepetleri döner; ayrı tablo yoktur,
  kaynak `StorefrontCarts`'tır. Adım (`StorefrontDraftOrderStages`): `cart` yalnız sepet, `info` müşteri bilgisi girildi,
  `confirm` adres ve ödeme de seçili. Sipariş kaydı açılan sepet (`failed` olsa da) taslakta değil Siparişler'dedir.
  Sekme sayıları arama ve tarihe göre hesaplanır. Ortak okumalar `StorefrontOrderPanelReader`, arama / Türkiye günü
  kuralı `StorefrontPanelFilter`. Menü: `Migrations/Storefront/2026-12-13/AddStorefrontOrderMenus.sql`. Client'ta siparişler,
  taslaklar, iptaller ve haber bekleyenler tek ekrandadır, ayrı menü açılmaz; Taslak Siparişler ve Haber Bekleyenler menülerini
  `Migrations/Storefront/2026-12-15/MergeStorefrontOrderMenus.sql` kapatır (client yayınlandıktan sonra elle çalıştırılır). Haber
  Bekleyenler 2026-12-18'de yeniden ayrı ekran oldu (aşağıda).
- **Sitedeki Sepetler** (panel, salt okunur; client `/storefront/orders?view=carts`): `StorefrontSiteCartsController` (`POST list`;
  `IStorefrontSiteCartPanelService`) sitenin **kendi** sepetlerini döner, sohbeti kullanmayan ziyaretçilerinkiler dahil. Veritabanına
  yazılmaz; şirketin widget'ının bağlı eklentisinin sipariş uyarlayıcısı `IStorefrontSiteCartGateway`'i uyguluyorsa (Ticimax:
  `SiparisServis.SelectSepet`) siteden okunur, uygulamıyorsa `isSupported: false` döner. Aralık Türkiye günüdür (varsayılan son
  7 gün, en çok 31, `STOREFRONT_208`); okuma 3 dk önbellekte durur, `fresh` (başlıktaki Yenile) yeniden okur. Siteye
  ulaşılamazsa `STOREFRONT_209`. Ürün görseli ve bağlantısı ürün dizininden (`StorefrontCatalogProducts`) gelir, yoksa sitenin
  görseli. Ticimax'in sayfa numarasının 0'dan mı 1'den mi başladığı belgelenmemiştir: uyarlayıcı 0'dan okur, sepetleri
  kimliğiyle tekilleştirir, en çok 11 sayfa okur (`isTruncated`). Fiyat KDV hariç gelir, orana göre KDV eklenir.
- **Haber Bekleyenler** (panel, salt okunur; client `/storefront/product-alerts`, kendi menüsü `MenuUrls.StorefrontProductAlerts`;
  2026-12-15 – 2026-12-18 arası Siparişler'in sekmesiydi, kullanıcı isteğiyle yeniden ayrıldı): `StorefrontProductAlertsController`
  (`IStorefrontProductAlertPanelService`) `StorefrontStockAlerts` ve `StorefrontPriceAlerts` kayıtlarını döner; tür istekte
  `type` (`stock` / `price`). `POST list` istekler ve durum sayıları (`waiting` / `sent` / `failed` / `expired`; `sending`
  bekleyenle sayılır), `POST products` yalnız bekleyenlerin ürün özeti (kişi = farklı numara / adres, en çok beklenen önce). Stok ve
  fiyat dizindeki son taramanındır (`StorefrontProductAlertCatalogReader`). Menü: `Migrations/Storefront/2026-12-14/AddStorefrontProductAlertsMenu.sql`;
  `2026-12-18/SplitStorefrontProductAlertsMenu.sql` menüyü yeniden açar (client + API yayınından hemen sonra elle).
  - **Rapor** (`POST report`, `IStorefrontProductAlertReportService`; iki tür birlikte, dönem Türkiye günü, varsayılan son 30 gün):
    dönemde bırakılan istek ve farklı telefon, dönemde giden haber SMS'i ve istekten SMS'e ortalama süre, SMS'ten sonra gelen sipariş
    ve ciro, bugün bekleyen istek / ürün, tür başına aynı sayılar, dönemin isteklerinin bugünkü durumu, günlük istek / SMS, en çok
    istenen 10 ürün ("SMS" sayıları e-postayla gidenleri de sayar; e-postalı istekte sipariş yalnız isteğin kendi sohbetinden bulunur).
    **Sipariş telefonla bulunur:** haber SMS'i giden numarayla yazılan (ya da doğrulanan) sohbetlerin, SMS'ten sonraki
    `StorefrontAttributionCodes.WindowDays` günde verilen siparişleri (sohbette verilen `StorefrontOrders` ya da sitede verilip sohbete
    bağlanan `StorefrontAttributedOrders`; sitedekinde ön sipariş / iptal / iade sayılmaz); sohbetle eşleşmeyen site siparişi görülmez.
- **Sipariş kaynağını firma seçer, varsayılanı "BGZHUB"dur** (`StorefrontWidgets.OrderSourceName`, boşsa
  `IStorefrontOrderGateway.DefaultOrderSource` → Ticimax `SiparisKaynagi`; panel Ayarlar → Sipariş ve Stok). API Nebim'e
  sipariş yazmaz: sipariş Nebim'e Ticimax üzerinden gider. 2026-12-13'ten önceki siparişler "Web"dir.
  - Ticimax kaynak listesi vermez: `GET StorefrontWidgets/order-sources` seçenekleri sitenin son siparişlerinden çıkarır
    (90 gün, en fazla 300 sipariş; pazaryeri siparişleri hariç). Firma listede olmayan bir ad da yazabilir (en fazla 50).
  - E-Ticaret SMS tanımadığı kaynağa SMS göndermez; firmanın seçtiği kaynağı bu ayardan okuyup asistanın kaynağı sayar
    (`OrderSmsKnownChannelReader`). Varsayılan ad değişirse `OrderSmsProviderChannels`'a da eklenir (örnek:
    `Migrations/OrderSms/2026-12-13/AddBgzhubOrderSmsChannel.sql`).
  - Kolon: `Migrations/Storefront/2026-12-14/AddStorefrontOrderSource.sql` (gömülü, `AppSchemaInstaller` API açılırken kurar).
- **ikas ve ürün danışmanı** (2026-12-13, kullanıcı 1. aşamayı onayladı): ikas sitesinde asistan ürünü bulur, anlatır ve
  sitedeki sayfasını açar. Sipariş alma 2026-12-14'te yazıldı, ikas'ta varsayılan kapalıdır (aşağıda).
  - **Sohbetten sipariş iki koşula bağlıdır:** platformun `IStorefrontOrderGateway`'i vardır (`Find` / `FindAsync`, panelde
    `CanOrder`) ve firma açmıştır (`StorefrontWidgets.IsOrderEnabled`). İkisine birlikte `FindForOrderingAsync(widget)` bakar; sohbet,
    asistan, ödeme yöntemleri, üye arama ve sepet hatırlatması onu kullanır. Yoksa "Sepete ekle" yerine "Sitede aç" çıkar, asistan
    `AppendAdvisorRules` ile çalışır ve `view_cart` aracını almaz, sohbet işlemleri `STOREFRONT_144` verir, sitedeki üye aranmaz.
    Verilmiş siparişin takibi (havale, sipariş durumu) anahtar kapansa da sürer. Kapatılınca sepet / kupon / havale ayarları silinmez.
  - Ürün okuma: `IkasStorefrontCatalogProvider` → `IIkasService.GetSiteProductsAsync` / `GetSiteProductAsync`
    (`IkasService.Site.cs`). Görünürlük, fiyat listesi ve depolar ikas'ın STOREFRONT satış kanalından gelir (birden çoksa ilki;
    kanalda depo yoksa bütün depolar). Ürün adresi `/{slug}`, görsel `cdn.myikas.com/images/{merchantId}/{imageId}/image_1080.jpeg`
    (küçüğü `image_360`). Okunamayan cevap boş liste değil hatadır.
  - `ExtensionDefinitions.Code` `İkas` yazılı olabilir; `StorefrontReferenceRepository` kodu normalize edip döner.
  - **Canlı ikas mağazasında henüz denenmedi**: görsel adresindeki `merchantId`'nin `getMerchant.id` olduğu ve mağaza / satış
    kanalı okuma izni ilk taramada kontrol edilir.
  - KDV oranı 0 döner (ürün listesinde yok); paket (BUNDLE) ürünün stoğu ayrıca ele alınmamıştır.
- **ikas'ta sipariş alma** (`IkasStorefrontOrderGateway` → `IIkasService.CreateOrderAsync`, `IkasService.Order.cs`,
  `createOrderWithTransactions`; kolon `Migrations/Storefront/2026-12-14/AddStorefrontOrderEnabled.sql`, gömülü,
  `AppSchemaInstaller`: kolon ilk eklenirken ikas widget'ları kapalı, Ticimax açık başlar):
  - Yeni platformun farkı gateway'in özellikleridir (`IsEnabledByDefault`, `UsesPlatformCodes`, `CanReadMemberOrders`,
    `AcceptsNewOrderSource`, `IStorefrontOrderCancelGateway`, kupon / sipariş geçmişi okuyucuları). Panel neyi göstereceğini
    `StorefrontSourceFeatures`'tan alır; serviste ya da panelde platform koduna göre `if` yazılmaz.
  - Ayar ekranı her platformda çalışmayan ayarın yanına "Yalnız Ticimax" gibi yazar, bağlı sitede olmayanları bölümün sonunda
    listeler; ikisi de widget yanıtının `Platforms`'undan (`DescribePlatforms`) gelir. Yalnız bazı platformlarda çalışan yeni ayar
    `StorefrontPlatformResponse`'a alan, client'ta `views/storefront/settings/platforms` tablosuna satır olarak eklenir.
  - Açılırken `EnsureReadyAsync` ikas'ı canlı okur: sipariş yazma izni (`WRITE_ORDERS`, `STOREFRONT_193`), STOREFRONT satış kanalı
    (`194`), açık ödeme yöntemleri (`195`), ulaşılamama (`196`). Ödeme Yöntemleri'nde yeni yöntem açılırken de çalışır.
  - **ikas ödeme yöntemleri `listPaymentGateway`'den okunur** (tür `paymentMethodType`); açık yöntemlerin hepsi mağazada tanımlı
    olmalıdır. Siparişlerden aranmaz: ödeme türüne göre `listOrder` büyük mağazada (Void) zaman aşımına düşüyor, sipariş alma
    açılamıyordu (2026-12-14). Yalnız havale ve kapıda ödeme vardır; sipariş **ödenmemiş** (WAITING) yazılır. Kartla ödeme yoktur.
  - **`transactions[].amount` tahsil edilmiş tutardır, siparişin toplamı yazılmaz:** toplam yazılınca ikas siparişi PAID açtı
    (ilk gerçek sipariş, 2026-12-14). Para alınmadığı için 0 gönderilir (`CollectedAmount`); liste boş bırakılamaz, girdide durum
    alanı yoktur. 0'ın WAITING verdiği gerçek mağazada henüz görülmedi.
  - Üye ve adres ayrıca açılmaz, ikas siparişle birlikte bulur ya da açar. Kapıda ödeme ücreti ayrı alan olmadığı için kargo
    satırı, indirim sipariş düzeltmesi olarak yazılır. Sipariş kaynağı ikas satış kanalıdır.
  - ikas'ın toplamı müşterinin onayladığından farklıysa ya da sipariş ödenmiş görünüyorsa sipariş geçerli sayılır, uyarı
    `StorefrontOrders.ErrorMessage`'a ve bildirime yazılır, havale takibi başlatılmaz.
  - Cevabı alınamayan istek yeniden gönderilmez (sipariş açılmış olabilir); ikas'ın açıkça reddettiği (`IkasRequestRejectedException`)
    başarısız sayılır.
  - Erişim anahtarı önbelleği mağaza + anahtar ile tutulur; birden çok ikas hesabı birbirinin anahtarını kullanmaz.
  - Gerçek mağazada ilk sipariş açıldı (2026-12-14); ödeme durumu yanlıştı (yukarıda), düzeltmeden sonraki ilk siparişte ikas
    panelinden ödeme durumu, ödeme yöntemi, toplam, kargo satırı ve adres kontrol edilir. Sipariş ikas'ta API'ye bağlı özel
    uygulamanın satış kanalıyla görünür, gönderilen `salesChannelId` geçerli olmaz.
- **Shopify** (2026-12-16, 1. aşama; ürün okuma gerçek mağazada denendi, sohbet ve sepet denenmedi): ürün danışmanı + sepeti sitenin sepetine taşıma.
  Kartla ödemede müşteri sepetini sohbette hazırlar, "Siparişi tamamla" ürünleri Shopify'ın sepetine ekleyip sitenin ödeme
  sayfasını açar (adres, ödeme, kargo ücreti orada). **Havale / EFT ve kapıda ödemede sipariş sohbette verilir ve Shopify'a yazılır**
  (2026-12-22, kullanıcı kararı; gerçek mağazada denenmedi).
  - Ürün okuma: `ShopifyStorefrontCatalogProvider` → `IShopifyService.ExecuteGraphQlAsync` (Admin GraphQL). Sorgu maliyeti 1000
    puanı geçmesin diye istek başına 50 ürün (100 varyant + 20 görsel, 171 puan; 7.141 ürün ~1,5 dk) okunur, sayfa (100) birkaç istekle dolar; sonraki sayfanın
    imleci sağlayıcı örneğinde tutulur (tarama sayfaları sırayla, tek kapsamda okur; imleç yoksa baştan yürür). Kısıtlamada
    (`Throttled` / 429) 2-4-8-16 sn bekleyip yeniden dener. Ürün aktif ve Online Store'da yayımlıysa (`onlineStoreUrl`) satıştadır,
    adresi `/products/{handle}`, kimlikler GID'in sayısal kısmı (widget sepete bu varyant numarasıyla ekler). KDV oranı 0 döner.
    İzin: `read_products`, `read_inventory`.
  - `ShopifyStorefrontOrderGateway`: `SupportsSiteCheckout` açık, varsayılan kapalı (`IsEnabledByDefault`), üye / kayıtlı adres
    okumaz. Havale (`Havale / EFT`), kapıda nakit / kartla (`Kapıda Ödeme (Nakit)` / `(Kredi Kartı)`) yazılır; adlar Sipariş Takip
    & İade ve E-Ticaret SMS'in tanıdığı sözcükleri taşır. Sipariş `IShopifyOrderService.CreateOrderAsync` → Admin GraphQL `orderCreate`
    (izin `write_orders`; girdi tipi `OrderCreateOrderInput` bağlantının API sürümünde yoksa açılırken `STOREFRONT_274`):
    `financialStatus: PENDING`, `taxesIncluded: true` (vergi satırı gönderilmez, katalogda KDV 0), satırda `requiresShipping: true`
    (varsayılanı false), kargo + kapıda ödeme ücreti `shippingLines`, kupon `discountCode.itemFixedDiscountCode`, ödeme adı bekleyen
    `SALE` işlemiyle (`gateway`), kaynak etiket (`tags`, varsayılan "Sohbet asistanı"; `AcceptsNewOrderSource`), stok
    `DECREMENT_OBEYING_POLICY`, Shopify müşteriye mail atmaz. Müşteri telefonla, yoksa e-postayla aranır (`FindCustomerIdAsync`,
    8 sn), bulunursa `toAssociate`, bulunmazsa `toUpsert`; Shopify müşteriyi ya da ödeme satırını reddederse onlarsız bir kez daha
    gönderilir. Adres: ilçe `city`, il `provinceCode` (`TR-34`, plaka; bilinmezse `city` "ilçe / il"). Toplam farkı (> 0,05) ya da
    ödenmiş görünen sipariş `Warning` olur. Havale takibi `GetOrderStateAsync` (`displayFinancialStatus` / `displayFulfillmentStatus`).
  - Shopify sipariş yazmayı sonradan aldığı için `PrefersSiteCheckout` açıktır (`StorefrontPaymentRules.IsEnabled`): ödeme ayarı
    kaydedilmemiş mağazada yalnız kartla ödeme ("Sitenin ödeme sayfasında öde") açık, havale ve kapıda ödeme kapalı gelir; mağaza
    Ödeme Yöntemleri'nden açar (`EnsureReadyAsync` izni ve API sürümünü denetler). Asistan kargo ücreti kuralını yalnız sunulan
    yöntemlerden biri siparişi yazıyorsa alır. Sepet hatırlatması gönderilmez (`StorefrontPaymentRules.CanRemindCarts`: sitenin ödeme
    sayfasında verilen sipariş görülemez, kartla ödeyen müşteriye de giderdi; `SkipAsync`).
  - Panel: `StorefrontPlatformResponse.CanWriteOrders` Shopify'da true, `CanRemindCarts` false (`CanReturnOrder` 2026-12-21'den
    beri true: Sipariş Takip & İade Shopify'da çalışır); ayar ekranı sepet hatırlatmasını gizler, "sitenizde olmayan ayarlar"da
    listeler. `SaveAsync` sipariş durumunu sorgulanamayan sitede kapalı kaydeder, açık istenirse `STOREFRONT_241`.
  - **Sipariş durumu ve iptali sohbette vardır** (2026-12-17, gerçek mağazada denenmedi): sipariş `IShopifyOrderService` ile numarasından
    okunur (`ShopifyOrderTrackingProvider`), telefonla aranamaz. İzin: `read_orders`, hemen iptalde `write_orders`; 60 günden eski
    sipariş için `read_all_orders`. Başka uygulamanın / pazaryerinin yazdığı sipariş (`IsFromOwnStore` false) iptal edilmez; sohbetten
    yazılan sipariş (kimliği `StorefrontOrders.ExternalOrderId`'de) bağlantının uygulamasından görünse de iptal edilir.
  - Widget: `SITE_CARTS`'ta Shopify satırı (`window.Shopify.shop`): `cart.js` / `cart/add.js` / `cart/change.js`, kök
    `Shopify.routes.root`; ödeme sayfası `{kök}checkout`. Tema sepet simgesini yenilemez, açık `/cart` sayfası yenilenir.
  - Sipariş Takip & İade Shopify'da açıldı (2026-12-21, kullanıcı kararı; bkz. Sipariş Takip & İade).
- **Durum**: Faz 1 (tablolar + uçlar), Faz 2 (AI cevabı, ürün dizini, ürün / sepet kartları, mağaza bilgileri), Faz 3
  (sohbette sipariş tamamlama, Ticimax üye / adres / sipariş yazma), Faz 4 (widget script'i) ve Faz 5 (panel ekranları,
  ödeme eşlemesi uçları, menü) tamam. Sonraki faz: Raf Takip'te uçtan uca test. Kural: fiyat ve stok her zaman Ticimax'ten okunur, modelden alınmaz;
  sipariş yalnız özet kartındaki onay düğmesiyle verilir.

### Inbox katmanı — Sohbetler ekranının ortak listesi (2026-12-13)
Pazaryeri soruları ve site sohbetleri (ileride sosyal medya) tek listede. Ekranı client'taki Sohbetler'dir (`/conversations`; ayrı Mesaj Merkezi ekranı 2026-12-15'te kaldırıldı, kod yorumlarındaki "Mesaj Merkezi" bu katmandır). Katmanlar: `Inbox.Domain` / `Inbox.Application` / `Inbox.Persistance` (`InboxDbContext`, `AddInboxServices`), uçlar `InboxController`, canlı bildirim `/hubs/inbox` (`InboxActivity`; yalnız kimlik ve tür gider, içerik API'den okunur). Hata kodları `INBOX_xxx` (`InboxErrors`).
- **`Inbox*` tabloları izdüşümdür, kaynak değildir.** Soru / sohbet kendi tablosunda kalır; kaynağa Inbox'tan doğrudan yazılmaz, adaptör kaynağın servisini çağırır. Konuşma `Id` = kaynak kaydın kimliği, mesaj `Id` = kaynak mesajın kimliği; bu yüzden yeniden aktarım zararsızdır.
- **Yeni kanal = `IInboxChannelAdapter`** (değişenleri listele, kaydı oku, yan bilgi, gönder, durum) + kayıt satırı. Ortak servislere kanal adına göre `if` yazılmaz; ne yapılabildiği `InboxChannelCapabilities` ile bildirilir. Kanal hesabı `InboxChannels` satırıdır (pazaryerinde `CompanyExtension`, sitede `StorefrontWidget`); aynı kanalda birden çok hesap olabilir.
- **Platform** (`InboxChannelResponse.Platform`: Ticimax, Trendyol…) hesabın bağlı olduğu eklentiden gelir, kanal kodundan üretilmez. Client'taki platform süzgeci hesaba (`channelId`) göredir; site sohbetinin ayrıntılı listesi aynı süzgeci `WidgetId` ile alır.
- **Panel durumu** (okunmamış, atama, arşiv, sabit, AI) kaynakta tutuluyorsa adaptör `ChangeStateAsync`'te kaynağı değiştirip `true` döner; tutulmuyorsa (pazaryeri) Inbox satırında durur ve aktarım onu ezmez.
- **Yazışmayı gizleme (`InboxConversations.IsHidden`, `POST hide` `{id, isHidden}`; kullanıcı kararı, 2026-12-20):** sosyal medya
  yazışması silinmez, gizlenir. Kanal `InboxChannelCapabilities.CanHide` ile açar (bugün yalnız Instagram); gizleyen, gören ve geri
  getiren Şirket / Sistem Yöneticisi'dir (`InboxAccessService.CanManageHiddenAsync`, `INBOX_014`; detayda `CanHide`). Gizlenen
  yalnız `hidden` görünümündedir, sayılardan ve arşivden düşer (`InboxQueries.WhereListed` / `WhereView`); yönetici olmayana
  `hidden` boş döner. Adresi bilinen kayıt (şikâyetin bağlantısı) açılır, şikâyetleri etkilenmez. Kişinin yeni mesajı
  aktarılırken `IsHidden` kalkar (durumuna bakılmaz). AI ve bildirimler gizlemeye bakmaz. Script:
  `Inbox/2026-12-20/AddInboxConversationHidden.sql` (API'den önce).
- **Hazır cevaplar** adaptörde yazılmaz: `quick-replies` ucu, adaptörün `AppCode`'uyla ortak listeden (`ICannedAnswerService`) yalnız aktifleri döner.
- **Aktarım:** kaynak değişince `IInboxProjectionQueue`'ya yazılır (sohbet: `StorefrontChatNotifier`, soru: `IMarketplaceQuestionChangeListener`), `InboxProjectionWorker` işler. Kaçanları ve geçmişi `INBOX_SYNC` zamanlanmış işi alır (`InboxSyncStates`). Kaynağı değiştiren kod kaydın `UpdatedDate`'ini güncellemelidir, yoksa eşitleme işi onu görmez.
- **Yetki:** kullanıcı kanalın konuşmasını yalnız kanalın kendi menüsünü görebiliyor ve aboneliği uygulamayı kapsıyorsa görür (`InboxAccessService`). Bu menüler (`/marketplace-questions`, `/storefront/conversations`) kenar menüde gizlidir ama yetki taşıdıkları için silinmez; `/conversations` menüsü tek başına kanal açmaz.
- **İkinci pazaryeri hesabı henüz bağlanamaz:** `CompanyExtensions` (CompanyId, ExtensionId) tekildir ve soru servisleri hesabı `companyId` ile çözer. Inbox tarafı hazırdır; eklenti katmanı ayrı iştir.
- **Instagram (2026-12-15, kanal `instagram_direct`, tür `direct`):** mesajlar Meta webhook'uyla gelir
  (`InstagramWebhookController`, `api/integrations/instagram/webhook`; GET doğrulama, POST `X-Hub-Signature-256` imzalı)
  ve kendi tablolarında durur (`InstagramConversations` / `InstagramMessages`); Inbox'a `InstagramDirectInboxAdapter` aktarır.
  Hesap eklentinin bağlantı testiyle bağlanır (`InstagramAccountService.LinkAsync`: hesap kimliği + `subscribed_apps`).
  İki tür erişim anahtarı kabul edilir, `InstagramGraphClient` anahtara bakıp adresi seçer: Instagram ile giriş (`IG…`,
  graph.instagram.com, `/me` hesabın kendisi) ve Meta'nın birleşik girişi (Unified login, iş entegrasyonu sistem kullanıcısı
  `EAA…`, graph.facebook.com; hesap `/me/assigned_instagram_accounts`'tan okunur, birden çoksa ilki bağlanır).
  Meta uygulamasının ayarları `appsettings` → `Instagram` (`WebhookVerifyToken`, `AppSecrets`, `GraphApiVersion`); doğrulama
  anahtarı boşsa ve gizli anahtarlara ek olarak `dbo.InstagramAppSettings` (tek satır, 1 dk önbellek) okunur, ikisinde de yoksa
  webhook reddedilir. Sunucunun ayar dosyasına yayın aracı yazamadığı için değerler tabloya yazılır (gizli anahtar repoya yazılmaz). Cevap kişinin son mesajından sonra 24 saat içinde yazılır (`INSTAGRAM_003`). Script:
  `Migrations/Extension/2026-12-15/AddInstagramDirectMessages.sql`, `2026-12-16/AddInstagramAppSettings.sql` (API'den önce).
  **Instagram kanalı Sosyal Medya AI Asistanı'na bağlıdır** (adaptör `AppCode` = `SOCIAL_ASSISTANT`, `MenuUrl` = gizli
  `/social-assistant/conversations`); mesajı görmek bu uygulamanın lisansını ve o menünün rol eşleşmesini ister.
- **Sosyal Medya AI Asistanı (2026-12-17, `SOCIAL_ASSISTANT`, Storefront katmanında):** Web Sitesi AI Asistanı'ndan ayrı asistan
  (kullanıcı kararı: sosyal medyada sohbet penceresi ve form yok; sepet ve sipariş 2026-12-18'de mesajlaşmayla eklendi, kullanıcı
  kararı), ortak kod paylaşılır. Ürün araçları (arama, ayrıntı,
  benzer, kombin, fotoğrafla arama, beden) `StorefrontProductToolkit`'tedir, iki asistan da onu kullanır; yönlendirmeler, mesai
  saatleri, Bilgi Bankası, şikâyet, harcama sınırı ortak servislerdendir. Asistanın widget'ı yoktur: ayarlardan bellekte kurulur
  (`SocialAssistantWidgets`, kaydedilmez; sipariş yalnız sosyal medya ayarında ve sitenin asistanında açıksa açık). Tablolar `SocialAssistantSettings` (şirket başına), `SocialAssistantChannels`
  (hesap başına AI aç / kapa, `AiEnabledDate`'ten önceki mesajlara cevap yazılmaz), `SocialAssistantConversations` (yazışmada
  nereye kadar cevap yazıldığı; `Id` = kaynak yazışma).
  - **Yeni kanal (WhatsApp) = `ISocialChannel`** (hesaplar, cevap bekleyenler, yazışmayı oku, metin / ürün gönder) + Inbox adaptörü;
    asistan ve ayarlar değişmez. Kanalın sınırları `SocialChannelProfile`'dadır (uzunluk, kart sayısı, cevap süresi).
  - Cevabı `SOCIAL_ASSISTANT_REPLY` işi (10 sn) yazar: müşteri art arda yazıyorsa `ReplyDelaySeconds` beklenir; temsilci yazdıysa
    (panelden ya da Instagram uygulamasından) AI o yazışmada durur (`IConversationAiPauseState`, Inbox satırının `IsAiPaused`'ı;
    Sohbetler'de "AI'ya devret" açar). Kredi yoksa, harcama sınırı dolduysa ya da üç denemede cevap üretilemezse mesaj temsilciye
    kalır; cevabı temsilci verecekken mesai dışında yazana mesai bilgisi bir kez gider (`OutOfHoursNoticeDate`).
  - Asistanın gönderdiği mesaj Instagram'da `MessageRoles.Assistant`'tır (yankısı temsilci sayılmaz); ürünler generic template
    kartıyla gider, gönderilemezse ad + bağlantı metinle yazılır.
  - **Web Sitesi AI Asistanı'nın özellikleri (2026-12-18) aynı servislerle çalışır, ikinci kopya yazılmaz.** Özellik grupları
    `ISocialAssistantTools`'tur (müşteri: talep, iletişim, puan; satış: Ne Zaman Gelir?, birlikte alınanlar; sipariş: iade /
    değişim, iptal; haber verme; kupon); her cevapta açık olanlar talimata ve araçlara girer. Yeni özellik yeni grup olarak eklenir.
    - Servislere kaydedilmeyen bir sohbet oturumu verilir (`SocialAssistantTurn.Session`, `Id` = yazışma); servislerin yazdığı ad,
      telefon ve telefon doğrulaması cevaptan sonra `SocialAssistantConversations`'a alınır. Sosyal medya için DB'de widget satırı
      açılmaz; oturum satırı yalnız sohbetten siparişte açılır (aşağıda).
    - Özelliğin açık olduğu sosyal medya ayarındadır (`SocialAssistantSettings.Is…Enabled`); ayrıntısı (teslim süreleri, kupon kodu,
      iptal edilebilir durumlar, SMS terminalleri, birlikte alınanlar) ürünlerin okunduğu sitenin Web Sitesi AI Asistanı kaydından
      gelir (`SocialAssistantWidgets.Build`), orada yoksa özellik çalışmaz; ayar ekranı bunu `Shared` ile gösterir.
    - Form ve düğme yoktur: bilgiler mesajla sorulur, araç kaydeder. Talep Talepler'e (`StorefrontLeads`, `SessionId` = yazışma),
      haber isteği Haber Bekleyenler'e düşer (`StockAlerts` / `PriceAlerts`'in oturum FK'si bunun için kaldırıldı); iade talebi
      Sipariş Takip & İade'ye gider. Kupon yazışmaya yazılır (`CouponCode`, yazışma başına bir kez); sohbetten siparişte oturumun
      `StorefrontCouponOffers` kaydına da yazılır (`SocialAssistantOrderSessions.SyncCouponAsync`), indirim özette düşer.
    - Aydınlatma metni onayı istenmişse telefon onaysız kaydedilmez (`SocialAssistantConsent`). Puan konuşma sonunda Instagram hızlı
      cevap düğmeleriyle sorulur (`SocialAssistantRating`, en çok 13 düğme, başlık 20 harf); müşterinin bastığı düğme metin olarak
      gelir, puan yazışmaya yazılır ve AI'a gitmez. Engelli hesaplara (`SocialAssistantBlockedAccounts`, kullanıcı adıyla) cevap
      yazılmaz. Asistanın öğrendikleri Sohbetler'de konuşmanın yanında "AI'ın kaydettikleri" bölümündedir.
    - Satış takibi bağlantılara UTM kodu ekler (`utm_source=<kanal>&utm_medium=social_assistant`); satış sitenin kendi analiz
      aracında görünür. Bizim raporlarımızda ciro için sitede asistan kodu ve sosyal medya eşleştirmesi gerekir (yapılmadı).
    - **Tahmini görsel (2026-12-18) sitedekiyle aynı üretimi kullanır:** `StorefrontTryOnGenerator` (ürün görselleri, fotoğraf / model
      talimatı, sağlayıcı, dosya deposu) iki asistanda ortaktır; sitedeki `StorefrontTryOnService` sohbet oturumuna, sosyal medyadaki
      `SocialAssistantTryOnTools` (`create_try_on_image`) + `SocialAssistantTryOnWorker` yazışmaya gönderir: önce "hazır" metni, sonra
      görsel (Instagram Send API `attachment` `image`, dosya deposunun herkese açık adresi), sonra ürün kartı. Ayar
      `SocialAssistantSettings.IsTryOnEnabled` (varsayılan kapalı); günlük sınır ve fotoğraf zorunluluğu sitenin Web Sitesi AI Asistanı
      kaydındandır, sınır siteyle ortak sayılır (`StorefrontTryOnImages`, `SessionId` = yazışma, `WidgetId` = sosyal medya ayarı;
      tabloda FK yoktur). Müşterinin fotoğrafı yazışmadaki son fotoğrafıdır, yalnız bellekte tutulur. Maliyet
      `social-try-on` kaynağıyla yazılır (`SOCIAL_ASSISTANT`). Görsel üretilemezse müşteriye özür metni gider.
    - **Sohbetten sipariş (2026-12-18, kullanıcı kararı; `SocialAssistantSettings.IsOrderEnabled`, varsayılan kapalı)** Web Sitesi AI
      Asistanı'nın sepet / sipariş servisleriyle alınır (`SocialAssistantCheckoutTools`; sitedeki kart düğmelerinin işlemleri
      `IStorefrontCheckoutService` ile çağrılır, dönen kart modele "sıradaki adım" olarak anlatılır). Yalnız sitedeki asistanda
      sohbetten sipariş açık (satış, sipariş uyarlayıcısı olan platform) ve ürünler aynı siteden okunuyorsa çalışır; ödeme yöntemleri,
      kargo, havale bilgisi ve havale takibi oradandır. Telefon her zaman SMS koduyla doğrulanır.
      - Sepet ve sipariş bir sohbet oturumuna bağlıdır: ilk ürün sepete eklenirken konuşmanın kimliğiyle
        `StorefrontChatSessions` satırı açılır (`ChannelCode` = kanal, `WidgetId` = sitenin asistanı, mesajsız, anahtarı verilmez;
        `SocialAssistantOrderSessions`). `ChannelCode` dolu oturum `StorefrontChatSession.IsListed`'e girmez (Sohbetler'de site sohbeti
        olarak çıkmaz, Inbox kimliği çakışmaz). Siparişler / Taslak Siparişler yanıtı `ChannelCode` döner, ekran Sohbetler'de mesajı
        açar (`?direct=`); sipariş bildirimi de (`StorefrontOrderPush.ChannelCode`).
      - Özet ve sonucu sunucu yazar, cevaptan sonra gider (`SocialFollowUp`; özet "Onaylıyorum / Düzelt" hızlı cevaplarıyla). Sipariş
        yalnız gönderilen özetin anahtarıyla (`SocialAssistantConversations.OrderSummaryKey`) ve özetten sonra gelen müşteri
        mesajında verilir. Kartla ödeme sitededir: Shopify'da ürünleri sepette hazır bağlantı (`/cart/<varyant>:<adet>`,
        `?discount=`), Ticimax / ikas'ta (sepet bağlantısı yok) ürün kartları.
      - Havale takibinin mesajı (`StorefrontTransferMessenger`) oturumun `ChannelCode`'u doluysa konuşmaya kanaldan gider
        (`ISocialOrderMessenger`; cevap süresi dolduysa gitmez, SMS ayarı açıksa SMS gider). Script:
        `SocialAssistant/2026-12-18/AddSocialAssistantOrdering.sql` (gömülü, API açılırken kurulur).
      - **Sosyal medyada sepete ekle düğmesi yoktur; sipariş düğmeyle yürür (2026-12-22, kullanıcı isteği; ilk kanal Instagram,
        WhatsApp aynı kodla):** iki ayar, ikisi varsayılan açık, yalnız `IsOrderEnabled` açıkken: `IsAddToCartButtonsEnabled`
        (ürün kartları numaralanır, ardından stoktaki her ürün için "1. Ürün adı" hızlı cevabı; birden çok beden / renk varsa
        stoktakiler sorulur) ve `IsOrderButtonsEnabled` (sepete eklenince "Siparişi tamamla / Alışverişe devam / Sepeti göster",
        ödeme yöntemi, kayıtlı bilgi / adres, "Kod gelmedi").
        - Her adımın mesajını sunucu yazar (`SocialOrderPrompts`, `SocialAssistantTurn.CheckoutPrompt`); AI'lı cevapta seçimli adım
          ayar açıksa cevaptan sonra gider (`SocialAssistantTurn.Sends`) ve aracın todo'su AI'a soruyu yazmamasını söyler; yazarak
          cevaplanan adımı (müşteri bilgisi, adres) AI sorar. Özet ve sonuç her zaman sunucudandır.
        - **Düğmeye basınca iş AI'sız yapılır (kredi düşmez, kredi bitmiş şirkette de çalışır):** kanallar düğmenin kodunu değil
          yazısını müşterinin mesajı olarak getirir (Instagram mesajları okunarak alınır), seçim son sunulan düğmelerin yazısıyla
          bulunur (`SocialAssistantConversations.OfferedOptionsJson` + `OptionsOfferedDate`, `SocialOrderOptions.Match`; düğme yazısı
          en çok 20 karakter, çakışan yazılar numaralanır). Cevaplanmamış tek mesaj düğmeyse `SocialAssistantOrderButtons` aynı
          araçları (`SocialAssistantCheckoutTools.RunToolAsync`) çalıştırır; kod beklenirken yalnız rakamdan oluşan mesaj koddur.
          Yapılamazsa (ürün tükendi, adım tanınmadı, "Düzelt") mesajı AI cevaplar; site hatası (kod hatalı, stok sınırı) aynı
          düğmelerle yeniden sorulur. Düğmesiz cevap durumu siler; WhatsApp'ta eski bir düğmeye basılırsa mesaj AI'a gider.
        - Düğmeli cevapta puan sorulmaz (Instagram'da hızlı cevaplar yalnız son mesajda durur). Yeni sipariş adımı: kartın metni
          `SocialOrderPrompts`'a, düğme kodu `SocialOrderOptions.Payloads`'a ve `SocialAssistantOrderButtons`'a eklenir. Script:
          `SocialAssistant/2026-12-22/AddSocialAssistantOrderButtons.sql` (gömülü, API açılırken kurulur).
      - **WhatsApp numarası doğrulanmış sayılır, ona SMS kodu gitmez (2026-12-23, kullanıcı isteği; `IsChannelPhoneVerified`,
        varsayılan açık, Ayarlar → Sipariş İşlemleri):** numarayı kanal verir (`SocialThread.ChannelPhone`, WhatsApp'ta wa_id;
        Instagram'da null). `SocialAssistantTurn.TrustedPhone` oturumda (`Session`) her mesajda doğrulanmış yazılır (başka numara
        doğrulanmadıysa; iade / iptalin "az önce doğrulandı" şartı da geçer); müşteri sonradan WhatsApp numarasını verirse
        `TrustPhone` (save_customer, request_order_code) aynısını yapar. Başka numaraya kod yine gider; Web Sitesi AI Asistanı'nın
        doğrulama servisi değişmez. Numara ayardan bağımsız olarak müşterinin telefonudur (`VisitorPhone`; sitedeki üyeliği onunla
        bulunur, asistan telefon sormaz). Script: `SocialAssistant/2026-12-23/AddSocialAssistantChannelPhone.sql` (gömülü).
      - Instagram hızlı cevapları bilgisayarda göstermez (Meta sınırı): numaralı seçimde ("1. Ürün") yalnız numara yazan mesaj da
        düğme sayılır (`SocialOrderOptions.Match` → `ReadNumber`), AI'a gitmez; ürün adımının metni "ya da numarasını yazın" der.
      - Ayar ekranı Web Sitesi AI Asistanı'ndan kopyalanacakları `Shared`'da verir (`StorefrontLinks`: adresli link yönlendirmeleri,
        `StorefrontWorkingHours`; `DescribeSharedAsync`: ürün sitesinin asistanı, site yoksa şirketin tek asistanı). Kopyalamayı client
        yapar, kayıt normal ayar kaydıdır.
  - Script sırası: `Migrations/SocialAssistant/2026-12-17/AddSocialAssistant.sql` (gömülü, API açılırken kurulur) → API → client →
    `AddSocialAssistantMenus.sql` (menü, rol, uygulama kaydı, lisanslar, AI modeli). Menü scripti çalışmadan Instagram mesajları
    Sohbetler'de görünmez.
- Script sırası: `Migrations/Inbox/2026-12-13/CreateInboxTables.sql` (API'den önce) → API → client → `AddInboxMenu.sql`. Menülerin Sohbetler'de birleşmesi: API → client → `Inbox/2026-12-15/MergeConversationMenus.sql`.
- **Müşteri şikâyetleri (2026-12-16) Inbox'ın kendi kaydıdır, izdüşüm değildir:** `InboxComplaints` (konuşma kimliği + tip +
  açıklama, `IsAiRecorded`) ve şirketin tanımladığı `InboxComplaintTypes`; uçlar `InboxComplaintsController`
  (`api/InboxComplaints`, AI Sohbet'e açık `[AiAction]`'lar; silme açılmaz). Konuşmanın türü fark etmez (sohbet, soru,
  direct); görünürlük konuşmanınkiyle aynıdır (`InboxQueries.WhereVisible`). Durum: çözümlendi / çözümlenmedi (`IsResolved`,
  `ResolvedDate`, `ResolvedByUserId`; `POST set-resolved/{id}`, listede `IsResolved` süzgeci; 2026-12-18,
  `Inbox/2026-12-18/AddInboxComplaintResolution.sql` API'den önce). Yeni kayıt çözümlenmemiş başlar.
  Başka katmandan (asistan, ileride kanal) şikâyet `IConversationComplaintRecorder` (core Application) ile yazılır, Inbox'a
  doğrudan başvurulmaz. Site asistanının `record_complaint` aracı (`StorefrontComplaintTool`) ayara bağlıdır
  (`StorefrontWidgets.IsComplaintRecordEnabled`, varsayılan açık; kullanıcı isteği 2026-12-18; kapalıyken araç ve talimatı
  modele verilmez, elle kayıt sürer; `Storefront/2026-12-18/AddStorefrontComplaintRecord.sql`, gömülü), müşteriye söylenmez; tip yalnız aktif tiplerin adından seçilir, aynı konuşmada aynı tipte AI'ın çözümlenmemiş kaydı güncellenir, elle
  yazılan ezilmez, çözümlenmiş kayda dokunulmaz (müşteri yine şikâyet ederse yeni kayıt açılır). Script sırası: `Inbox/2026-12-16/CreateInboxComplaintTables.sql` (API'den önce) → API → client →
  `AddComplaintMenus.sql` (iki gruptaki Sohbetler satırının altına "Müşteri Şikâyetleri", rolleri o satırdan).
  - **AI'ın kendiliğinden şikâyet kaydı her uygulamada kendi ayarına bağlıdır (kullanıcı isteği 2026-12-18), hepsi varsayılan
    açık:** Web Sitesi AI Asistanı `StorefrontWidgets.IsComplaintRecordEnabled`, Sosyal Medya AI Asistanı
    `SocialAssistantSettings.IsComplaintRecordEnabled` (`SocialAssistant/2026-12-18/AddSocialAssistantComplaintRecord.sql`),
    Soru & Cevap `MarketplaceQuestionAiSettings.IsComplaintRecordEnabled` (satır yoksa açık;
    `Extension/2026-12-18/AddMarketplaceQuestionComplaintRecord.sql`); scriptler gömülüdür. Kapalıyken şikâyet aracı / talimatı
    modele verilmez. Yeni AI kanalı şikâyet kaydedecekse aynı biçimde kendi ayarıyla eklenir.
  - **Soru & Cevap'ta araç yoktur, şikâyet cevabın JSON'undan okunur:** ayar açıkken sabit talimata "ŞİKÂYET KAYDI" bölümü
    eklenir (`MarketplaceQuestionAiPromptBuilder`, `{COMPLAINT}`), model `complaint: {type, description}` yazar, ayrı AI isteği
    yapılmaz. Konuşma kimliği soru kimliğidir; elle ve otomatik taslakta kaydedilir, Test Alanı'nda (QuestionId boş) kaydedilmez.

### Abonelik ve Faturalama (2026-12-13)

- **Uygulamalar lisansla satılır:** `Plans` = satılan lisans (tek uygulama ya da "Hepsi Birlikte"; açtığı uygulamalar
  `PlanApps`), `Subscriptions` = şirketin lisansı. **Bir şirkette aynı anda birden çok lisans sürer, bitişleri ayrıdır**;
  "şirketin aboneliği" diye tek satır okunmaz. AI ücreti ayrıdır: yüklenen kredi (`AiCreditWallets`, `AiCreditTransactions`),
  bütün AI uygulamaları aynı krediyi harcar. **Ücretli lisansla kredi gelmez, kredi ayrı satılır (kullanıcı kararı,
  2026-12-16):** deneme lisansı da kredisiz başlar. `Plans.MonthlyAiCreditUsd` ve `Plans.IsAiCreditUnlimited` kullanılmaz, 0
  tutulur. Geçiş `Migrations/2026-12-16/RemoveLicenceAiCredits.sql` (ücretli lisansın o dönem kalan kredisi biriken krediye
  aktarıldı) ve `RemoveTrialAiCredits.sql` (deneme kredisi silindi) ile yapıldı; dönem kodu ve kolonları 2026-12-18'de kalktı
  (`Migrations/2026-12-18/RemoveAiCreditPeriods_ApiSonrasi.sql`, API'den sonra).
  Kullanıcı / site limitinde **0 = sınırsız**. Servisler
  `Persistance/Concretes/Services/Billing`, ayarlar `appsettings` → `Billing` (KDV, uyarı günü, `EnforceAccess`,
  `GraceDays`); PayTR mağazası veritabanındadır (aşağıda).
  - Aynı lisans yeniden alınınca süresi uzar. Alınan lisans bütün uygulamalarını açtığı lisansları kapatır, kalan günlerin değeri
    yenisine gün olarak eklenir (`SubscriptionLifecycleService`); kapsanan uygulama ayrıca satılmaz. Deneme, ücretli lisansı
    kapatmaz.
  - **Tek ödeme bir sepettir: birden çok lisans (ortak dönem) ve / veya AI kredisi** (`CheckoutItemRequest`). Her ürün
    `SubscriptionPaymentItems`'ta ayrı satırdır: ürün kodu, adı ve KDV hariç TL tutarı o anki hâliyle saklanır; kredi satırında
    `PlanId` boştur (`SubscriptionPayments.PlanId` yalnız tek lisansta dolu). Kredi, AI kullanan lisansı süren ya da onu aynı
    sepette alan şirkete satılır.
  - **Satılan her ürünün kodu vardır:** lisansta `Plans.Code` (örn. `LIS-SMS`), AI kredisinde `AiCreditSettings.ProductCode`
    (`AI-KREDI`). Biçim ve tekillik `ProductCodes`'tadır (büyük harf, rakam, tire; lisanslar ve kredi arasında tekil); kodsuz
    kaydedilen lisans `LIS-001` biçimli sıradaki kodu alır. Script `Migrations/2026-12-16/AddProductCodes.sql` API açılırken
    çalışır. Yeni satılan ürün türü de kod alır.
  - **Hediye çeki (kullanıcı isteği, 2026-12-21):** `dbo.SubscriptionVouchers` (Lisanslar &gt; Hediye Çekleri,
    `SubscriptionVouchersController`, yalnız Sistem Yöneticisi). Müşteri kodu sepette gönderir (`CheckoutItemRequest.VoucherCode`);
    `ISubscriptionVoucherService.GetUsableAsync` çeki denetler (aktif, tarih, şirkete açık, şirket daha önce kullanmamış, toplam
    hak), indirimi `SubscriptionVoucherDiscount` hesaplar: oran / tutar KDV'den önce, yalnız lisanslardan (`AppliesToCredit`
    açıksa krediden de) düşer, satırlara dağıtılır (PayTR sepeti), sepetin tamamını karşılayamaz. Ödeme kaydı `VoucherId`,
    `VoucherCode`, `DiscountAmount` taşır; satırların (`Items`) tutarı indirimsizdir. Ödenen ve onay bekleyen havale ödemeleri
    kullanım sayılır, kullanılmış çek silinmez. Script `Migrations/2026-12-21/AddSubscriptionVouchers.sql` API'den önce (BgzHub'da
    çalıştı). Ayrı kupon / indirim yapısı yazılmaz.
  - Uygulama kodları `AppCodes`'tadır; AI kullanan yeni uygulama `AppCodes.UsesAi`'ye eklenir (kredi alanı ve yükleme ona bakar).
  - Scriptler: `Migrations/2026-12-13/AddAppLicences.sql` API'den önce, `AddAppLicencePlans.sql` (satılan lisanslar) API ve
    client'tan sonra.
- **AI kullanımı istek sayısıyla değil harcanan tutarla ölçülür.** Cüzdan dolar tutar (DECIMAL 18,8); kredi yalnız
  gösterimdir (1 $ = `AiCreditSettings.CreditsPerUsd` kredi). Müşteri tutarı dolar seçer (`CreditAmountUsd`, KDV hariç;
  `QuoteUsdAsync`), TCMB satış kuruyla TL öder; havaleyle alınan TL'yi Sistem Yöneticisi TL yazar (`QuoteAsync`). Kâr payı
  (`MarginPercent`) düşülünce kalan dolar krediye döner. Kâr payı ve maliyet müşteriye dönen DTO'ya yazılmaz.
  - **Kredi tek bakiyedir** (`AiCreditWallets.LoadedUsd`); lisansla kredi gelmez, aylık dönem yoktur. **Kredi süresiz geçerlidir
    (kullanıcı kararı, 2026-12-16): lisans aylık yenilenmezse biter, kredi bitmez.** Lisansı biten uygulamanın AI'ı yine durur
    (`appCode`), kredi lisans yenilenince kaldığı yerden harcanır. `PeriodUsedUsd` son yüklemeden bu yana harcanandır (yüklemede
    sıfırlanır; ekrandaki çubuk), `AiCreditStatus`'un `IsUnlimited` / `MonthlyCredits` / `PeriodEnd` alanları eski ekranlar
    için kalır, hep false / 0 / boştur.
  - **AI Sohbet'te soru kalan krediyle de sınırlıdır:** `AiChatAnswerLoop` soru başlarken `GetSpendableUsdAsync` okur,
    `AiChatQuestionBudget` sorunun toplam maliyeti (dosya düzenleme dahil) ona ya da soru başına kredi sınırına gelince araçları
    kapatır; son istek bakiyeyi biraz eksiye düşürebilir, ekranda 0 görünür.
  - Kredi düşülemezse `AiRequestLogService` `LogError` yazar, elle yeniden denemez (anlık bağlantı hatasını EF zaten yeniden
    dener; elle deneme tutarı iki kez düşebilir). `ChargeAsync` bakiyeyi düştükten sonra uyarı adımında hata çıkarsa yalnız uyarı
    loglanır, hata çağırana gitmez. Başarılı ama maliyeti
    hesaplanamayan istek (fiyatı tanımsız model) en pahalı tarifeyle (Fable 5.2, 8 / 40 $) düşülür ve uyarı loglanır; model
    fiyatı AI Modelleri'ne yazılınca düzelir. Model adı logda sağlayıcı öneki olmadan yazılır.
  - Harcamayı `AiRequestLogService` düşer (her AI isteğinin gerçek maliyeti, `IAiCreditService.ChargeAsync`): yeni AI
    uygulaması isteğini loglarsa ayrıca bir şey yazılmaz, loglamazsa bedava çalışır.
  - **Yeni AI giriş noktası isteği göndermeden krediye bakar:** kullanıcının başlattığı işte `EnsureCreditAsync` (402),
    arka plan / site sohbetinde `HasCreditAsync` (AI susar, mesaj temsilciye kalır). İkisi de `appCode` alır: o uygulamanın
    lisansı yoksa kredi olsa da AI çalışmaz.
  - Lisansı hiç olmamış ve kredi yüklememiş (cüzdanı olmayan) şirkette AI, Kredi Ayarları'ndaki `AllowWithoutPlan` açıkken
    ücretsiz çalışır; **kapalı başlar** (2026-12-18). Kredi okunamazsa AI durdurulmaz.
  - "Yaklaşık N cevap" `AnswerCostUsd`'den hesaplanır; Kredi Ayarları'ndaki gerçek ortalama son 30 günde maliyeti olan AI Sohbet
    cevaplarından (`AiMessages.CostUsd`, dosya düzenleme dahil; kısayol ve sesli sohbetin ses maliyeti hariç) çıkar.
  - `Migrations/2026-12-13/AddAiCredits.sql` API'den önce çalıştırılır. Dolar tutarları `2026-12-17/AddAiCreditLoadUsd.sql`
    ekler (API açılırken de çalışır); eski TL kolonları okunmaz.
- **`Billing:EnforceAccess` kapalıyken kimse engellenmez**, yalnız uyarı gösterilir. Açılınca
  `[AppAccessRequired("APP_CODE")]` olan uçlar o uygulamanın lisansı olmayan şirkete kapanır; yeni uygulamanın panel
  controller'ı bu niteliği alır ve uygulamaya lisans açılır ("Hepsi Birlikte"ye de eklenir). Arka plan işleri, webhook'lar ve sitedeki sohbet bu kontrolün dışındadır.
- **Lisansı bitmiş (+ `GraceDays`), iptal edilmiş ya da olmayan uygulamanın SMS'i ve arka plan işleri durur, şirketin öteki
  uygulamaları çalışır** (`ISubscriptionServiceGate`, uygulama koduyla sorulur; WMS gibi lisanssız alanlar `null` gönderir:
  süren herhangi bir lisans yeter). `EnforceAccess`'e bağlı değildir; hiç lisansı olmamış şirket durmaz. SMS kontrolü yalnız
  `SmsSenderService`'tedir; `SendSmsAsync` uygulama kodu ister.
  - **Yeni arka plan işi / bildirim tüketicisi durdurulan şirketleri atlar** (`GetStoppedCompanyIdsAsync`). Sıradan sınırlı
    sayıda kayıt alan iş bunu sorguda yapar, yoksa durdurulan şirketler sırayı doldurur. Yenilenince müşterilere birikmiş
    mesaj gitmemelidir.
  - Kapsam dışı: Inbox eşitlemesi, hesap mailleri.
- **Ücretsiz lisans: aylık ve yıllık fiyatı 0 olan, deneme ve "Teklif alın" olmayan aktif lisans** (`Plan.IsFree`, kolon değil;
  yanıtlarda `PlanResponse.IsFree`, `HomePlanResponse.IsFree`). Uygulamaları bütün şirketlerde lisanssız açıktır:
  `IFreeAppService` (1 dk önbellek, lisans kaydedilince `Invalidate`) ile `ISubscriptionServiceGate` durdurmaz,
  `CanUseAppAsync` izin verir, abonelik özetinin `AppCodes`'una eklenir. Satın alınmaz (fiyat 0 → `PlanNotPurchasable`).
  Bugün ücretsiz uygulama yoktur: Otomasyonlar ve Sepet Hatırlatma (`LIS-SEPET`) 2026-12-18'de ücretsiz yapıldı
  (`Migrations/2026-12-18/FreeAutomationsAndCartReminder.sql`, yeniden çalıştırılmaz), 2026-12-19'da yeniden ücretli oldu
  (kullanıcı kararı). Uygulama kodu koda yazılmaz, lisanstan okunur.
- Ödeme PayTR iFrame ile (`SubscriptionCheckout`): abonelik yalnız imzası ve tutarı doğrulanan bildirimle (`paytr-callback`)
  başlar, tarayıcının dönüş adresine güvenilmez; aynı bildirim iki kez gelirse ikinci abonelik açılmaz. Fiyat döviz ise
  TCMB satış kuruyla TL'ye çevrilir. Kartla otomatik yenileme müşterinin seçimidir (aşağıda).
  - **PayTR mağaza bilgileri `dbo.PayTrSettings`'tedir (tek satır), panelden yönetilir** (Lisanslar → Kartla Ödeme,
    `PayTrSettingsController`, yalnız Sistem Yöneticisi); `appsettings`'e yazılmaz. Parola ve gizli anahtar yanıtta dönmez,
    loga yazılmaz. Okuma / kaydetme `IPayTrSettingsService`'tedir; `IPayTrClient` hesabı çağırandan alır.
  - Kartla ödeme (`IsActive`) yalnız PayTR bilgileri kabul ederse açılır (kaydederken deneme formu açtırılır); kapalıyken
    bilgiler denenmeden kaydedilir. Deneme modunda yalnız Sistem Yöneticisi ödeyebilir, yoksa müşteri lisansı bedava alır.
  - `Migrations/2026-12-13/AddPayTrSettings.sql` API'den önce çalıştırılır.
- **Havaleyle ödeme (kullanıcı isteği, 2026-12-19):** banka hesapları `dbo.SubscriptionBankAccounts`'tadır, panelden yönetilir
  (Lisanslar → Havale / EFT, `SubscriptionBankAccountsController`, yalnız Sistem Yöneticisi); aktif hesap yoksa havale açılmaz.
  Müşteri havaleyi bildirince (`SubscriptionCheckout/bank-transfer`) sepet kartla ödemedeki gibi denetlenip PENDING ödeme açılır
  (yöntem `SubscriptionPaymentMethods.BankTransfer`, yanıtta `AwaitsApproval`). Sistem Yöneticisi `SubscriptionPayments/approve`
  ile onaylar (lisans / kredi kartla ödemedeki `CompleteAsync`'ten, yalnız PENDING satır alınır) ya da `reject` ile reddeder
  (`BANK_TRANSFER_REJECTED` maili). `Migrations/2026-12-19/AddSubscriptionBankAccounts.sql` API'den önce (BgzHub'da çalıştı).
- **Kayıtlı karttan otomatik yenileme (kullanıcı isteği, 2026-12-21):** müşteri lisansı kartla öderken "Kartım kaydedilsin"i
  seçerse (`StartCheckoutRequest.StoreCard`, sepette lisans olmalı) ödeme iFrame yerine PayTR Direkt API ile alınır: API imzalı
  alanları döner (`StartCheckoutResponse.DirectForm`, `store_card=1`, şirketin kartı varsa `utoken`), kart alanlarını tarayıcı
  ekleyip doğrudan PayTR'ye gönderir; **kart bilgisi sunucumuza gelmez.** PayTR ödemeden sonra `SubscriptionCheckout/return/{id}`'ye
  döner (GET / POST, 303 ile panele). Başarılı bildirimde kart `ISubscriptionCardService.SaveFromPaymentAsync` ile kaydedilir
  (`dbo.SubscriptionCards`, şirkette tek aktif kart; `utoken` / `ctoken` `SecretCipher` ile şifreli, loga / yanıta yazılmaz) ve
  alınan lisansların `Subscriptions.IsAutoRenew`'u açılır. Müşteri lisans başına kapatır (`SubscriptionAutoRenew/set/{id}`), kartı
  siler (`card/delete`, PayTR'den de silinir, bütün yenilemeler kapanır); yalnız Şirket Yöneticisi.
  - Yenilemeyi `SUBSCRIPTION_AUTO_RENEW` işi yapar (`SubscriptionAutoRenewService`): bitişten `NoticeDays` önce haber maili
    (`AUTO_RENEW_NOTICE`), `ChargeDaysBefore` gün önce karttan çekim (`recurring_payment=1`, `non_3d=1`, `sync_mode=1`): aynı lisans,
    aynı dönem, o günkü fiyat ve kur, hediye çeki yok (`ResolveRenewalCartAsync`). Başarılı çekim kartla ödemedeki `CompleteAsync`'ten
    geçer (bitişe eklenir). Alınamazsa ertesi gün yeniden denenir (`AUTO_RENEW_FAILED`), `MaxAttempts`'ten sonra ya da kart yoksa
    yenileme kapanır (`AUTO_RENEW_STOPPED`). Sonucu bekleyen çekim 15 dk sonra PayTR'ye sorulur, 6 saatte sonuçlanmazsa bırakılır.
    Yenilenecek lisansa "süresi doluyor" hatırlatması gitmez.
  - **Özellik kapalı başlar:** Lisanslar → Kartla Ödeme → "Kart saklama ve otomatik yenileme" (`PayTrSettings.IsAutoRenewEnabled`).
    PayTR mağazaya Direkt API, kart saklama ve Non3D tekrarlayan ödeme yetkisini vermeden açılmaz. Deneme ortamında kart saklanmaz.
  - `Migrations/2026-12-21/AddSubscriptionAutoRenew.sql` API'den önce (BgzHub'da çalıştı).

### Müşteri Mailleri (2026-12-13)

- **Müşteriye giden abonelik, ödeme, kredi, duyuru ve tanıtım mailleri `dbo.MailDeliveries` kuyruğundan gider**; istek içinde
  SMTP'ye bağlanılmaz. Kuyruk aynı zamanda geçmiştir. `MAIL_DISPATCH` işi (dakikada bir) zamanı gelen toplu gönderimi başlatır
  ve mailleri varsayılan hesaptan (`SendFromDefaultAsync`) yollar: 3 deneme, üst üste 5 hata olunca tur biter; günlük sınır
  (`DailyLimit`) yalnız toplu maili bekletir. Servisler `Persistance/Concretes/Services/Mailing`.
- **Uygulamanın yeni bir maili:** `MailTemplateCodes`'a kod, `MailTemplateCatalog`'a hazır metin eklenir,
  `IMailOutbox.EnqueueAsync(new AccountMail(...))` çağrılır. Alıcı şirketin yöneticileridir (en çok 5); yalnız bir kişiye giden
  mail (kayıt, şifre) `UserMail` ile yazılır. Bir kez gitmesi gereken mailde `DedupKey` verilir; anahtar haberindir, şablonun
  değil (aynı anahtarlı başka şablon da gitmez). Abonelik mailleri `ISubscriptionMailer`'dadır ve transaction commit
  edildikten sonra çağrılır. Alanı boş kalan bilgi satırı (`| Ad | {{Alan}}`) mailde yazılmaz.
- **Kendiliğinden giden mailler:** kayıt (`WELCOME`, denemesi de bu mailde), şirkete kullanıcı ekleme, şifre değişimi,
  yanlış şifre beklemesi (`LOGIN_ATTEMPTS_EXCEEDED`, hesabın sahibine, seride bir kez: `LoginFailure.IsFirstWait`) (`IUserMailer`); lisans ve ödeme (`ISubscriptionMailer`; alınamayan kart ödemesi günde bir kez); kredi yükleme
  (`IAiCreditLoadMailer`); kurulum bitişi (`IAppSetupService`: sihirbaz `POST api/AppSetup/completed` ile bildirir, Web Sitesi AI
  Asistanı'nda asistan açılınca; uygulama başına bir kez); yeni otomasyon (`SmartAlertAutomationService`). Şifre mailde yazmaz.
  Uygulamanın maildeki adı `AppCodes.NameOf`'tadır, yeni uygulama oraya da eklenir.
  HTML yazılmaz: metin düz yazıdır, çizimi `MailRenderer` yapar (paragraf, `- ` madde, `| Ad | Değer`, `**kalın**`,
  `[yazı](https://…)`); metin ve alan değerleri HTML'den arındırılır.
- **Uygulama bildiriminin maili (2026-12-17):** uygulamaya ayrı bildirim maili ya da şablonu yazılmaz. Bildirim tipine
  (`IPushNotificationTypeProvider`) `SupportsEmail: true` verilir; Ayarlar → Bildirimler'de o bildirimin altında mail anahtarı
  çıkar (`CompanyPushNotificationSettings.IsEmailEnabled`, varsayılan kapalı, bildirimin anahtarından bağımsız). Maili
  `PushNotificationPublisher` yazar: alıcı bildirimin alıcılarıdır, metin ortak `APP_NOTIFICATION` şablonundadır, düğme
  bildirimin `Url`'ini açar.
  - `PushNotificationMessage.EmailBody`: mailde daha uzun metin gerekiyorsa (satır sonu korunur; boşsa `Body`).
    `EmailRepeatMinutes`: sık gelen haberde aynı tip + `Tag` için aynı kişiye bu süre içinde ikinci mail yazılmaz (ör. sohbetteki
    yeni mesaj 60).
  - Şirkete 24 saatte en çok `Mailing:NotificationDailyLimit` (200) bildirim maili yazılır, dolunca yalnız bildirim gider;
    kuyrukta bildirim mailleri öteki hesap maillerinden sonra gönderilir.
  - `PushNotificationTypeState.IsEnabled` "bildirim, mail ya da SMS açık" demektir; uygulama yayınlamadan önce ona bakar.
  - Kolonlar: `Migrations/2026-12-17/AddNotificationEmail.sql` (gömülü, `PushNotificationSchemaInstaller` ekler).
- **Uygulama bildiriminin SMS'i (2026-12-18):** uygulamaya ayrı bildirim SMS'i ya da SMS terminali seçimi yazılmaz. Bildirim tipine
  `SupportsSms: true` verilir; Ayarlar → Bildirimler'de o bildirimin altında SMS anahtarı (`CompanyPushNotificationSettings.IsSmsEnabled`,
  varsayılan kapalı), bölümün başında uygulamanın SMS terminali (`dbo.NotificationSmsSettings`, şirket + uygulama başına; "santral"
  kategorisindeki NetGSM / Telsam eklentisi) çıkar. SMS'i açık bildirimi olan uygulamada terminal şirkette açık olmadan kayıt
  reddedilir (`PUSH_005`).
  - `PushNotificationPublisher` SMS'i kuyruğa yazar (`INotificationSmsQueue`), `NotificationSmsSender` arka planda
    `ISmsSenderService` ile gönderir: alıcı bildirimin alıcılarından telefon numarası kayıtlı olanlardır (aynı numaraya tek SMS),
    metin `NotificationSmsPolicy.BuildText` (uygulama adı + başlık + metin, en çok 300 karakter; `PushNotificationMessage.SmsBody`
    ile değiştirilir). Her deneme `dbo.NotificationSmsDeliveries`'e yazılır, telefon saklanmaz.
  - Şirkete 24 saatte en çok `NotificationSms:DailyLimit` (50, bütün uygulamalar) bildirim SMS'i gider; dolunca SMS gitmez,
    bildirim ve mail yine gider. Sık giden tipe `SupportsSms` verilmez (her SMS ücretlidir). Tablolar
    `Migrations/2026-12-18/AddNotificationSms.sql` (gömülü, `PushNotificationSchemaInstaller` kurar).
- Hazır metinler koddadır; panelde değiştirilen metin `dbo.MailTemplates`'e yazılır ve onun yerine geçer. Kapatılan şablonun
  maili gitmez.
- **Tür (`MailCategories`) listeden çıkmayı belirler:** duyuru ve tanıtımda çıkma bağlantısı ve `List-Unsubscribe` başlığı
  vardır, `dbo.MailUnsubscribes`'taki adrese gitmez. Hesap maili herkese gider; tanıtım hesap türüyle gönderilmez.
- `SUBSCRIPTION_MAIL` işi (deneme başladı, bitişe 7 / 1 gün, süresi doldu) **kapalı başlar**; Arka Plan Servisleri'nden açılınca
  müşterilere mail gider.
- Ayarlar `appsettings` → `Mailing` (`PanelUrl`: maildeki bağlantıların adresi, boşsa `ClientApp` adresi; `SenderInfo`: her
  mailin altındaki unvan / adres). Mail tarihleri UTC, abonelik tarihleri yereldir.
- `Migrations/2026-12-13/AddCustomerMails.sql` API'den önce çalıştırılır (tablolar + `/admin/customer-mails` menüsü).

### E-Ticaret SMS — OrderSms uygulaması (2026-12-12)
E-ticaret sitesinde (ilk kaynak yalnız Ticimax) durumu değişen siparişlere şirketin SMS terminalinden (Telsam / NetGSM)
otomatik SMS. Sabit olay yoktur: **sitenin her sipariş durumu ayrıdır**, şirket hangi durumda SMS gideceğini ve metnini
seçer. Raf Takip'teki `OrderStatusSmsService`'in karşılığıdır. **Ayrı uygulamadır** (Storefront deseni):
`Core/OrderSms.Domain`, `Core/OrderSms.Application`, `Infrastructure/OrderSms.Persistance`, bağlam `OrderSmsDbContext`
(aynı veritabanı; Users / Companies / CompanyExtensions / ExtensionDefinitions salt okunur). Kayıt
`AddOrderSmsServices(connectionString, configuration)` (Program.cs). Hatalar `OrderSmsErrors` (`ORDERSMS_0xx`), sabitler
`OrderSmsCodes`; repository açık generic `IOrderSmsRepository<T>` + `IOrderSmsReferenceRepository`.

- **Tablolar** (`Migrations/OrderSms/2026-12-12/CreateOrderSmsTables.sql`): `OrderSmsProviderStatuses` (sağlayıcının durum
  listesi: `ProviderCode + StatusCode` tekil, Türkçe ad, açıklama, önerilen metin, `MaxOrderAgeHours`, `SortOrder`;
  Ticimax `WebSiparis.Durum` 1-18 tohumlanır, 1/2/3 için 24 saat), `OrderSmsSettings` (şirket başına tek;
  `SourceCompanyExtensionId` website kategorisi, `SmsCompanyExtensionId` **santral** kategorisi; `ActivatedDate`;
  `LookbackHours` 1-168 varsayılan 24),
  `OrderSmsTemplates` (`SourceCompanyExtensionId + ProviderStatusCode` tekil; metin siteye bağlıdır, site değişince
  metinler o sitenin kendi satırlarıdır; satırı yoksa ya da kapalıysa o durumun SMS'i gitmez), `OrderSmsCargoMappings`
  (sitedeki kargo kodu → `ExtensionDefinitions` kargo kategorisi, `TrackingUrlTemplate` `{TrackingNumber}` içerir; site
  düzeyindedir, Web Sitesi AI Asistanı da `ISiteCargoMappingReader` ile okur, bkz. Storefront "Kargo hareketleri"),
  `OrderSmsSyncStates` (site başına elle tarama penceresi), `OrderSmsMessages` (`SourceCompanyExtensionId + OrderNumber +
  ProviderStatusCode` tekil; `ProviderStatusName` o anki ad; `StatusCode` 1 gönderiliyor / 2 gönderildi / 3 başarısız /
  4 takip no bekleniyor / 5 sessiz saatin bitmesi bekleniyor). Script eski olay tablolarında (`OrderSmsEvents`, `OrderSmsStatusMappings`) veri varsa durur,
  yoksa onları kaldırır.
- **SMS terminali** veritabanında `santral` kategorisindedir; `SmsSenderService`'in kendi seçimi (`sms` kategorisi) bunları
  bulmadığı için sağlayıcı kodu her gönderimde açıkça verilir (`OrderSmsCodes.SmsProviders`: netgsm, telsam).
- **Kaynak katmanı** `IOrderSmsOrderSource` (`TicimaxOrderSmsSource`): `ITicimaxService.GetOrdersByStatusDateAsync`
  (`DurumTarihiBas/Son`, Türkiye saati, 100'lük sayfa); dönen sipariş durum tarihine göre yeniden süzülür. Site hatası
  fırlatılır, boş liste "sipariş yok" demektir. Tek sipariş `ITicimaxService.FindOrderAsync` ile (önce sitedeki sipariş
  kimliği, olmazsa numara) okunur; `GetOrderByOrderNumberAsync` servis hatasını yuttuğu için burada kullanılmaz (hata
  "sipariş yok" sayılıp SMS kaçar). Yeni site = yeni kaynak sınıfı + DI + `OrderSmsProviderStatuses` ve
  `OrderSmsProviderChannels` satırları.
- **ikas ve Shopify kaynakları:** `IkasOrderSmsSource` (2026-12-16) ve `ShopifyOrderSmsSource` (2026-12-21,
  `IShopifyOrderService.ListUpdatedOrdersAsync` / `FindOrderAsync`; site hatası fırlatılır). Durum kodu sitenin kendi
  anahtarıdır: Shopify'da `ShopifyOrderStatusKeys.Resolve` + `ShopifyOrderSmsStatus` (kapıda ödemeli sipariş
  `WAITING_PAYMENT` değil `UNFULFILLED` sayılır, `RESTOCKED`'a SMS yok). Bildirimler `IkasOrderSmsWebhookHandler` /
  `ShopifyOrderSmsWebhookHandler` (Shopify gövdesi REST sipariş JSON'u, `ShopifyOrderSmsWebhookOrder` okur); adresleri site
  Ayarlar'da seçilip kaydedilince `IExtensionWebhookService.SubscribeAsync` siteye kaydeder (`AutoRegisteredProviders`).
  Satırlar: `Migrations/OrderSms/2026-12-16` (ikas), `Migrations/OrderSms/2026-12-21/AddShopifyOrderSmsSource.sql`.
- **Sipariş kaynağı** (`Migrations/OrderSms/2026-12-12/AddOrderSmsChannels.sql`): siparişin siteye nereden geldiği
  (Ticimax `SiparisKaynagi`: TicimaxWeb, NativeIOS, Hepsiburada …). Kodda adı **channel**'dır ("source" e-ticaret
  sitesidir). `OrderSmsProviderChannels` bilinen kaynaklar (`IsMarketplace`, `IsSmsEnabledByDefault`; yalnız sitenin kendi
  kaynaklarında 1), `OrderSmsChannelSettings` şirketin kararı (`SourceCompanyExtensionId + ChannelKey` tekil;
  `IsSmsEnabled` null = karar yok, varsayılan geçerli). **Pazaryerleri, siparişte ilk kez görülen bilinmeyen kaynak ve
  kaynağı yazmayan sipariş şirket açana kadar kapalıdır.** Bilinen kaynakları `OrderSmsKnownChannelReader` okur: tablo +
  Web Sitesi AI Asistanı için firmanın seçtiği kaynak. Kural tek yerdedir: `OrderSmsChannelList.Resolve`; anahtar
  `OrderSmsChannelKey.Normalize` (küçük harf, yalnız harf / rakam, Türkçe karaktersiz). Dispatcher siparişi okuyunca
  kaynağın satırını açar / son görülmesini yazar, kapalıysa SMS kaydı açmaz (bildirim "atlandı" olur); sonradan kapatılan
  kaynağın yeniden denemesi ve takip numarası beklemesi durur (`OrderSmsMessages.ChannelKey`).
- **Gönderim** (`OrderSmsCompanyDispatcher`, şirket başına ayrı scope): SMS'i sitenin bildirimi (webhook) açar; sipariş
  taraması yalnız panelden elle yapılır ("Şimdi Tara"; pencere `LastSyncedDate ?? ActivatedDate` − 5 dk, en fazla şirketin
  `LookbackHours`'u kadar geriye (Ayarlar → Geriye bakma süresi) ve hiçbir zaman `ActivatedDate`'ten öncesine gitmez:
  uygulama açılınca eski siparişlere toplu SMS gitmez). Siparişin durum kodu seçili sitenin açık metniyle eşleşirse SMS gider. Kayıt **gönderimden önce**
  yazılır, tekil indeks çift SMS'i engeller; sonucu yazılamayan `Sending` kayıt kendiliğinden tekrar gönderilmez
  (panelden gönderilebilir). Başarısız kayıt `MaxTryCount`'a kadar `RetryDelayMinutes` arayla denenir (telefon yok /
  takip süresi doldu / metin kapatıldı hariç). Metin takip no / link istiyorsa ve sipariş henüz takip no almadıysa kayıt
  `WaitingTracking` olur, `TrackingWaitHours` boyunca yeniden okunur. Kargo adı eşlemedeki uygulama kargosundan, takip
  linki siteden ya da eşleme şablonundan. Siparişte görülen yeni kargo firması eşleme listesine kendiliğinden eklenir.
- **Sessiz saatler** (`Migrations/OrderSms/2026-12-14/AddOrderSmsQuietHours.sql`, API açılırken de çalışır): şirket açarsa
  (`OrderSmsSettings.IsQuietHoursEnabled`, varsayılan kapalı; `QuietHoursStart` / `QuietHoursEnd` Türkiye saati, varsayılan
  22:00 - 09:00, gece yarısını geçebilir; hesap `OrderSmsQuietHours.EndAfter`) bu aralıkta kendiliğinden SMS gitmez. Kayıt
  metni doldurulmuş olarak `Held` (5) açılır, `SendAfterDate`'e aralığın bitişi (UTC) yazılır; takip turu
  (`SendHeldAsync`) aralık bitince ya da ayar kapatılınca açılış sırasıyla gönderir (bir turda en fazla 200). Yeniden
  denemeler ve takip numarası gelen SMS'ler de bekletilir (`SendOrHoldAsync`); yeni bir otomatik gönderim yolu eklenirse o da
  buradan geçer. Siparişin bekleyen SMS'i varken yeni durumunun SMS'i de sıraya girer (müşteri sırayla okur).
  - Panelden tek sipariş denemesi, deneme SMS'i ve kaydı "şimdi gönder" (`messages/retry`) kullanıcının kararıdır, sessiz
    saate bakmaz; "Şimdi Tara" bekletir (`heldCount`).
  - Veritabanı ortak olduğundan iki API kopyası aynı kaydı görebilir: gönderen önce `TryClaimHeldAsync` ile ayırır, tek SMS
    gider. Beklerken metni / kaynağı kapatılan, uygulama kapatılıp açıldığı ya da geriye bakma süresi kadar geciktiği için
    geç kalan SMS gönderilmez (`ORDERSMS_HOLD`). Geriye bakma süresi bekletilen kayıtta `SendAfterDate`'ten sayılır.
- **Zamanlanmış iş yoktur** (12.12.2026'da kaldırıldı: `ORDER_SMS_DISPATCH`, `OrderSmsDispatchJob`, `OrderSmsJobSettings`;
  `RemoveOrderSmsBackgroundJob.sql` iş satırını ve E-Ticaret SMS başlığındaki Arka Plan Servisleri menüsünü siler).
  Uygulama Arka Plan Servisleri ekranında görünmez. Bildirimle açılan işin kalanını **takip turu** yürütür:
  `OrderSmsWebhookWorker` `FollowUpSeconds` (varsayılan 120 sn, en az 30) aralığıyla
  `IOrderSmsDispatchService.RunFollowUpsAsync`'i çağırır; uygulaması açık her şirkette sessiz saati biten SMS'ler gider,
  kuyruğun kaçırdığı / başarısız bildirimler işlenir, başarısız SMS'ler yeniden denenir, takip numarası bekleyenlere bakılır, 30 günden eski bildirim
  kayıtları silinir. Sipariş taraması yapmaz. Ayarlar appsettings `OrderSmsDispatch`'ten okunur (`OrderSmsDispatchOptions`:
  FollowUpSeconds, MaxTryCount, RetryDelayMinutes, TrackingWaitHours; elle tarama için OverlapMinutes, MaxOrdersPerRun);
  bölüm yoksa sınıftaki varsayılanlar geçerlidir, panelden değiştirilmez.
- **Bildirim (webhook)** (`Migrations/OrderSms/2026-12-12/AddOrderSmsWebhook.sql`): adres ve kimlik eklenti katmanındadır
  (5.6 "Eklenti bildirimleri"; Ticimax sipariş adresi `api/integrations/ticimax/webhook/order/{token}`, kimlik Ticimax
  bağlantısına ait). `TicimaxOrderSmsWebhookHandler` (`IExtensionWebhookHandler`) sipariş alanlarını (`SiparisNo`,
  `SiparisDurumu`, `ID`; sarmalı ya da sarmalsız) okuyup `IOrderSmsWebhookService.AcceptAsync`'e verir. Ticimax yeni siparişi
  durum değişikliği saymaz: "Sipariş Oluştu" `…/webhook/order-created/{token}` adresine girilir; bu bildirimde durum yoksa ya
  da sayı değilse `ProviderStatusCode` boş yazılır, işlenirken siparişin sitedeki durumu okunup doldurulur. Şirketin seçili
  sitesi bu bağlantı değilse ya da bildirimde sipariş no / durum yoksa (Ticimax'in bütün sipariş işlemleri aynı adrese
  gelebilir) kaydetmeden geçer. Aksi hâlde bildirim `OrderSmsWebhookEvents`'e yazılır (durum 1 bekliyor / 2 işlendi /
  3 atlandı / 4 başarısız; uygulama kapalıysa "atlandı"; `Id` eklenti kaydınınkiyle aynıdır, eski kayıtlar
  `Migrations/OrderSms/2026-12-13/LinkOrderSmsWebhookEvents.sql` ile eşlenir), yanıt hemen döner; `OrderSmsWebhookQueue` (bellek içi kanal) +
  `OrderSmsWebhookWorker` (4 paralel) `ProcessAsync` ile işler. Dispatcher siparişi siteden yeniden okur (telefon, kargo,
  takip no) ama metni **bildirimdeki durum koduna** göre seçer; aynı tekil indeks çift SMS'i engeller (aynı durum için
  birden çok işlem bildirimi gelse de tek SMS). Atlanır: uygulama kapalı, site değişti, `ActivatedDate`'ten önceki ya da
  `LookbackHours`'tan eski bildirim, bilinmeyen durum, metin kapalı, sipariş bulunamadı. Kuyrukta kaybolan (2 dk'dan eski
  bekleyen) ve başarısız bildirimler takip turunda yeniden işlenir. Bildirim bilgileri oluşturulmamış sitede SMS gitmez:
  `GET status` `isWebhookConfigured` (`CompanyExtensionWebhooks`, salt okunur `OrderSmsWebhookRef`) döner, false ise
  `warnings`'e yazar; ayrıca E-Ticaret SMS'e gelen son bildirimin zamanını ve bugünkü sayısını döner.
- **Sipariş durumu telefon bildirimi** (`ORDER_SMS_STATUS_CHANGED`, `OrderSmsPushNotifier.NotifyStatusChangedAsync`): bildirim
  ilk işlendiğinde, geçerlilik kontrollerinden sonra ve durumun metni kapalı olsa da gider; siparişin önceki bildirimi aynı
  durumdaysa gitmez. Sipariş siteden okunmadan gönderildiği için sipariş kaynağı (pazaryeri) ayrımı yapılmaz; elle tarama
  bu bildirimi göndermez.
- **Panel** `OrderSmsController` (`api/OrderSms`, şirket kullanıcıdan): `GET settings` (şirketteki seçenekler + uygulamanın
  desteklediği ama şirkete eklenmemiş `addableSources` / `addableSmsTerminals`), `POST settings/save`
  (`lookbackHours`, `isQuietHoursEnabled`, `quietHoursStart` / `quietHoursEnd` (`HH:mm`) null ise kayıtlı değer kalır),
  `GET status` (`heldCount`, şu an sessiz saatteyse `quietUntilDate`; eksikler `warnings`'te; seçili sitenin bağlantı testi
  geçmediyse `isSourceReady` false ve uyarı, kural `ExtensionConnectionReadiness`),
  `POST test-sms` (`orderStatusCode` verilirse o durumun metni örnek değerlerle), `POST run` (uygulama kapalıyken yalnız
  sipariş numarasıyla), `GET templates` (seçili sitenin bütün durumları; site seçilmediyse boş), `POST templates/save`,
  `POST templates/save-all` (kurulum sihirbazı; önce hepsi doğrulanır, tek `SaveChanges`), `GET cargo-mappings`,
  `POST cargo-mappings/save|delete`, `GET channels`, `POST channels/save` (`channelKey`, `isSmsEnabled`; yalnız listedeki
  kaynak), `POST messages/paged` (`orderStatusCode` filtresi; tarihler Türkiye günü),
  `POST messages/retry`, `POST webhook-events/paged` (`OrderSmsWebhookEventService`: şirketin `ExtensionWebhookEvents`
  sipariş bildirimleri + aynı `Id`'li `OrderSmsWebhookEvents` sonucu + SMS'in durumu; 1 bekliyor, 2 SMS'e alındı, 3 SMS
  gerekmedi, 4 işlenemedi, 5 reddedildi), `POST report` (`OrderSmsReportService`; Türkiye günü, varsayılan 30, en fazla 366 gün; toplamlar,
  günlük seyir, durum / hata nedeni (ilk 10) / SMS firması kırılımı).
  Client: `/order-sms/setup` (Kurulum Sihirbazı: site → terminal → durumlar ve metinler → arka plan servisi → uygulamayı açma),
  `/order-sms/settings` (SMS metinleri ve kargo eşleme de burada birer bölümdür, `?section=templates` / `?section=cargo`; eski
  menülerini `Migrations/OrderSms/2026-12-15/MergeOrderSmsSettingsMenus.sql` kapatır, client yayınlandıktan sonra elle
  çalıştırılır), `/order-sms/messages`, `/order-sms/webhook-events`
  (Site Bildirimleri; menü: `Migrations/OrderSms/2026-12-13/AddOrderSmsWebhookEventsMenu.sql`), `/order-sms/reports`.
  Menü: `Migrations/OrderSms/2026-12-12/AddOrderSmsMenus.sql` ("E-Ticaret SMS" başlığı altında 7 menü; Arka Plan
  Servisleri `/background-jobs` da bu başlıkta; Sistem Yöneticisi, Şirket Yöneticisi ve yeni "E-Ticaret SMS" rolü).
- **Kurulum Sihirbazı yan menüde görünmez:** menü kaydı (`/xxx/setup`) ve rol eşleşmesi durur, çünkü sayfanın yetkisi oradan
  gelir; yalnız gizlidir (`IsInvisible = 1`, `Migrations/2026-12-15/HideSetupMenus.sql`). Client'ta uygulamanın Ayarlar
  ekranından ve Uygulamalar ekranından açılır. Yeni uygulamanın kurulum menüsü gizli eklenir; kurulum menüsünü görünür ekleyen
  eski menü scriptleri boş veritabanında çalıştırılırsa bu script de ardından çalıştırılır.
- Bildirim ayarları menü değildir, client'ta uygulamanın Ayarlar ekranının bölümüdür (eski menüleri
  `Migrations/2026-12-15/RemoveAppNotificationMenus.sql` kaldırır).
- **Kurulum notu**: Ticimax'in kendi sipariş SMS bildirimleri kapatılmalıdır, yoksa müşteriye aynı bilgi için iki SMS gider.

### Otomasyonlar (eski adı Akıllı Uyarılar) — SmartAlerts uygulaması (2026-12-14; otomasyon yapısı 2026-12-15)

**Kullanıcıya görünen adı "Otomasyonlar"dır** (kullanıcı isteği, 2026-12-18; `AppCodes.NameOf`, bildirim tiplerinin `AppName`'i,
`[AiActionApp]`, mail şablonu, menü / rol / Uygulama Tanımları / lisans kaydı: `Migrations/SmartAlerts/2026-12-18/RenameSmartAlertsToAutomations.sql`).
Kodda ad `SmartAlerts`, uygulama kodu `SMART_ALERTS`, adres `/smart-alerts` kalır; kullanıcıya giden metne "Akıllı Uyarılar" yazılmaz.
**Ücretsizdir** (lisansı 0 / 0, bkz. "Ücretsiz lisans").

Firmanın kurduğu otomasyon sitede bir olay yakalayınca uyarı açılır, telefon bildirimi ve firma açtıysa mail gider. Katmanlar `Core/SmartAlerts.Domain`,
`Core/SmartAlerts.Application`, `Infrastructure/SmartAlerts.Persistance` (`SmartAlertsDbContext`,
`AddSmartAlertsServices(connectionString, configuration)`); uygulama kodu `SMART_ALERTS`, hatalar `SmartAlertErrors`
(`SMARTALERT_0xx`), kodlar `SmartAlertCodes`.

- **Yalnız webhook ile çalışır, zamanlanmış iş yoktur** (kullanıcı kararı, 2026-12-15). Eski `SMART_ALERT_CHECK` işi ve onun uyarıları
  (çok satan tükendi / azaldı, kargoya verme süresi, sipariş akışı durdu, iade arttı) kaldırıldı; haber gelmeden anlaşılamayan durum
  (süre doluyor, akış durdu, son N günün satışı) buraya eklenmez. Ticimax, ikas ve Shopify siteleri izlenir (kanal başına bilgiler
  `SmartAlertChannels`; ikas 2026-12-16, Shopify 2026-12-21).
  - `TicimaxSmartAlertWebhookHandler` (`IExtensionWebhookHandler`) Ticimax'in `order`, `order-created` ve `product` bildirimlerinden
    yalnız hangi siparişin / ürünün değiştiğini okur ve `SmartAlertWebhookQueue`'ya koyar; aynı webhook adresi E-Ticaret SMS ve
    Web Sitesi AI Asistanı ile ortaktır (`ExtensionWebhookService` bildirimi bütün işleyicilere verir). Kuyruk aynı bildirimi kısa süre
    bekletip tekilleştirir, isteği bekletmez.
  - `IkasSmartAlertWebhookHandler` ikas'ın `order`, `product` ve `stock` bildirimlerini okur (ortak kısım
    `SmartAlertWebhookHandlerBase`). ikas adresleri panelden girilmez: site Ayarlar'da / sihirbazda seçilip kaydedilince
    `SmartAlertSettingService.SaveAsync` kaydetmeden önce `IExtensionWebhookService.SubscribeAsync` ile ikas'a kaydeder (kanalın
    `SubscribedResources`'ı); kayıt hata verirse ayar kaydedilmez. Kapatırken çağrılmaz. ikas'ta ürün bağlantısı uyarıda
    gösterilmez (site adresi ayarı yok); sipariş satırının ürünü `variant.productId`'den okunur.
  - `ShopifySmartAlertWebhookHandler` Shopify'ın `order`, `order-created`, `product` ve `stock` bildirimlerini okur; adresler ikas'taki
    gibi kaydedilirken siteye eklenir (`ShopifyWebhookSubscriber`). Sipariş sayısal `id` ile (`ShopifyOrderSourceAdapter` gid'e çevirir),
    ürün `id` ile okunur; stok bildiriminde yalnız `inventory_item_id` gelir, ürün `StorefrontProductLookupKind.InventoryItemId` ile
    bulunur (`ShopifyStorefrontCatalogProvider`; öteki siteler bu türü ve `VariantId`'yi okumaz, null döner). Shopify'da sipariş
    satırının ürün kimliği varyant numarasıdır (`SmartAlertChannelTraits.LineIdIsVariant`): ürün önce kayıtlı varyantlardan
    (`ISmartAlertProductRepository.GetByExternalVariantIdsAsync`), yoksa siteden varyant numarasıyla okunur. Ürün bağlantısı
    `shop` ayarından kurulur (yalnız mağaza adı yazıldıysa `.myshopify.com` eklenir, `BareSiteDomain`).
  - `SmartAlertWebhookWorker` (`BackgroundService`, kuyruk tüketicisi) bildirimi `SmartAlertWebhookProcessor`'a verir: sipariş ya da ürün
    siteden okunur, kaydedilir (`SmartAlertOrders` / `SmartAlertProducts`, önceki hâliyle) ve şirketin açık otomasyonlarına verilir.
    Uygulama kapalıysa, site izlenmiyorsa ya da lisans bittiyse bildirim atlanır.
  - Bütün ürün listesi yalnız site seçilince ya da Durum → "Yeniden Oku"da (`products/sync`) okunur (`SmartAlertProductReader.ReadAllAsync`,
    en çok 300 × 100); ilk okumada yalnız kaydedilir, sonrakinde bildirimi kaçan stok / fiyat değişikliği de otomasyonlara verilir. API
    kapanırken yarım kalan okuma açılışta 1 güne kadar sürdürülür.
  - Süre dolumu ve temizlik iş olmadan yapılır (`SmartAlertExpiry`): liste açılırken ve bildirim işlenirken ömrü dolan uyarı sona erer;
    siparişler 30, sona eren uyarılar 180 gün tutulur (şirket başına saatte bir temizlik).
- **Otomasyon** (`SmartAlertAutomations`): konu (Ürün / Sipariş / Müşteri) → olay (`TriggerCode`) → sınırlar
  (`SmartAlertAutomationValues`, anahtar başına bir satır) + ürün seçimi (`OnlySelectedProducts`, `SmartAlertAutomationProducts`) + müşteri
  listesi (`SmartAlertBlacklistCustomers.AutomationId`). Şirket aynı olaya birden çok otomasyon kurar (en çok 50). Otomasyon yalnız
  bundan sonraki değişikliğe bakar; kapatılan ya da silinen otomasyonun süren uyarıları sona erer.
- **Başlangıç ve bitiş tarihi zorunludur, aralık en çok 30 gündür** (2026-12-18, kullanıcı isteği; sınır
  `SmartAlertTriggerCatalog.MaxScheduleDays`, katalogda `MaxScheduleDays`, ekran oradan okur): kayıtta biri boşsa `SMARTALERT_033`,
  bitiş başlangıçtan 30 günden sonraysa `SMARTALERT_034`. Kolonlar boş olabilir (eski otomasyonlar); tarihsiz eski otomasyon
  düzenlenmeden yeniden açılmaz (`SMARTALERT_035`), açık duranı çalışmaya devam eder. AI Sohbet'ten kurulan otomasyon da aynı kurala uyar.
- **Başlangıç ve bitiş tarihi** (2026-12-17, kullanıcı isteği; `StartDate` / `EndDate`, `DATE`): günler Türkiye
  günüdür, bitiş günü dahildir; yorumu yalnız `SmartAlertSchedule`'dadır (yanıtta `scheduleStatus`: `active` / `upcoming` / `ended`).
  Zamanlanmış iş yoktur: tarih, bildirim işlenirken bakılır. Bitişi geçen otomasyon okunmaz, süren uyarılarını `SmartAlertExpiry`
  kapatır; `IsEnabled` değişmez (bitiş ileri alınınca yeniden çalışır), açık otomasyon sayısına katılmaz. Başlamamış otomasyon okunur
  ama değerlendirilmez (`HasStarted`): ürün ve sipariş kaydı o beklerken de güncel kalır, yoksa başladığı gün eski değişiklikler yeni
  sanılır. Yeni yazılan bitiş geçmiş gün olamaz.
- **Ürün grupları** (2026-12-16, kullanıcı isteği: "Çok Satanlar grubu kurup ona stok azaldı diyebilmeliyim"): şirket ürünlerini
  adlandırdığı gruplarda toplar (`SmartAlertProductGroups`, ad şirkette tekil, en çok 50; `SmartAlertProductGroupItems`, grup başına en çok
  1.000 ürün; `SmartAlertProductGroupService`). Ürüne bakan otomasyon tek tek ürünle birlikte grup da seçer
  (`SmartAlertAutomationProductGroups`, `SaveSmartAlertAutomationRequest.ProductGroupIds`). Seçim kopyalanmaz: `SmartAlertAutomationReader`
  her değerlendirmede grubun o anki ürünlerini seçili ürünlere katar, gruba eklenen ürün onu kullanan otomasyonlara hemen yansır.
  Ekrandaki seçenekler (bütün ürünler / ürün grubu / tek tek ürün) `SmartAlertProductSelectionDefinition`'dadır; ayrı kolon yoktur:
  grubu olan seçim "ürün grubu"dur, yanına tek tek ürün de eklenebilir.
  **Otomasyonda kullanılan grup silinmez** (servis `SMARTALERT_029`, FK `NO ACTION`); grup boş kaydedilmez. Ekran: Akıllı Uyarılar →
  Ürün Grupları (`/smart-alerts/product-groups`, 2026-12-18'e kadar Otomasyonlar'ın sekmesiydi).
- **Olaylar** (`SmartAlertTriggerCatalog`; konu, ad, açıklama, ikon, sınırların anahtarı / varsayılanı / alt-üst değeri, ürün seçimi, müşteri
  listesi, uyarı ömrü `Lifetime`, yeniden bildirim sessizliği `RepeatSilence` burada): Ürün → `STOCK_BELOW`, `STOCK_OUT`, `STOCK_ADDED`,
  `BACK_IN_STOCK`, `PRICE_DROP`, `ZERO_PRICE`; Sipariş → `ORDER_CREATED`, `ORDER_CANCELLED`; Müşteri → `BLACKLIST_ORDER`. Yeni olay =
  `ISmartAlertProductTrigger` ya da `ISmartAlertOrderTrigger` sınıfı + `SmartAlertTriggerCatalog.All` kaydı + `SmartAlertNotificationTexts`;
  ekran, sihirbaz, bildirim tipi (`SmartAlertPushTypes.CodeOf`) ve uyarı listesi kendiliğinden gelir. Client'ta olay koduna göre `if` yazılmaz.
  - Siparişe bakan olayda ürün seçimi siparişi satırlarındaki ürünle süzer ("seçtiğim ürünleri içeren siparişler"); elle en çok 500 ürün.
    Ürün aranırken `SmartAlertProducts.StockCode` / `SearchCodes` (bütün beden kodları ve barkodlar) da taranır.
  - **Müşteri listesi** (`BLACKLIST_ORDER`): kişi başına ad, telefon, e-posta, not; otomasyon başına en çok 1.000, telefon ya da e-postadan biri
    zorunlu. Müşteri **yalnız telefon (son 10 hane) ya da e-postayla** tanınır, adla değil (kullanıcı kararı: adaş yanlış uyarı verir);
    müşterinin bilgisi siparişte tutulmaz.
  - **Sipariş iptali**: kanalın durumu `SmartAlertOrderStatusMap` ile `SmartAlertMappedStatus`'a çevrilir; `IsCancellation` yalnız gerçek
    iptalde doğrudur. Ticimax'ta ön sipariş (`0` / `onsiparis`) ve silinmiş sipariş (`10` / `silinmis`) `Dropped`'tır (uyarı yok).
  - **Sıfır fiyat**: satışta, siteden kalkmamış, stoğu olan (ya da stoksuz satılan) ürünün en düşük fiyatı `maxPrice` sınırında ya da altında.
- **Uyarının ömrü** (`SmartAlerts`, `AutomationId`): otomasyon başına aynı konu için tek süren kayıt (`UX_SmartAlerts_OpenByAutomation`);
  durum düzelince ya da ömrü dolunca `ResolvedDate`. Kullanıcı kapatırsa `DismissedDate`. Sessizlik süresi içinde yeniden oluşan durum
  listede açılır ama bildirim gitmez. Otomasyonun aynı anda bulduğu uyarılar tek bildirimde toplanır; bildirim
  `/smart-alerts?automation=<id>` açar.
- **Mail ayrı yazılmaz, ortak bildirim yapısından gider** (2026-12-17): bütün olay tipleri `SupportsEmail: true`'dur, firma olay olay
  Ayarlar → Bildirimler'den açar (varsayılan kapalı). Alıcılar bildirimin alıcılarıdır (Otomasyonlar menüsü olan kullanıcılar).
  Mailde yakalanan konular satır satır yazılır (`SmartAlertNotificationTexts` → `EmailBody`, en çok 50 satır); telefonda kısa metin kalır.
- **SMS de ortak bildirim yapısından gider** (2026-12-18, kullanıcı isteği): olay tipleri `SupportsSms: true`'dur; firma olay olay
  Ayarlar → Bildirimler'den açar, SMS terminalini aynı bölümde seçer. Metin telefondaki kısa metindir.
- **Uçlar** (`api/SmartAlerts`, şirket kullanıcıdan): `GET overview`, `POST settings/save`, `POST products/sync`, `GET automations/catalog`,
  `GET automations`, `POST automations/save`, `POST automations/set-enabled`, `POST automations/delete`, `POST products/paged`,
  `GET product-groups`, `GET product-groups/{id}`, `POST product-groups/save`, `POST product-groups/delete`,
  `POST alerts/paged`, `POST alerts/dismiss`. Değiştiren uçlar ekranın menüsüne bağlıdır: otomasyon uçları (`automations/*`)
  Otomasyonlar'ın (`MenuUrls.SmartAlerts`, `/smart-alerts`), ürün grubu kaydetme / silme (`product-groups/save`, `product-groups/delete`)
  Ürün Grupları'nın (`MenuUrls.SmartAlertProductGroups`, `/smart-alerts/product-groups`), ürün arama (`products/paged`) ikisinden birinin
  (`[MenuAccessRequired(ilk, öteki…)]`: biri açıksa yeter, AI işi ilk menüye bakar), uygulama ayarı ve ürün listesini okutma
  (`settings/save`, `products/sync`) Ayarlar'ın (`MenuUrls.SmartAlertSettings`) menüsünü ister (2026-12-16: otomasyonlar Ayarlar'dan
  Otomasyonlar sayfasına taşındı).
  `automations/save`'de `ProductIds`, `ProductGroupIds` ve `Customers` listenin tamamıdır (müşteride `Id`'si tutan güncellenir, olmayan
  silinir, kalan eklenir); `product-groups/save`'de `ProductIds` de öyledir.
- **Scriptler** `Migrations/SmartAlerts/2026-12-14/`: `AddSmartAlerts.sql` (tablolar; gömülü, `AppSchemaInstaller` API açılırken kurar),
  `AddSmartAlertsMenus.sql` (menüler, rol, uygulama kaydı, "Hepsi Birlikte" ve deneme lisansı; elle). `2026-12-15/`:
  `AddSmartAlertRuleProducts.sql`, `AddSmartAlertBlacklist.sql`, `AddSmartAlertOrderCancelledDate.sql` (gömülü, eski yapı),
  `AddSmartAlertAutomations.sql` (otomasyon tabloları, `AutomationId` kolonları, eski kurallardan kalan süren uyarıları kapatır; gömülü),
  `RemoveSmartAlertCheckJob.sql` (eski işin `dbo.BackgroundJobs` kaydı; API yayınından sonra elle), `AddSmartAlertsLicence.sql` (tekil
  lisans; elle, fiyat sonra Lisanslar ekranından değişir). `2026-12-16/RemoveOldSmartAlertRules.sql` (elle): eski kuralların uyarıları,
  zildeki bildirimleri, bildirim tipleri (`SA_BEST_SELLER_*`, `SA_SHIP_DEADLINE`, `SA_ORDER_FLOW_STOPPED`, `SA_RETURN_RATE`) ve kural
  tabloları (`SmartAlertRuleSettings`, `…RuleValues`, `…RuleProducts`) silinir; tablolar artık kurulmaz, kalmışsa
  `AddSmartAlertAutomations.sql` açılışta kaldırır. `2026-12-16/AddSmartAlertProductGroups.sql`: ürün grubu tabloları (gömülü,
  `SmartAlertProductGroups.Tables.sql`; API açılırken kurulur). `2026-12-17/AddSmartAlertAutomationDates.sql`: otomasyonun tarih
  kolonları (gömülü, `SmartAlertAutomationDates.Fields.sql`). `2026-12-18/AddSmartAlertProductGroupsMenu.sql`: Ürün Grupları menüsü ve
  Otomasyonlar'ı gören rollere eşleşmesi (elle, client + API yayınından hemen sonra; çalışmadan kimse grup kaydedemez).
  - **Koddan kalkan bildirim tipi tabloda kalır** (`SyncTypesAsync` yalnız ekler / günceller, silmez; eski bir API açılırsa yeni tipleri
    silmesin diye): olay kaldırılınca `SA_<kod>` satırı scriptle silinir, yoksa Bildirimler bölümünde boşuna görünür.

### Sepet Hatırlatma — CartReminder uygulaması (2026-12-17)

Ödeme adımında yarım kalan siparişin ("ödemesi bulunmayan sipariş") müşterisine hatırlatma SMS'i gider; firma açtıysa SMS'e o
müşteriye özel hediye çeki eklenir. Katmanlar `Core/CartReminder.Domain`, `Core/CartReminder.Application`,
`Infrastructure/CartReminder.Persistance` (`CartReminderDbContext`, `AddCartReminderServices(connectionString)`); uygulama kodu
`CART_REMINDER`, hatalar `CartReminderErrors` (`CARTREMINDER_0xx`), sabitler `CartReminderCodes`.

- **Site katmanı:** siparişi `ICartReminderOrderSource`, çeki `ICartReminderVoucherProvider` okur / açar (`Concretes/Sources`):
  Ticimax, ikas, Shopify. Yeni site = iki sınıf + DI; gönderim, ayar ve ekran kodu değişmez, site listesinde kendiliğinden çıkar.
  Çek açamayan sitede çek uyarlayıcısı yazılmaz, çek açılamaz.
  - **Sitenin özellikleri panele `Features` ile gider** (`CartReminderSiteFeatures`, site seçeneklerinde): sipariş numarası var mı
    (`HasOrderNumber`), numarayla gönderilir mi (`CanSendByNumber`), çekin hangi seçenekleri sitede vardır (`VoucherOptions`,
    `CartReminderCodes.VoucherOptions`) ve ürün grubunun adı (`CategoryLabel`: Kategori / Koleksiyon). Sitede olmayan seçenek
    siteye gönderilmez, kaydedilmez (Shopify'da marka); geçerli yer denetimi yalnız Ticimax'te.
  - **Kaydın anahtarı `OrderNumber`'dır, ekranda `DisplayNumber` görünür.** ikas ve Shopify'da sipariş ödeme tamamlanınca açılır;
    kayıt yarım kalan ödemedir (checkout), anahtarı onun kimliğidir. `DisplayNumber`: Ticimax sipariş no, Shopify "#123…", ikas
    null. Müşterinin bildiği numara yalnız Ticimax'te olduğundan `{OrderNumber}` yalnız orada dolar; öteki sitede şablondaki
    "{OrderNumber} numaralı" sözü kendiliğinden çıkar. `GET unpaid-orders` anahtarı `reference` ile döner, `POST send` onu da kabul
    eder; ikas'ta numarayla gönderilmez.
- **Bir siparişe yalnız bir SMS gider (kullanıcı isteği):** kayıt `dbo.CartReminderMessages`'ta şirket + site + sipariş no ile
  tekildir; gönderimden önce tek sorguyla ayrılır (`CartReminderSender.TryClaimAsync`), aynı anda çalışan ikinci tur ya da panel onu
  alamaz. SMS firmasından cevap gelmezse (`SMS_HTTP`) kayıt "sonuç bilinmiyor" ile kapanır, **bir daha gönderilmez**; firma
  SMS'i açıkça reddederse en çok 3 kez denenir. Ayrıca aynı numaraya `PhoneCooldownDays` (varsayılan 7) içinde ikinci SMS gitmez.
- **Ödemesiz sipariş (Ticimax):** durumu ön sipariş (0) ya da ödeme bekliyor (3), onaylı ödemesi yok, ödenen tutarı 0. Havale,
  kapıda ödeme, cari, mağazada öde gibi sonradan ödenenler, pazaryeri siparişleri ve iptal / iade / silinenler sayılmaz.
- **ikas:** `listAbandonedCheckouts` (kurtarılmamış; tarihi müşterinin son hareketi), `IIkasCheckoutService`. Devam adresi
  `{mağaza}/checkout?id=…&step=info` (`@ikas/storefront`'tan doğrulandı). Çeki `IIkasCouponService` açar: kupon kampanyaya bağlıdır,
  aynı gün aynı ayarla açılan kuponlar tek kampanyada toplanır ("Sepet Hatırlatma · %10 · son gün …"); kupon yalnız o müşteriye.
  v1 / v2 GraphQL farkı (`api_version`) serviste. İzin: siparişler, müşteriler, kampanyalar (okuma / yazma).
- **Shopify:** `abandonedCheckouts` (açık, kurtarılmamış), `IShopifyCheckoutService`; devam adresi (`abandonedCheckoutUrl`) yalnız
  tek kayıt okunurken istenir, korumalı müşteri izni yoksa adressiz okunur ve SMS mağaza adresiyle gider. Çeki
  `IShopifyCouponService` açar (`discountCodeBasicCreate`, yalnız o müşteriye; ürün grubu koleksiyondur). İzin: `read_orders`,
  `read_customers`, `write_discounts`, `read_products`.
- ikas ve Shopify'da müşteri kaydı olmayan (misafir) ödemeye SMS izni sayılmaz, çek açılmaz; sonraki sipariş e-postayla da aranır.
  Gönderimden hemen önce sipariş siteden yeniden okunur; bu arada ödendiyse ya da müşteri yeni sipariş verdiyse SMS gitmez.
- **İş `CART_REMINDER_DISPATCH`** (varsayılan 300 sn): her şirkette siparişler okunur, kayıt açılır, süresi gelenler gönderilir.
  Uygulama açılmadan önceki siparişlere (`ActivatedDate`) kendiliğinden SMS gitmez. SMS yalnız `SendStart`–`SendEnd` (Türkiye saati)
  arasında gider. Site okunamazsa imleç ilerlemez, sipariş atlanmaz.
- **SMS izni** (`RequiresSmsPermission`, varsayılan açık): yalnız sitede SMS izni olan üyeye gider.
- **Hediye çeki** (`dbo.CartReminderVoucherSettings`, varsayılan kapalı): tutar (TL) ya da oran (%), en az alışveriş, süre (gün),
  kullanım sayısı, kod ön eki, indirimli ürünlerde geçme, kampanyayla birleşme, ücretsiz kargo, kategori / marka, geçerli yerler
  (web, mobil site, Android, iOS). Çek yalnız o üyeye açılır, kodu SMS gitmeden kayda yazılır; yeniden denemede ikinci çek
  açılmaz. Açılamazsa SMS çeksiz metinle gider, nedeni kayıtta ve `status`'ta görünür.
  - **Ticimax çekini `ITicimaxGiftVoucherIssuer` açar (iade talebinin çeki de onu kullanır), `CreateGiftVoucherAsync` doğrudan
    çağrılmaz.** Ticimax indirim tipinin (0 / 1) hangisinin yüzde olduğunu yazmaz: ilk çekten önce zararsız bir deneme çeki
    (`DENEME…`, değeri 1, yalnız o gün, en az 1.000.000 TL) açılıp geri okunarak öğrenilir, API yeniden başlayınca yinelenir. Asıl
    çek de geri okunur; indirimi istendiği gibi değilse kodu müşteriye verilmez (`TICIMAX_022`).
- **Metinler** (`Template`, `VoucherTemplate`): yer tutucular `CartReminderMessageRenderer`'dadır ve `GET settings` ile döner; çekli
  metinde çek kodu zorunludur.
- **Uçlar** (`api/CartReminder`, şirket kullanıcıdan): Ayarlar'ın menüsüyle (`MenuUrls.CartReminderSettings`) `GET settings`,
  `POST settings/save`, `rules/save`, `templates/save`, `voucher/save`, `GET voucher/scopes` (kategori / marka), `GET status`,
  `POST test-sms`; Hatırlatmalar'ın menüsüyle (`MenuUrls.CartReminder`) `POST messages/paged`, `GET unpaid-orders` (son 24 saatin ödemesiz
  siparişleri), `POST messages/send` (kayıttan), `POST send` (sipariş numarasıyla). Elle gönderim de aynı tek SMS kuralına uyar.
- **Bildirim** `CART_REMINDER_FAILED` (mail de gidebilir): SMS'ler gönderilemediğinde, turda bir kez.
- **Scriptler** `Migrations/CartReminder/2026-12-17/`: `AddCartReminder.sql` (tablolar; gömülü, API açılırken kurulur),
  `AddCartReminderMenus.sql` (menüler, rol, uygulama kaydı, "Hepsi Birlikte" ve deneme lisansı; client yayınından sonra elle),
  `AddCartReminderDisplayNumber.sql` (`DisplayNumber` kolonu; gömülü).

---

## 11. ⚠️ Kural İhlali Uyarı Politikası

Copilot, aşağıdaki ihlallerden herhangi birini tespit ederse **kodu uygulamadan önce kullanıcıyı uyarır**,
sebebini açıklar ve doğru yaklaşımı önerir.

| # | İhlal Kategorisi | Örnekler |
|---|-----------------|----------|
| 1 | **Onion Architecture** | Domain'e EF Core/ASP.NET referansı; Application'dan Persistance'a bağımlılık; Persistance'tan Api'ye referans |
| 2 | **DI Kuralları** | Somut sınıf inject etme (`new XxxService()`); Controller'a repository inject etme; `ServiceRegistration` dışında DI kaydı |
| 3 | **Controller Sorumluluğu** | Controller içinde entity oluşturma, DTO↔Entity mapping, null check, iş mantığı yazma; parametreyi rota segmentinden (`{companyId:guid}`) veya query'den (`[FromQuery]`) alma — hepsi `[FromBody]` istek modelinde olmalı |
| 4 | **Service Sorumluluğu** | Entity dışarı sızdırma (DTO yerine entity döndürme); Controller'ın yapması gereken HTTP concern'leri service'e koyma |
| 5 | **Repository Sorumluluğu** | Repository'de iş mantığı; Service bypass edip controller'dan doğrudan repository çağırma |
| 6 | **Auth Yapısı** | Public olması gereken endpoint'e `[Authorize]`; CRUD endpoint'ten `[Authorize]` kaldırma; düz metin şifre saklama |
| 7 | **Hata Yönetimi** | `AppErrors` yerine doğrudan `throw new Exception()`; Middleware bypass eden try/catch; standart dışı hata yanıtı (ApiResponse kullanmama) |
| 8 | **Middleware** | Pipeline sırasını bozma; ExceptionHandling'i kaldırma/devre dışı bırakma |
| 9 | **Naming & Convention** | `nameof(GetByIdAsync)` ile `CreatedAtAction` (Async suffix sorunu); Async metoda suffix koymama; DTO'yu record yerine class yapma |
| 10 | **Genel Clean Code** | Tekrarlanan kod (DRY ihlali); Anlamsız isimlendirme; Gereksiz yorum; Kullanılmayan using/değişken |

**Uyarı Formatı:**
```
⚠️ KURAL İHLALİ: [Kategori]
Sebep: ...
Doğru yaklaşım: ...
```

---

## 12. Pazaryeri / E-Ticaret Entegrasyon Referansları

Dış API dokümantasyonları ve projedeki karşılıkları. Interface'ler `Core/Extension.Application/Services/Marketplace/`, implementasyonlar
`Infrastructure/Extension.Persistance/Concretes/Services/{Marketplace|Website|Cargo}/` altındadır. HTTP giriş noktası
`ExtensionController` (`api/extension/{provider}/...`), AI tool giriş noktası `MarketplaceToolRouter`'dır.

- **Yeni AI tool'u** sağlayıcının kendi partial dosyasına yazılır (`MarketplaceToolRouter.{Ticimax,Ikas,HepsiburadaExtra,…}.cs`):
  dosya bir `ProviderToolSet` (sağlayıcı kodu, tool tanımları, çalıştırıcı) kurar, `_extraToolSets`'e eklenir;
  `GetTools` / `CanHandle` / `ExecuteToolAsync` ona kendiliğinden bakar, ana dosyadaki `switch`'ler büyütülmez.
  - Kaydı değiştiren tool'un açıklamasında "Bu bir yazma işlemidir … yalnızca kullanıcı … açıkça onayladıktan sonra
    çağır" yazar ve önce mevcut değeri okutacak tool'u söyler. **Tip bu ifadeden okunur** (`ExtensionToolTypes.FromDescription`:
    "yazma işlemidir" geçen tool `WRITE`, diğerleri `READ`); ifadeyi yazmayan yazma tool'u okuma sayılır ve açık başlar.
    Bu tool'larda onay yalnız talimattadır; para iadesi ve sipariş iptali bu yüzden ayrı tool olarak yazılmaz. **Geri alınması
    zor işlem onay kapısından geçer**: `IMarketplaceToolRouter.RequiresApproval` true dönen tool'u `AiChatService` router'a değil
    `IMarketplaceChangeChatTool`'a verir. İlk çağrı yalnız özet ve `changeId` döner; iş, kullanıcı sonraki mesajında onaylayınca
    gösterilen hâliyle bir kez yapılır (başarısız olursa da onay tükenir). Onay kaydı tool sonucunda durur, ortak okuyan
    `AiChatActionApproval`'dır (`send_report_mail` de onu kullanır); yeni kapı yazılmaz. Kapıdan geçen tool'lar
    `MarketplaceToolRouter.Approval.cs` → `ApprovalTools`'tadır (tool adı → `FindChangeErrorAsync` denetimi; denetim kaydı
    okuyabilir, değiştirmez, hatayı metin döner): `ikas_run_api_change`, `trendyol_send_invoice_link`, `ticimax_update_order_status`,
    `ticimax_update_stock`, `ikas_update_stocks`, `ikas_update_prices`, `ikas_fulfill_order`, `ikas_update_package_status`,
    `shopify_run_api_change`, `shopify_update_stocks`, `shopify_update_prices`, `shopify_fulfill_order`, `shopify_update_fulfillment`
    (Ticimax / ikas / Shopify hazır yazma tool'larının denetimi servisteki istek doğrulamasıdır — `TicimaxService.Validate…` /
    `IkasService.Validate…` / `ShopifyChatService.Validate…`, `Validated<T>` —, gönderimde aynısı yeniden çalışır). Tool'un tanımına `MarketplaceChangeApproval.ChangeIdArgument` parametresi
    (`ChangeIdParameter()`), açıklamasına `ApprovalFlowRule` eklenir; "yazma işlemidir" ifadesi yine yazılır.
  - **Sağlayıcı zaman aşımı hata sonucudur** (`ExecuteToolAsync`): kullanıcının iptali dışındaki `OperationCanceledException`
    (HttpClient zaman aşımı) `ProviderTimeoutMessage` ile başarısız sonuç döner, sohbetin cevabı düşmez. ikas'ın okunamayan
    cevabı (`RunGraphQlQueryAsync`, `JsonException`) boş sayfa sayılmaz, `IkasApiException` fırlatır.
  - **Varyasyonlu / satırlı kayıt döndüren tool modele kısaltılmış kaydı da verir** (`MarketplaceToolResult.ModelDataJson`,
    `MarketplaceToolRouter.ModelData.cs`): önizleme iç listeleri 5'e, nesneleri 20 alana, derinliği 4'e keser; ürünün bedenleri,
    siparişin müşterisi / satırları böyle kayboluyordu. `ModelDataJson` ham sonuç yerine önizlemeye girer (zarf, satır sınırı,
    ekran / Excel bilgisi aynı kalır, iç listeler 100'e kadar gider, alanları araç seçtiği için 20 alan sınırı yoktur; 2026-12-19'a
    kadar vardı, 20'yi aşan ikas siparişinin faturası / satırları ve satış özetinin fatura dağılımı modele gitmiyordu); ekrandaki
    tablo ve Excel ham sonuçtan çizilir. Kayda alan eklerken 40.000 karakter sınırı akılda tutulur (10 ikas siparişi ≈ 16 KB).
    `ModelResultJson`'dan farkı budur (o önizlemeyi tamamen atlar). Kullanan: `ticimax_get_products`, `ticimax_get_stocks`,
    Ticimax / ikas / Shopify satış özetleri, `ikas_get_products`, `ikas_get_orders`, `shopify_get_orders`, `shopify_get_order_list`.
  - Tool eklenince "Neler yapabilirim?" listesine (`dbo.ExtensionChatFeatures`) idempotent scriptle özellik de eklenir.
  - Açılıştaki eşitleme (`ExtensionFunctionToolSyncHostedService`) bütün araçları tek kayıtla yazar: bir araç tabloya sığmazsa
    (açıklama en çok 4000 karakter) hiçbiri yazılmaz, yeni araç izin satırı almadığı için sohbete çıkmaz. Hata yalnız uyarı
    olarak loglanır; yeni araç yayından sonra tabloda (`dbo.ExtensionFunctionTools`) görülerek denetlenir.
  - **Sipariş listeleyen tool `OrderListTools`'a eklenir** (`MarketplaceToolRouter.ResultView.cs`): zorunlu `resultView`
    (`list` / `count`) parametresi ve toplam (`MarketplaceToolResult.TotalCount`) oradan gelir, tanıma elle yazılmaz.
    Kullanıcı sayı sorduysa `IsShownOnScreen = false` olur ve ekrana kart çizilmez. Yanıtında toplam farklı adla ya da
    gövdenin dışında dönen sağlayıcı `TotalCount`'u kendisi doldurur (örn. ikas). Yalnız özet dönen tool
    `SummaryTools`'a yazılır.
  - Sohbette en fazla 10 sipariş çizilir (`AiChatRenderPayloadBuilder.MaxRenderPayloadOrderCards`; client'ta birden çoğu kısa
    tabloda, satıra basınca kart açılır, tek sipariş kartta), toplam blokta `TotalCount` olarak gider. Sağlayıcının ham yanıtı
    mesaja (`RenderPayloadJson`) yazılmaz. **Sipariş ekrana çizilecekse önizlemeye `previewNote` (`OrderListNote`) eklenir**
    (`AiChatRenderPayloadBuilder.RendersOrderCards`): model aynı siparişleri tabloyla yeniden yazmaz, kullanıcı kolon saymış olsa
    da; tabloda olmayan bilgiyi (telefon, kargo no) kısa liste verir (2026-12-19'a kadar 10 satırlık tablo + 10 kart çıkıyordu).
  - Geçmişteki araç çağrısı ve sonucu modele hep çift gider (`AiToolCallPairer`); eşsiz sonuç OpenAI'ın isteği
    reddetmesine (400) ve sohbetin kilitlenmesine yol açar. `AiMessages.CreatedDate` `datetime`'dır (~3 ms'ye yuvarlanır):
    sıra zaman damgasına dayanıyorsa kayıtlar arası en az 10 ms bırakılır.
  - ⚠️ Trendyol `GET /orders`'ın `startDate` / `endDate` filtresi siparişin değil **paketin son hareketinin** tarihine
    bakar ve `totalElements` paket sayısıdır; "bugün kaç sipariş" bununla cevaplanmaz. Sayı
    `ITrendyolService.GetOrderSummaryAsync`'ten (`trendyol_get_order_summary`) alınır: paketler gezilir, sipariş
    tarihine göre süzülür, sipariş numarasıyla tekilleştirilir. `orderDate` Türkiye saatinin UTC gibi yazılmış hâlidir
    (saat farkı eklenmez). Sipariş listesi de aynı taramadan gelir (`TrendyolOrderScan`), sayısı özetle aynıdır; paketin
    son hareketine göre liste yalnız `dateType = lastMovement` ile istenir.
  - Trendyol'un `status` süzgeci paketin **güncel** durumuna bakar: bugün faturalanıp kargoya verilen paket `Invoiced`
    ile gelmez. "Bugün faturalananlar / kargoya verilenler" `dateType = statusDate` ile istenir: bütün durumlar okunur,
    paketin o duruma geçtiği an `packageHistories`'ten bulunur (tarihleri `orderDate`'in tersine UTC'dir).
- **AI Sohbet'te Excel** (`POST api/ConversationExports/excel`, `AiChatExportService`): liste çizilen yanıtın altında
  "Excel indir" düğmesi çıkar. Mesajda yalnız kaynağı saklanır (`AiChatRenderPayload.Export`: tool + argümanlar); düğmeye
  basılınca tool bütün sayfalarıyla yeniden okunur (en çok 10.000 kayıt), dosya yanıtta döner, sunucuda saklanmaz. Her
  istekte konuşmanın şirketi, tool izni ve tool'un okuma tipinde olduğu yeniden denetlenir. Kaynağı olmayan eski mesajda
  düğme çıkmaz. AI'a düğmeyi `AiChatInstructionBuilder.ExcelInstruction` anlatır (her şirkette); Bilgi Bankası'na bunun
  tersini söyleyen talimat yazılmaz (eski "Excel çıktısı yoktur" cümlesi: `Migrations/Ai/2026-12-12/AllowAiChatExcelExport.sql`).
  - **Yeni listeleme tool'u `MarketplaceListCatalog`'a eklenir** (başlık, tür, sayfalama); orada olmayan liste Excel'e
    aktarılamaz. Yalnız okuma tool'u yazılır. Kolonlar türe göre `AiChatServices/Export/ExportLayout`'tadır (sipariş
    satırı başına bir satır); durum adları `MarketplaceStatusLabels`'tan gelir. Türü belli olmayan liste ve ERP sorguları
    `GenericSheetBuilder` ile kendi alanlarından yazılır, ERP sorgusu `Page` / `PageSize` ile sayfa sayfa okunur.
  - Geciken siparişler: sipariş kolonlarından "Kargoya Son Teslim" ve "Gecikme (Gün)" (`OrderShippingDeadline`) siparişin
    `agreedDeliveryDate` alanından ve henüz kargolanmamış durumlardan hesaplanır. Kargoya son teslim tarihi veren yeni
    sağlayıcının listesi bu alanı bu adla döndürür; vermeyen sağlayıcıda iki kolon boştur.
- **AI Sohbet'te özel rapor** (`create_report`, `Ai.Persistance/Concretes/Services/Reports/`): model raporun yalnız tarifini
  yazar (`AiReportDefinition`: kaynak listeler, dönem, süzgeç, gruplama, hesap); hesabı sunucu yapar (`AiReportRunner` →
  `ReportTableBuilder`), model toplamı kendisi hesaplamaz. Araç eklentinin değil sohbetindir, Araç İzinleri'nde yer almaz;
  okuduğu her kaynağın izni `IAiChatListReader`'da denetlenir (Excel ile ortak). Kaynaklar `MarketplaceListCatalog`'daki
  listeler ve ERP'nin okuma sorgularıdır; birkaç eklenti tek raporda birleşir, kolonlar Excel'deki başlıklarıyla anılır.
  - Yanıtta tarif `AiChatRenderPayload.Report`'ta saklanır, blok tipi `report`'tur. Kaydederken tarif istemciden alınmaz,
    mesajdan okunur; liste yanıtı (`Export`) da bütün kolonlarıyla rapor olarak kaydedilir. Şu an kaydı olmayan rapor da
    çizilir (boş tablo), kaydedilir ve zamanlanır: "gecikenleri her sabah gönder" isteği geciken yokken de kurulabilir.
  - Kayıtlı rapor (`dbo.AiReports`) sonucu değil tarifi tutar, her açılışta kaynaklar yeniden okunur (5 dk önbellek). Dönem
    görelidir (`AiReportPeriods`); tarih argümanına `ReportDateArguments` yazar ve sağlayıcının tek çağrıdaki en uzun
    aralığını aracın açıklamasından okuyup ("en fazla 7 gün") dönemi böler. Yeni listeleme tool'unun açıklamasına sınır bu
    biçimde yazılır.
  - Kayıtlı rapor sohbette adıyla açılır (`open_saved_report`, `AiSavedReportChatTool`): kullanıcının görebildiği raporların
    adları (en son düzenlenen 50) aracın açıklamasında modele verilir; ad sunucuda eşleştirilir (`AiSavedReportMatcher`), birden
    çok rapora uyan ya da bulunamayan ad çalıştırılmadan seçenek olarak döner. Aynı adda kullanıcının kendi raporu açılır.
    Yanıtın bloğu `SavedReportId` taşır; ekranda "Raporu kaydet" yerine "Raporu aç" çıkar. İki aracın sonucu
    `AiReportChatResponse`'ta kurulur.
  - Yetki: kullanıcı kendi raporunu ve şirketinde paylaşılanı görür, yalnız yazan değiştirir / siler / zamanlar; diğerleri
    "bulunamadı"dır (`AiReportAccess`).
  - **Birden çok kaynaklı arama:** kaynak `key` alır; `forEach` bir aracı önceki kaynağın kolonundaki her değer için bir kez
    çağırır (en çok 100 değer, sırayla; sonuç satırına "Aranan Değer" kolonu eklenir); `links` ana tabloyu başka kaynakla bir
    kolon üzerinden eşleştirir (`keep`: `matched` / `unmatched` / `all`, isteğe bağlı kolon getirir, gelen kolonun adı
    "{key} {başlık}"); süzgeçte `valueColumn` iki kolonu karşılaştırır. Bağlanan kaynak ana tabloya karışmaz. Okuma aracı
    (katalogda olmayan, Araç İzinleri'nde açık, salt okunur pazaryeri aracı) tek kayıt dönen arama olarak da kaynak olur
    (`AiChatListReader.ReadLookupAsync`); aramalardan biri başarısız olursa rapor hata verir ("yok" sayılmaz). Eşleştirme
    `ReportTableBuilder`'dadır; `emptyMessage` / `resultMessage` (`{adet}`) cevabın cümlesidir.
  - **Kısayol (`/ad`, `AiReports.Command`):** kullanıcı cevabın ardından "bunu /ad olarak kaydet" deyince model tarifi
    `create_report`'un `shortcut` alanıyla bir kez yazar, sunucu raporu kaydeder (aynı adlı kendi kısayolu varsa tarifi
    günceller). Sonra mesaj yalnız `/ad`'dan oluşuyorsa (`AiReportCommands.TryParseMessage`) `AiChatService.ProcessTurnAsync`
    modeli çağırmaz: `IAiReportShortcutService` kayıtlı raporu çalıştırır, cevap ve rapor bloğu normal cevap gibi kaydedilir;
    kredi denetlenmez, `AiRequestLogs`'a yazılmaz. Ad 2-50 karakter (harf, rakam, `-`, `_`; Türkçe harf karşılığına çevrilir),
    kullanıcının raporları arasında tekildir, `/reply` olamaz. Aynı ad önce kullanıcının kendi raporunda, yoksa şirkette
    paylaşılan en yeni raporda aranır. Uçlar: `GET shortcuts` ("/" listesi), `POST command/{id}` (boş değer kaldırır). Kolon
    `Migrations/Ai/2026-12-16/AddAiReportCommand.sql` (`AiCostSchemaInstaller` API açılırken kurar).
    `create_report` araç kataloğunda durduğu için ilk cümlesi (katalogdaki özeti) kısayolu anar ve sohbetin sabit talimatında
    `AiReportChatTool.ShortcutInstruction` vardır; ikisi yokken model isteği hafızaya ya da özel sorguya yazıyor, "kaydedemem"
    diyordu. Kaydedilmemiş ERP sorgusu (`run_query`) kısayolda kaynak olamaz: önce `save_custom_query`, kaynak `run_custom_query`.
  - Sohbetten gönderme (`send_report_mail`, `AiReportMailChatTool`): "bu raporu yarın 9'da Ayşe'ye gönder". Adı söylenen kayıtlı
    rapor, yoksa sohbetteki son rapor / liste gider (kaydedilmemişse kaydedilir, `SaveFromChatAsync`; aynı tarif daha önce
    kaydedildiyse o kullanılır). Rapor aynı yanıtta hazırlanmış olabilir ("Trendyol'da gecikenleri bana mail at"). Yalnız
    kullanıcının kendisine ve hemen giden mail onay istemez; boş rapor hemen gönderilmez. Diğerlerinde **onayı sunucu denetler**
    (`AiChatActionApproval`): model `confirmed` dese de iş, aynı özet önceki bir yanıtta gösterilmediyse yapılmaz; rapor,
    alıcı, zaman ya da not değişirse özet yeniden gösterilir, onay tek kullanımlıktır. Alıcı adı şirket kullanıcılarından
    bulunur; dış adres yalnız kullanıcı bu sohbette kendisi yazdıysa kabul edilir (listede / dosyada geçen adrese gitmez).
    Zamanlama sohbetten yalnız kurulur; değiştirme ve kaldırma Özel Raporlar ekranındadır.
  - Mail (`AiReportMailer`): varsayılan mail hesabından (`IMailSettingService.SendFromDefaultAsync`) alıcı başına ayrı mail,
    yanıt adresi gönderen kullanıcı, ekte Excel. Şirket kullanıcısı olmayan adres `AllowExternal` onayı ister; bir raporda
    en çok 10 alıcı, şirket başına 24 saatte 200 mail. Her gönderim `dbo.AiReportDeliveries`'e yazılır.
  - Zamanlama (`AI_REPORT_MAIL` işi, `AiReportScheduleSender`): oturum yoktur; rapor, yazan kullanıcı adına ve **şirketin**
    tool izinleriyle okunur. Yazan engellenir ya da şirketten ayrılırsa zamanlama kapanır; engellenen alıcıya mail gitmez.
    Rapor hazırlanamazsa 15 dk arayla 3 kez denenir, sonra sahibine haber verilir. Mail gitmeye başlayınca yeniden denenmez
    (aynı rapor iki kez gitmesin). Bir raporun en çok 10 zamanlaması olur: düzenli (`daily`, `weekly`, `monthly`) ya da tek
    seferlik (`once` + `RunDate`, en fazla bir yıl sonrası). Tek seferlik zamanlama mail gitmeden hemen önce silinir; sonucu
    `AiReportDeliveries`'te kalır. Sabit tarihli rapor düzenli gönderilmez, bir kez gönderilebilir.
  - Rapor bildirimleri (`AiReportPushNotifier`): `AC_REPORT_RECEIVED` raporu alan şirket kullanıcısına, `AC_REPORT_SENT` ve
    `AC_REPORT_FAILED` zamanlamayı kurana gider (elle gönderen sonucu ekranda görür). Alıcının rolünde `/ai-chat/saved-reports`
    menüsü olmalıdır. Bildirimde rakam yazmaz; bildirim hatası gönderimi başarısız saymaz.
- **AI Sohbet'ten mail** (`AiChatServices/Mail`): rapor dışındaki mail. Günlük 200 sınırı raporlarla ortaktır
  (`AiCompanyMailLimit`, `AiReportDeliveries` + `AiChatMails` toplamı); AI Sohbet'ten mail gönderen yeni iş de bu sınırı sayar.
  Gönderim `AiChatMailer`'dadır (rapor maili gibi alıcı başına ayrı mail, yanıt adresi gönderen, gönderen adı "Ad Soyad
  (BGZHUB)"), metin `AiChatMailComposer` ile HTML olur (cevabın markdown'ı; ham HTML basılmaz). Her gönderim
  `dbo.AiChatMails`'e yazılır (adresler, konu, sonuç; metin saklanmaz).
  - Cevabı mail atma (`AiChatMailsController`, `POST send`, ekrandaki "Mail ile gönder"): metin client'tan değil mesajın
    kaydından okunur, soru mailin başına konur; AI'nın hazırladığı dosya, yoksa rapor / listenin tamamı (Excel) eklenir
    (okunamazsa ya da 10 MB'ı aşarsa eksiz gider).
    `ToSelf` ("Bana Gönder") alıcıları okumaz, adresi kullanıcının kaydından alır.
  - Sohbette mail yazdırma (`send_mail`, `AiChatMailChatTool`): AI'nın yazdığı serbest metin; dosya eklemez (liste ve
    zamanlama `send_report_mail`'dedir). Onay `send_report_mail`'deki gibi `AiChatActionApproval` ile sunucuda: yalnız
    kullanıcının kendisine giden mail onaysız, diğerinde önizleme (alıcılar, konu, metin) gösterilir, onayda metin
    önizlemenin kaydından okunur (model değiştiremez). Alıcılar `AiReportMailRecipientResolver` ile çözülür.
- **AI Sohbet'te grafik** (`AiChatChartBuilder`): grafiği model değil sunucu kurar; model yalnız tabloyu getiren aracı seçer.
  Veri `AiChatTableData.Chart`'ta (tablonun ekrandaki 10 satırından değil sonucun tamamından) mesajla saklanır. Tek kolona göre
  gruplanan raporda tarih `line` (kaydı olmayan gün / hafta / ay eklenir: adet ve toplamda 0, ortalamada ve eksik okunan
  raporda boş), ad `bar` (ilk 15); listede tarih `column`, ad `bar` olur. Çizilemeyen tabloda alan boştur, ekranda düğme
  çıkmaz. Kullanıcı grafik istediyse (`IsRequested`) ya da seri en az 5 noktalıysa cevap grafikle açılır (`IsOpen`).
- **AI Sohbet'te devam soruları** (`AiChatFollowUps`): model cevabın son satırına `[[DEVAM]] soru | soru` yazar; sunucu satırı
  ayırır, mesaja ve geçmişe yalnız cevabın metni yazılır, sorular `AiChatRenderPayload.FollowUpQuestions`'ta döner (en çok 3).
  Cevabı metin olarak kullanan yeni kod `AiChatFollowUps.Split`'ten geçen metni kullanır. Müşteri kaydına bağlı sohbette
  istenmez.
- **Sohbetlerde arama** (`ConversationService`, `SearchTerm`): mesaj metninde harf büyüklüğüne ve aksana duyarsız
  (`Latin1_General_100_CI_AI`, ı / İ → i) arar, bağlı müşterinin adına da bakar. Listede dönen `FirstMessage` (ilk kullanıcı
  mesajı) sohbetin adıdır.
- **Araç izinleri**: sohbet bir tool'u ancak kodda varsa, `dbo.ExtensionFunctionTools`'ta genel kaydı (`CompanyId = null`)
  `IsActive = 1` ise ve şirket izin verdiyse sunar (`AiChatService` → `IExtensionToolPermissionService.GetToolAccessAsync`,
  60 sn önbellek; izin değişince bu sunucuda hemen düşer). Şirketin izni `dbo.CompanyExtensionToolPermissions.IsAllowed`,
  kayıt yoksa tool'un `IsAllowedByDefault` değeridir. Kapalı tool'lar modele talimat olarak bildirilir
  (`AiChatInstructionBuilder.BuildClosedToolsInstruction`). Nebim araçları da bu yapıdadır; kaydı henüz yazılmamış Nebim
  aracı açık sayılır (`ExtensionToolAccess.IsClosed`).
  - Tool kayıtları API açılışında koddan eşitlenir (`ExtensionFunctionToolSyncHostedService` → `SyncFromCodeAsync`):
    açıklama, parametre şeması, sıra ve tip koddan yazılır; `IsActive`, `IsAllowedByDefault`, `DisplayName` ezilmez.
    Yeni okuma tool'u açık, **yeni yazma tool'u kapalı** (`IsActive = 0`, `IsAllowedByDefault = 0`) kaydedilir:
    Sistem Yöneticisi denedikten sonra Araç İzinleri'nden açar, ardından her şirket kendi iznini verir.
  - `DisplayName` Araç İzinleri ekranındaki müşteri dilindeki addır (boşsa açıklamanın ilk cümlesi); yeni tool için
    idempotent scriptle yazılır (örnek: `Migrations/Extension/2026-12-12/AddExtensionToolPermissions.sql`).

| Sağlayıcı | Dokümantasyon | Interface → Implementasyon | Provider kodu | Sipariş listeleme metodu |
|-----------|---------------|----------------------------|---------------|--------------------------|
| İkas | https://api.myikas.com/api/v1/admin/graphql (Admin GraphQL, Apollo Sandbox) | `IIkasService` → `Website/IkasService.cs` | `ikas` | `GetOrdersAsync(IkasOrderQuery)` → `IkasOrderPage` |
| Trendyol | https://developers.trendyol.com/reference/getproductbase | `ITrendyolService` → `Marketplace/TrendyolService.cs` | `trendyol` | `GetOrdersAsync(TrendyolOrderQuery)`, `GetOrdersByDateRangeAsync(...)` |
| Shopify | https://shopify.dev/docs/api/admin-graphql/2026-04 | `IShopifyService` → `Website/ShopifyService.cs` (sorgular `GraphQl/ShopifyGraphQlQueries.cs`) | `shopify` | `GetOrderListAsync(ShopifyOrderListQuery)` → `ShopifyOrderPage` |
| Boyner | https://merchant.boyner.com.tr/api-documentation | `IBoynerService` → `Marketplace/BoynerService.cs` | `boyner` | `GetOrdersAsync(BoynerOrderQuery)` → `BoynerOrderResponse` |
| İdefix | https://developer.idefix.com/api (yetkilendirme: https://developer.idefix.com/authorization) | `IIdefixService` → `Marketplace/IdefixService.cs` | `idefix` | `GetOrdersAsync(IdefixOrderQuery)` → ham JSON (`MarketplaceToolResult`) |
| Beymen | https://partner-docs.beymen.com/ (soru-cevap: https://partner-docs.beymen.com/#soru-cevap-entegrasyonu) | `IBeymenService` → `Marketplace/BeymenService.cs` | `beymen` | `GetOrdersAsync(BeymenOrderQuery)` → `BeymenOrderResponse` |
| Hepsiburada | https://developers.hepsiburada.com/tr/companies/hepsiburada?category=baslangic&product=baslangic&version=v1.0&guide=getting-started&view=guide — sipariş listeleme referansı: https://developers.hepsiburada.com/tr/hepsiburada/reference/get_orders-merchantid-merchantid — Satıcıya Sor: https://developers.hepsiburada.com/tr/companies/hepsiburada?category=saticiya-sor-entegrasyonu&product=saticiya-sor-entegrasyonu&version=v1.0&op=Soru+Listesi&view=endpoint | `IHepsiburadaService` → `Marketplace/HepsiburadaService.cs` | `hepsiburada` | `GetOrderListAsync(HepsiburadaOrderListQuery)` → `HepsiburadaOrderPageResponse` |
| Ticimax | SOAP (site bazlı): `https://{site}/Servis/SiparisServis.svc`, `https://{site}/Servis/UyeServis.svc`, `https://{site}/Servis/UrunServis.svc` — örnek site: https://outfit-man.com | `ITicimaxService` → `Website/TicimaxService.cs`; WCF proxy'ler `Core/Application/Connected Services/Ticimax{Order,Customer,Product}Service/` | `ticimax` | `GetOrdersAsync(TicimaxOrderQuery)` → `List<WebSiparis>` |
| Çiçeksepeti | https://ciceksepeti.dev (ürün: `urun/urun-listeleme-v2`, `urun/stokvefiyat-guncelleme-v2`, `urun/urunislemleri-kontrolu`; sipariş: `siparis/siparis-listeleme`, `siparis/fatura-gonderim`; iade: `iade-siparisler/iade-siparislerin-cekilmesi`, `iade-siparisler/iade-siparisi-teslim-aldim`; soru: `soru-cevap-yonetimi/urun-sorularini-{cekme,cevaplama}`) — site WebFetch'e 403 verir, tarayıcı User-Agent'lı curl ile okunur | `ICicekSepetiService` → `Marketplace/CicekSepetiService.cs` | `ciceksepeti` | `GetOrdersAsync(CicekSepetiOrderQuery)` → `CicekSepetiOrderResponse` |
| Modanisa | https://marketplace-docs.modanisa.net/home (sipariş: `/find-orderv2`, ürün: `/find-product`, fiyat: `/update-price`, stok: `/update-quantity`) | `IModanisaService` → `Marketplace/ModanisaService.cs` | `modanisa` | `GetOrdersAsync(ModanisaOrderQuery)` → `MarketplaceToolResult` (ham JSON) |
| n11 | https://developer.n11.com (sipariş: `n11-siparis-entegrasyonu/siparis-listeleme-servisi`, fatura linki: `n11-siparis-entegrasyonu/fatura-linki-gonderme`, n11faturam: `n11faturam/n11faturam-e-fatura-link-olusturma`, ürün: `n11-marketplace-entegrasyonu/{satici-urun-sorgulama, urun-fiyat-stok-guncelleme, task-detail-sorgulama, kategori-agaci-listeleme, urun-soru-cevap-servisi}`, iade: `iade-entgrasyonu/iade-talepleri-servisi`) | `IN11Service` → `Marketplace/N11Service.cs`; tool'lar `MarketplaceToolRouter.N11.cs` (adlar `N11ToolNames`); HTTP `ExtensionController` (n11 bölümü) | `n11` | `GetOrdersAsync(N11OrderQuery)` → `N11OrderPage` |

### Sağlayıcı Notları
- **İkas**: Token `POST https://{store_name}.myikas.com/api/admin/oauth/token` (client_credentials); GraphQL `https://api.myikas.com/api/{api_version}/admin/graphql`. `listOrder` sorgusu `IkasGraphQlQueries.BuildListOrderQuery` içinde; tarih filtresi `orderedAt` (unix ms), sayfa limiti en fazla 200. Ürünlerde (`listProduct`) tarih argümanı **yoktur** (`updatedAt` gönderilirse GRAPHQL_VALIDATION_FAILED): `GetProductsByDateRangeAsync` `sort: "-updatedAt"` sayfalarını baştan tarayıp aralığı serviste süzer, alt sınırın altına inince durur; en fazla 50 × 200 ürün taranır, aşılırsa `IKAS_010`. AI tool'u `ikas_get_orders` orderNumber verilmezse listeleme yapar; çıktı her iki yolda da düz `List<IkasOrder>`'dır (render katmanı bu şekli bekler). Sohbet araçlarının yazma metotları `IkasService.Chat.cs`'tedir (`saveProductStockLocations`, `saveVariantPrices`, `fulfillOrder`, `updateOrderPackageStatus`).
- **İkas istek sınırı** (https://builders.ikas.com/docs/admin-api/rate-limits): 10 saniyede en fazla 50 istek, aşılınca 429. Son
  1 saatte hata oranı %25'i geçerse mağaza 1 saat engellenir; %60'ı geçip istek sayısı artarsa engel 30 dakika, 12 saat, sonunda
  **kalıcı** olur. Bunu `Website/RateLimit/` uygular; sayaç mağaza bazında ve bütün uygulamalarda ortaktır:
  - **ikas'a giden her istek `IkasRateLimitHandler.LoggedClientName` istemcisinden gider** (gizli anahtar taşıyan `UnloggedClientName`)
    ve `IkasRateLimitHandler.SetStoreName` ile mağazasını yazar; başka `HttpClient` kullanılmaz.
  - 11 saniyede en fazla 40 istek gider, fazlası sırasını bekler. 429'da `Retry-After` (yoksa 10 sn) beklenip bir kez daha denenir.
  - Son 1 saatte en az 5 hata varsa ve oran %20'ye ulaştıysa mağazaya 5 dakika istek gitmez, çağırana 429 ve açıklaması döner.
    200 ile dönen hata (GraphQL / MCP) için servis `IkasRequestLimiter.For(mağaza).ReportFailure()` çağırır.
  - Servis ayrıca tekrar denemez ve istekleri paralel dağıtmaz; kayıtlar tek tek değil toplu (`in` filtresi, 200'lük sayfa) okunur.
  - **AI Sohbet'te ikas sipariş döneminin uzunluğuna sınır yoktur** (kullanıcı kararı 2026-12-16; önceki 7 gün sınırı kalktı):
    uzun dönemin istekleri yukarıdaki sırada bekler, kullanıcı bekletilir; dönemi kısaltma önerilmez, araç açıklamasına "en fazla
    N gün" yazılmaz (özel rapor onu okuyup dönemi böler). Tarih verilmezse son 7 gün (`IkasOrderRange.DefaultDays`); belirli sipariş
    ya da müşteri aranıyorsa aralık gerekmez. Modelin yazdığı MCP sorgusundaki `listOrder`'da tarih süzgeci zorunludur
    (`IkasOrderQueryGuard`, `IKAS_034`; süzgeçsiz liste büyük mağazada zaman aşımına düşer), uzunluğu serbesttir. Sipariş okuyan
    yeni ikas aracı da `IkasOrderRange.Apply`'dan geçer ve açıklamasına `IkasLongPeriodRule`'u ekler.
  - `ikas_get_sales_summary` dönemin bütün siparişlerini okur (kesme yok): dönemi 31 günlük parçalara böler
    (`IkasOrderRange.Split`, derin sayfa zaman aşımına düşmesin), sayfaları sırayla okur, sayaçları sayfa sayfa toplar (siparişler
    bellekte tutulmaz, iki sayfada görünen sipariş bir kez sayılır). **Net ciro yalnız ödemesi alınmış siparişlerdir** (`PAID` /
    `OVER_PAID`): bekleyen, kısmen ödenmiş ve durumu bilinmeyen siparişler ciroya girmez, `AwaitingPayment…`'ta ayrı toplanır (kapıda
    ödeme kaybolmasın); ödemesi başarısız / iade edilmiş sipariş hiç sayılmaz. Tarihe göre ürün listesi her sayfada baştan tarandığı için
    Excel onu tek sayfada ister.
  - **Siparişin faturası kesilmiş mi: ikas'ta siparişe eklenmiş fatura (`invoices`) var mı** (`IkasOrderStates.IsInvoiced`;
    faturayı kesen uygulama, örn. e-fatura entegratörü, `addOrderInvoice` ile ekler; faturasızda liste boş ya da `null`).
    "Faturası kesilmemiş" sayısı `ikas_get_sales_summary`'nin `byInvoice` dağılımıyla (Faturalı / Faturasız: kargoya verilmemiş /
    kargoya verilmiş / taslak-iptal-iade) ve faturasız sipariş numaralarıyla (en çok 100) cevaplanır.
  - **Sipariş etiketleri** (panelde siparişe eklenen "Değişim", "Erp Aktarıldı"…): siparişte yalnız `orderTagIds` gelir, adlar
    `listOrderTag`'dan okunur (`IIkasService.GetOrderTagsAsync`, 10 dk önbellek). `ikas_get_orders` modele etiket adlarını (`Tags`)
    verir ve `tags` (ad) ile süzer: ad Türkçe büyük / küçük harf gözetmeden eşleşir, router kimliğe çevirip `orderTagIds: { in }`
    yazar; bilinmeyen adda mağazanın etiket listesi hata olarak döner (model doğru adla yeniden dener). Satış özetinde `byTag`
    (en çok 30). `search` etiketlere bakmaz (2026-12-19'a kadar model "değişim etiketli"yi search ile arayıp 0 buluyordu). Etiket
    listesi okunamazsa siparişler etiketsiz gösterilir (`MarketplaceToolRouter.IkasTags.cs`).
  - **ikas'ın listede fatura süzgeci yoktur** (2026-12-19'da denendi): `invoicesStoreAppId`'de `eq: null` / `ne: null` hiçbir şey
    süzmez, `in` / `nin` faturayı kesen uygulamanın kimliğini ister ve mağazanın fatura uygulamaları API'den alınamaz. Bu yüzden
    `ikas_get_orders`'ın `invoiceStatus` süzgeci (`invoiced` / `notInvoiced`, `IkasService.InvoiceFilter.cs`) dönemi yalnız
    kimlik, durum ve faturayla tarar (`BuildListOrderInvoiceScanQuery`, 31 günlük parçalar sondan başa), uyan kimlikleri 5 dk
    saklar (`IMemoryCache`; Excel sayfa sayfa okurken dönem yeniden taranmaz, tarihsiz listenin "şimdi"si anahtarda dakikaya
    yuvarlanır) ve sayfanın siparişlerini kimlikle okur (`id: { in }`, taramadaki sırayla). `notInvoiced` taslak, iptal, iade ve
    ödemesi başarısız / iade edilmiş siparişi saymaz (`IkasOrderStates`; özetin iki "Faturasız" grubuyla aynı tanım). 1.075
    siparişlik gün ≈ 1-2 sn. Faturasızı gönderim durumuyla (`UNFULFILLED`) tahmin etmek yanlıştır (model öyle yapıyordu). Özet
    ayrıca ödeme tipi, kargo yöntemi, depo ve kupon dağılımı, iadeler düşülmüş ciro (`netTotalFinalPrice`), kargo ücreti ve KDV
    toplamı verir. ikas'ın fatura tipi (`type`) modele verilmez: bireysel müşterinin faturası da `COMPANY` geliyor.
  - **Sipariş sorgusu (`BuildListOrderQuery`) bütün ikas işlerinde ortaktır** (AI Sohbet, Sipariş Takip & İade, E-Ticaret SMS,
    Web Sitesi AI Asistanı, WMS): alan eklerken yanıt büyür (50 sipariş ≈ 264 KB, 2026-12-19). Ürün kategorileri bilerek okunmaz
    (üründe 15'e kadar, yanıtı en çok büyüten alan); `invoiceData` okunmaz. ikas'ın yeni ekleyebileceği kodlar (kampanya tipi,
    `createdBy`, iade kaynağı) enum değil metin tutulur: bilinmeyen enum değeri yanıtın tamamını okunamaz yapar. Yeni enum değeri
    var olan enum'un sonuna eklenir (ham sonuç sayıyla saklanıyor).
  - Sayaç süreç içindedir: yerelde açık API canlıyla aynı mağazaya gidiyorsa ikisi ayrı sayar.
  - ikas sınırın mağaza mı uygulama mı bazında olduğunu, GraphQL hatasının orana girip girmediğini ve 429 yanıtının biçimini
    belgelemez; gelen 429'un başlıkları ve gövdesi uyarı olarak loglanır.
- **İkas MCP** (`https://api.myikas.com/api/v2/admin/mcp`, streamable HTTP; 2026-12-14): hazır `ikas_*` tool'larının yapmadığı bütün
  yönetim işlemleri buradan yapılır (63 işlem: 23 okuma, 40 değişiklik). Bağlantı ayarı `mcp_token` (opsiyonel; `Authorization`
  başlığına `Bearer` olmadan yazılır), servis `IIkasMcpService` → `Website/Mcp/`, tool'lar `MarketplaceToolRouter.IkasMcp.cs`:
  `ikas_get_api_operations` → `ikas_get_api_schema` → `ikas_get_api_data` (okuma) / `ikas_run_api_change` (yazma, onay kapılı, kapalı
  başlar). İkas'ın yeni işlemi için tool yazılmaz, listeden kendiliğinden gelir.
  - Okuma yolu değişiklik isteğini göndermeden reddeder (`GraphQlOperationGuard`). Listede olmayan işlem çalışmaz (`NOT_ALLOWED`):
    kampanya açılır ama listelenemez. Tarih filtresiz `listOrder` büyük mağazada zaman aşımına düşer.
  - Tarih isteğe `date:yyyy-MM-dd[ HH:mm]` (Türkiye saati) yazılır, `GraphQlTimestamps` iki yönde çevirir. Şema modele kısaltılarak
    verilir (`GraphQlSchemaText`); 40.000 karakteri aşan sonuç hata döner, model daha az alan ister.
  - Ekrandaki tabloyu modelin seçtiği `columns` çizer, ID kolonu gösterilmez. Bağlantı testi anahtarı da dener ve anahtar başka
    mağazanınsa reddeder. Migration: `Migrations/Extension/2026-12-14/AddIkasMcp.sql`.
  - Değişiklik işlemi gerçek mağazada henüz denenmedi (yalnız okumalar denendi).
- **Trendyol**: `ITrendyolService` tipli model döner (`TrendyolOrderResponse`, `TrendyolClaimResponse`, `TrendyolQuestionResponse`, `TrendyolProductInventoryResponse` vb.; modeller Trendyol örnek servis cevaplarına göredir), hata/doğrulamada `InvalidOperationException` fırlatır; router sonucu JSON'a çevirir. Kargo takip numarası gibi long'u aşabilen kimlikler `NumberOrStringJsonConverter` ile string tutulur. `https://apigw.trendyol.com/integration/{order|product|qna|inventory}/sellers/{seller_id}/...`; Basic auth (`api_key:api_secret`), tarihler unix ms, `page`/`size` sayfalama. Sipariş listesi `GET /orders` (`size` en fazla 200); paket bazlı ayrı GET yok, paket numarası `GET /orders?shipmentPackageIds={id}` ile sorgulanır. Müşteri soruları `qna` modülü: `GET /questions/filter` (tarih aralığı en fazla 14 gün, parametresiz son 1 hafta, `size` en fazla 50, `status` WAITING_FOR_ANSWER/ANSWERED/REPORTED/REJECTED/UNANSWERED) ve `POST /questions/{id}/answers` (`{"text"}` 10-2000 karakter, yalnızca WAITING_FOR_ANSWER cevaplanır, süre 3 iş günü). İadeler `order` modülü: `GET /claims` (`claimIds` verilirse diğer filtreler yok sayılır; `claimItemStatus` Created/WaitingInAction/Accepted/Cancelled/Rejected/Unresolved/InAnalysis/WaitingFraudCheck) ve `PUT /claims/{claimId}/items/approve` (`{"claimLineItemIdList":[...],"params":{}}`, yalnızca WaitingInAction onaylanır; 48 saat aksiyonsuz kalan iade otomatik kabul edilir). Ürün listeleme `product` modülü V2: `GET /products/approved/inventory-and-price` (filtresiz tüm onaylı ürünler; `barcode`, `barcodes` en fazla 50, `productMainId`, `stockCode`, `contentId`, `status` archived/blacklisted/locked/onSale/notOnSale, `orderByDirection`; `size` en fazla 100, page × size en fazla 10.000, ötesi `nextPageToken`). V1 `GET /products` (filterProducts) 15 Ekim 2026'da kapanır, kullanılmaz. Ürün içeriği (başlık, marka, kategori, görsel, özellik, varyant) `GET /products/approved` (filterApprovedProducts; content = model + renk, barkodlar `variants` altında): `GetApprovedProductsAsync` + ürün kodu (`productMainId`) / barkod / tarih kısayolları; tarih `startDate`/`endDate` + `dateQueryType` (VARIANT_CREATED_DATE, VARIANT_MODIFIED_DATE, CONTENT_MODIFIED_DATE), sınırlar V2 stok listesiyle aynı. HTTP `api/extension/trendyol/products{,-by-code,-by-barcode,-by-date}`; WMS katalog aktarımı `TrendyolItemSourceAdapter` (aynı productMainId'li content'ler tek ürün kartı, renk/beden `ItemImport.{Color,Size}VariantKeywords` ayarıyla özellik adından okunur). Stok/fiyat güncelleme `inventory` modülü: `POST /products/price-and-inventory` (`{"items":[{barcode, quantity?, salePrice?, listPrice?}]}`, en fazla 1000 kalem, quantity en fazla 20.000, salePrice ≤ listPrice, aynı istek 15 dk tekrar edilemez, yalnızca değişen alanlar gönderilir) → `batchRequestId`; sonuç `product` modülü `GET /products/batch-requests/{batchRequestId}` (kalem bazlı IN_PROGRESS/SUCCESS/FAILED, 4 saat saklanır). Fatura linki (sendInvoiceLink, https://developers.trendyol.com/docs/fatura-linki-gönderme-sendinvoicelink) modülsüz uçtur: `POST https://apigw.trendyol.com/integration/sellers/{seller_id}/seller-invoice-links` (`{invoiceLink, shipmentPackageId, invoiceDateTime?, invoiceNumber?}`, başarıda gövdesiz 201; Trendyol linki müşteriye iletir, paket başına tek fatura kabul eder, aynı pakete ya da aynı linkle başka pakete ikinci gönderim 409; mikro ihracatta numara + tarih zorunlu; link 10 yıl açık kalmalı). `ApiRequest`'te modül boş (`SellerRootModule`) verilince adrese modül yazılmaz. AI tool'u `trendyol_send_invoice_link` onay kapısından geçer: `FindInvoiceLinkErrorAsync` paketi okur (faturası zaten var — sipariş önizlemesi ilk 20 alanı taşıdığından model `invoiceLink`'i göremez —, mikro ihracatta numara / tarih eksik), gönderimde denetim yinelenir. Tarihsiz `GET /orders` son bir haftaya bakar ve paket / sipariş numarası filtresinin bundan muaf olup olmadığı belgelenmemiştir; paket bulunamazsa son bir ay (servisin sınırı) iki haftalık pencerelerle aranır, yine bulunamazsa gönderim engellenmez. Script: `Migrations/Extension/2026-12-16/AddTrendyolInvoiceLinkTool.sql` (kapalı eklenir). Yazma tool'ları (`trendyol_answer_customer_question`, `trendyol_approve_claim_items`, `trendyol_update_price_and_inventory`) tool açıklamasında kullanıcı onayı ister.
- **Shopify**: `https://{shop}.myshopify.com/admin/api/{api_version}/graphql.json`; tek sorgu maliyet limiti 1000 puan → sipariş listesinde sayfa boyutu en fazla 10 ve alan seti tekil sorguya göre dardır (`OrderListFields`). Arama söz dizimi: `created_at:>=`, `financial_status:`, `fulfillment_status:`. Uygulama 60 günden eski siparişleri yalnızca `read_all_orders` scope'u ile görebilir.
  - **AI Sohbet'te Shopify ikas'la aynı düzeydedir (2026-12-21):** sohbetin sipariş / satış / yazma işleri `IShopifyChatService`
    (`Website/ShopifyChatService*.cs`, sorgular `GraphQl/ShopifyChatQueries.cs`) üzerinden gider; öteki uygulamaların kullandığı
    `IShopifyOrderService` / `ShopifyGraphQlQueries.BuildOrderList…` değişmez (yalnız arama metni `BuildOrderListSearchQuery` ortaktır).
    Sohbetin siparişi `ShopifyChatOrder`'dır (satırlar, gönderiler + takip, adres); sohbet kartı (`MarketplaceOrderCardMapper`) ve
    Excel (`ExportLayout` sipariş düzeni) onu okur. İstekler `ShopifyGraphQlRunner.RunAsync` ile gider: Shopify'ın `Throttled` /
    429'u isteği çalıştırmadan reddettiği için 2-15 sn arayla yeniden denenir.
  - Tool'lar: `shopify_get_orders` (numara / kimlikle tek sipariş), `shopify_get_order_list` (`OrderListTools`), `shopify_get_sales_summary`
    (dönemin bütün siparişleri, sayfa sayfa toplanır; test siparişi ayrı sayılır, net ciro `PAID` / `PARTIALLY_REFUNDED`), `shopify_get_stock_locations`,
    yazma (onay kapılı, kapalı başlar): `shopify_update_stocks` (barkod / SKU → `inventorySetQuantities`, varyantta stok takibi açık
    olmalı), `shopify_update_prices` (`productVariantsBulkUpdate`), `shopify_fulfill_order` (`fulfillmentCreate`),
    `shopify_update_fulfillment` (takip bilgisi + `fulfillmentEventCreate` durumu). Bir istekte en çok 20 kalem (`MaxChangeItems`).
  - **Sürüm farkı:** canlı bağlantılar `api_version` 2025-04'tedir. Yazma işleri önce yeni sürümün biçimiyle gider
    (`changeFromQuantity` + `@idempotent`, `fulfillmentCreate`), şema hatası dönerse eski biçimle (`ignoreCompareQuantity`,
    `fulfillmentCreateV2`, `fulfillmentTrackingInfoUpdateV2`) yeniden denenir. Mağazanın `api_version`'ı yükseltilince kod değişmez.
  - **Hazır tool'ların yapmadığı işler Admin API'den (ikas MCP'nin karşılığı, `IShopifyAdminApiService`, tool'lar
    `MarketplaceToolRouter.ShopifyApi.cs`):** `shopify_get_api_operations` (kök alanlar, introspection, 6 sa önbellek) →
    `shopify_get_api_schema` (`GraphQlSchemaText` ile kısaltılmış SDL) → `shopify_get_api_data` (okuma, `columns` tabloyu çizer) /
    `shopify_run_api_change` (yazma, onay kapılı, kapalı başlar). Webhook, uygulama aboneliği / ödemesi, erişim anahtarı, toplu
    işlem, personel, Shopify Payments ve müşteri ödeme yöntemi işlemleri engellidir (`ShopifyAdminApiService.BlockedMutationPrefixes`).
  - Gereken izinler: `read_orders`, `read_products`, `read_inventory`, `read_locations`, `read_customers`; yazma için
    `write_inventory`, `write_products`, `write_merchant_managed_fulfillment_orders` + `write_fulfillments`; 60 günden eskisi için
    `read_all_orders`. İzni olmayan işlem Shopify'ın hatasını döner.
  - Kayıtlar (tool adları, "Neler yapabilirim?", özet): `Migrations/Extension/2026-12-21/AddShopifyAiChatTools.sql`. Gerçek
    mağazada henüz denenmedi (yazma işleri ve introspection dahil).
- **Boyner**: `https://merchantapi.boyner.com.tr/sapigw/suppliers/{seller_id}/...`; Trendyol ile aynı sözleşme (Basic auth, unix ms, `page`/`size`).
- **Beymen**: Prod `https://partner-api.beymen.com/`, test `https://stage-partner-api.beymen.com/` (`siteurl` ile değiştirilir); Basic auth (`api_key:api_secret`), tarihler `yyyy-MM-dd` (gün hassasiyetinde), `page`/`size` sayfalama. Siparişler `GET /orders`. Müşteri soruları: `GET /questions/filter` (`status` sayısal QnAStatus: 0 PendingResponse, 1 IssueReported, 2 Rejected, 3 PendingPlatformReview, 4 MerchantResponded, 5 PlatformResponded; servis enum adını da kabul edip sayıya çevirir; `size` varsayılan 10), `POST /questions/{id}/answer` (`{"answer"}`) ve `POST /questions/{id}/report-issue` (`{"reportReason"}`); yazma uçları gövdesiz 200 döner, servis `{"success":true}` ile sarar. Yazma tool'ları (`beymen_answer_customer_question`, `beymen_report_question_issue`) tool açıklamasında kullanıcı onayı ister. Ürünler `GET /products` (`barcode`, `modelCode`, `stockCode`, `status`; `page` 0 tabanlı) — her ürün tek varyanttır, kart = `modelCode`; servis tipli model döner (`BeymenProductListResponse`), hatada `AppErrors.BeymenApiError` fırlatır. Ürün kodu önce model kodu, yoksa stok kodu olarak aranır. Ürün API'sinde tarih filtresi **yoktur**: `by-date-range` aralıktaki siparişleri sayfa sayfa tarar ve satırlardaki modellerin kartlarını döner (`HasMore` + `NextPage`); WMS adaptörü (`BeymenItemSourceAdapter`) her sayfada bir sipariş sayfası işler. Soru & Cevap Merkezi (2026-12-22): `BeymenQuestionSourceAdapter` (pencere oluşturulma tarihine, gün hassasiyetinde; başlangıç UTC gününe, bitiş Türkiye gününün ertesine genişletilir; tarihler saat dilimsiz Türkiye saati; renk / beden ürün adının yanına yazılır; tek `answer` alanı, durum 2 Rejected ise reddedilmiş cevap), `BeymenQuestionAnswerSender` (cevap kimliği dönmez; uzunluk belgelenmemiş, 2000 uygulanır; hata `{"errors":{"İstisna":["mesaj"]}}`'ten okunur), `BeymenQuestionProductContextProvider` (model kodu → bütün renk / beden kayıtları; `OnSale` / `OutOfStock` dışındaki ürün durumu "satışta değil"). Durum eşlemesi `Migrations/Extension/2026-12-22/AddBeymenQuestionStatusMappings.sql` (0 WAITING, 1 REPORTED, 2 REJECTED, 3-5 ANSWERED; sayı sırası belgedeki enum sırasından çıkarım).
- **İdefix**: Kimlik doğrulama `X-API-KEY` header'ı = `base64(api_key:api_secret)` (Basic değil); `vendor_id` yola girer. İki modül: PIM (ürün, stok/fiyat, ürün ve sipariş soruları) `pim_base_url`, OMS (sevkiyat, fatura linki, iade) `oms_base_url` — test ortamında ayrı host'lardır (`https://ide-pimapi.idefiks.net/api/connector`, `https://ide-omsapi.idefiks.net/api/shipment/connect`, IP yetkisi ister). Siparişler satıcı bazlı "shipment"tır: `orderNumber` ana sipariş, `id` sevkiyat numarası (fatura linki sevkiyat id'sine gider). Uçlar: `GET pim/pool/{vendorId}/list`, `POST pim/catalog/{vendorId}/inventory-upload` (→ `batchRequestId`; fiyat verilip `comparePrice` boşsa 0 gönderilir) + `GET .../inventory-result/{batchId}`, `GET oms/{vendorId}/list`, `POST oms/{vendorId}/{shipmentId}/invoice-link`, `GET oms/{vendorId}/claim-list`, `GET pim/vendor/{vendorId}/question/{filter|id}` + `POST .../question/{id}/answer` (`answer_body`), `GET pim/vendor/{vendorId}/order-question/{filter|id}` + `POST .../order-question/{id}/answer` (`answer_body`, `type`). OMS tarihleri `yyyy/MM/dd HH:mm:ss` (Türkiye saati), soru uçları unix ms; soru listesinde `limit` en fazla 50. Servis ham JSON (`MarketplaceToolResult`) döner; tool tanımları `IdefixToolCatalog`, adları `IdefixToolNames`'tedir (router yalnızca delege eder). Yazma tool'ları (`idefix_update_price_and_inventory`, `idefix_send_invoice_link`, `idefix_answer_customer_question`, `idefix_answer_order_question`) kullanıcı onayı ister. HTTP `api/extension/idefix/...`. Extension kaydı: `Migrations/Extension/2026-09-22/AddIdefixExtension.sql`.
- **Hepsiburada**: Tekil sipariş/paket sorgusu `order_base_url` (varsayılan `https://mpop.hepsiburada.com`); listeleme OMS `oms_base_url` (varsayılan `https://oms-external.hepsiburada.com`) → `GET /orders/merchantid/{seller_id}?offset&limit&begindate&enddate`. `limit` en fazla 100, `offset` 0'dan başlar; tarih biçimi `yyyy-MM-dd HH:mm`; aralık en fazla 24 saat (aşılırsa Hepsiburada `enddate`'i yok sayıp `begindate`+24s uygular). Satıcıya Sor `asktoseller_base_url` (varsayılan `https://api-asktoseller-merchant.hepsiburada.com`, test `https://api-asktoseller-merchant-sit.hepsiburada.com`), diğer API'lerden farklı olarak `merchantId` header'ı da ister: `GET /api/v1.0/issues` (`page` 1 tabanlı, `size` varsayılan 25; `status` sayısal 1 WaitingForAnswer / 2 Answered / 3 Rejected / 4 AutoClosed, çoklu durum tekrarlı `status=` parametresiyle; `sortBy` 0 CreatedAt / 1 ModifiedAt, `desc` varsayılan true; `source` 1 sipariş dışı / 2 siparişle ilgili; servis enum adını da kabul edip sayıya çevirir), `POST /api/v1.0/issues/{number}/answer` (multipart/form-data: `Answer` en fazla 2000 karakter + opsiyonel `file[]`; cevap süresi 1 iş günü, `expireDate` dolunca soru AutoClosed olur ve cevaplanamaz) ve `GET /api/v1.0/issues/count` (durum bazlı sayılar). Yanıt şeması belgelenmediğinden bu üç uç ham JSON (`MarketplaceToolResult`) döner. Gerçek hesapla görülenler (2026-12-15): belge `status`'u opsiyonel yazsa da **status verilmeyen liste boş döner** (soru senkronu dört durumu da gönderir); tarih parametreleri UTC'dir; `size` 100'e kadar çalışır. Liste yanıtı `{ data[], currentPage, totalPageCount, totalItemCount, nextPage }`; soru `issueNumber`, `status` (ad olarak: `Answered` …), `subject { description }`, `customerId`, `orderNumber`, `product { sku, stockCode, name, imageUrl }` (`imageUrl`'deki `{size}` yerine boyut yazılır, örn. 500), `expireDate`, `lastModifiedAt`, `lastContent` ve yazışma `conversations[] { id, from: Customer / Merchant / System, content, files[] (adres), rejectReason }`. Soru tek mesaj değildir: müşteri devam sorusu yazabilir, her yeni müşteri mesajı `expireDate`'i uzatır. System mesajı süre doldu bildirimidir; satıcı soruyu şikâyet edince Hepsiburada satıcı adına `rejectReason`'lı bir kapanış mesajı ekler. `HepsiburadaQuestionSourceAdapter` müşteri mesajlarını soru metnine, bu ikisi dışındaki satıcı mesajlarını cevaplara yazar. Yazma tool'u (`hepsiburada_answer_customer_question`) tool açıklamasında kullanıcı onayı ister. Ürün bilgisi: `GetProductsByBarcodeAsync` / `GetProductsByProductCodeAsync` (kod "HB" ile başlıyorsa hbSku, değilse merchantSku) katalog `all-products-of-merchant` ucunu kullanır; katalogda tarih filtresi olmadığından `GetProductsByDateRangeAsync` aralıktaki OMS siparişlerini 24 saatlik pencerelerle tarar (en fazla 31 gün, 150 istek) ve sipariş alan ürünlerin katalog bilgisini sayfalı döner (katalogda yoksa sipariş satırından doldurulur). WMS'e aktarımda (`HepsiburadaItemSourceAdapter`) aynı variantGroupId'li kayıtlar tek ürün kartıdır; ürün kodu tek varyantta merchantSku, çok varyantta SKU'ların ortak ön ekidir; `DateField` yok sayılır.
- **Ticimax**: WCF `BasicHttpBinding` (https ise Transport security). `SelectSiparis(UyeKodu, WebSiparisFiltre, WebSiparisSayfalama)`; int filtrelerde `-1` = tümü. Sıralama `ID DESC`, sayfa boyutu en fazla 100, ürün/ödeme detayları (`UrunGetir`/`OdemeGetir`) açık gelir. Servis hatası yutulur ve boş liste döner (log'a yazılır; bu log AppLogs'a düşmez). **Sipariş takip / iade ekranları (`TicimaxOrderTrackingProvider`) yutmayan `GetOrderByOrderNumberOrThrowAsync`'i kullanır:** kesinti "sipariş bulunamadı" (`ORDERTRACK_004`) sayılmaz, `TICIMAX_API` / `TICIMAX_023` döner ve AppLogs'a yazılır; istek sınırında (429) 1 + 3 sn bekleyip yeniden dener. Müşteriye "bulunamadı" diyen yeni okuma da yutmayan yolu kullanır. Sohbet araçlarının sipariş okumaları da yutmayan yoldadır (`GetOrderByOrderIdOrThrowAsync` / `…NumberOrThrowAsync`,
`ReadTicimaxOrderAsync`): servis hatası "sipariş yok" değil hata sonucu olur. Sohbet araçlarının metotları `TicimaxService.Chat.cs`'tedir; sipariş durumu yalnız hazırlık / teslimat durumlarına alınır (iptal, iade, silme reddedilir; verilmeyen kargo takip numarası /
bağlantısı sitedeki değeriyle gönderilir, boş giderse silinebilir), stok güncellemesinden sonra stok yeniden okunur. Sipariş detay araçları (`ticimax_get_order_by_order_id` / `_number`) modele ham `WebSiparis`'i (104 alan; ürünler 98.) değil `TicimaxOrderDetail`'i verir (`ModelResultJson`: müşteri, tutar, kargo, ürün satırları KDV dahil); kart ham kayıttan çizilir. Sipariş listesi ürün satırı taşımaz; bir dönemin siparişlerindeki ürünler (ortak ürün, en çok iptal / iade edilen) `ticimax_get_order_product_summary` ile toplanır (ürün kartına göre, kaç sipariş / adet / hangi siparişler; en çok 15 sayfa × 100 sipariş, aşılırsa `IsTruncated`). İki özet de
(`ReadTicimaxOrdersWithItemsAsync`) sayfalar arasında siparişi kimliğiyle tekilleştirir, 429'da sayfayı 2 / 5 / 15 sn bekleyip yeniden
ister (sohbet sipariş çağrısı 429'u `TICIMAX_023` olarak fırlatır); ilk sayfadan sonra okunamayan sayfada okunanlarla `IsTruncated`
+ `IncompleteReason` döner, sonuç atılmaz. Satış özetinde onayı / ödemesi bekleyen siparişler (`OnayBekliyor`, `OdemeBekliyor`;
sipariş sayımı da saymaz) net ciroya girmez, `AwaitingPayment…`'ta ayrı toplanır.
- **Çiçeksepeti**: Canlı `https://apis.ciceksepeti.com/api/v1/`, test `https://sandbox-apis.ciceksepeti.com/api/v1/` (`base_url`; test ve canlı API key'leri ayrıdır). Header `x-api-key`; `User-Agent` = `seller_id` veya `"{seller_id}-{integrator_name}"` (seller_id boşsa gönderilmez). Ürünler `GET Products` (`Page` 1 tabanlı, `PageSize` en fazla 60; aynı sorgu 10 dk'da bir). Stok/fiyat `PUT Products/price-and-stock` (tedarikçi `stockCode` ile, en fazla 200 kalem, `stockQuantity` veya `salesPrice` zorunlu, `listPrice` yalnızca `salesPrice` ile; aynı gövde 30 dk'da bir) → `batchId`, sonuç `GET Products/batch-status/{batchId}` (Pending/Processing/Success/Failed/Warning). Siparişler `POST Order/GetOrders` (alt sipariş = `orderItemId` bazında satır; `page` 0 tabanlı, `pageSize` en fazla 100, `orderNo`/`orderItemNo` yoksa tarih zorunlu ve en fazla 14 gün; aynı gövde dakikada bir). Fatura `POST Branch/SendInvoiceMail` (`orderItemId` + base64 PDF `document` veya PDF `documentUrl`; müşteriye mail atılır; yalnızca HTTP, AI tool'u yok). İadeler `POST Order/getcanceledorders` (tarih yoksa son 1 ay, en fazla 1 ay; sipariş tarihi ile iptal-iade tarihi birlikte gönderilemez) ve `POST Order/refundprocessstartreceivedprocess` (`orderItemIds`; yalnızca "İade Süreci Başladı" → "İade Tedarikçide"). Sorular `GET sellerquestions` (`CreateStartDate`/`CreateEndDate` unix ms, `Id` yoksa zorunlu, en fazla 32 gün), `PUT sellerquestions/{id}` (`branchActionId` 1 yayınla: answer; 2 yalnızca müşteriye: answer + `branchActionDetailId`; 3 uygunsuz içerik: `branchDescription`; 4 başka satıcıya ait: hepsi boş — servis bu kuralları doğrular), `GET sellerquestions/actions`. Doküman ile örnek yanıtın tipleri uyuşmadığından kargo firması/teslimat tipi/parça no metin (`NumberOrStringJsonConverter`), `isOrderStatusActive` gibi alanlar `FlexibleBooleanJsonConverter` ile okunur. Servis tipli model döner, hatada `AppErrors.CicekSepetiApiError`; yazma/okuma şeması belgelenmemiş uçlar `CicekSepetiRawResponse` (ham JSON) döner. HTTP `api/extension/ciceksepeti/{products, products/price-and-stock, products/batch-status, orders, orders/invoice, claims, claims/refund-received, customer-questions, customer-questions/answer, customer-questions/actions}`. Yazma tool'ları (`ciceksepeti_update_price_and_stock`, `ciceksepeti_mark_refund_received`, `ciceksepeti_answer_customer_question`) tool açıklamasında kullanıcı onayı ister. İstek sınırları (rate limit) serviste uygulanmaz. Extension kaydı: `Migrations/Extension/2026-09-22/AddCicekSepetiExtension.sql`.
- **Modanisa**: Canlı `https://marketplace.modanisa.com/api/marketplace`, test `https://marketplace-stg.modanisa.com/api/marketplace` (`base_url`; test ortamı için sunucu IP'si Modanisa'ya bildirilmeli). Basic auth (`username:password`); `User-Agent` zorunlu: `"{username} - {integrator_name}"`, ayar boşsa `SelfIntegration`. Tarih biçimi `yyyy-MM-dd HH:mm:ss`, `page` 1 tabanlı. Doküman GET parametrelerini hem tabloda hem örnekte JSON gövde olarak verdiğinden GET istekleri sorgu dizesi + JSON gövdeyi birlikte taşır. Siparişler `GET /orderListV2` (`startDateTime`/`endDateTime` zorunlu, aralık en fazla 7 gün — verilmezse son 7 gün; `paymentStatus` approved/pending/rejected, `dateType` order/payment, `orderId`, `sort` ASC/DESC). Ürünler `GET /products/filter` (`product_id`, `barcode`, `request_id`, `start_date`/`end_date` gönderim tarihi, `approve`, `product_type` api/all) — gönderim durumu + hata + varyant/stok döner. Fiyat `POST /updateProductPrice` (`{"Products":[{variant_id|barcode, price, old_price?}]}`, old_price > price) ve stok `POST /updateProductStock` (`{"Products":[{variant_id|barcode, quantity}]}`) asenkron işlenir, `batchId` döner. Modanisa bazı hataları 200 + `"success": false` ile döndüğünden servis gövdedeki `success`'i de kontrol eder. Tüm uçlar ham JSON (`MarketplaceToolResult`) döner; HTTP `api/extension/modanisa/{orders, products, products/price, products/stock}`. Yazma tool'ları (`modanisa_update_price`, `modanisa_update_stock`) tool açıklamasında kullanıcı onayı ister. Extension kaydı: `Migrations/Extension/2026-09-22/AddModanisaExtension.sql`.
- **n11**: Tek kök `https://api.n11.com/` (`base_url`). **REST** (header `appKey` + `appSecret`, JSON): sipariş paketleri `GET rest/delivery/v1/shipmentPackages` (`startDate`/`endDate` unix ms GMT+3 — Kind'ı belirtilmemiş tarih Türkiye saati sayılır; `size` en fazla 100; `status` istek başına tek değer; aralık en fazla 15 gün, Kasım 2024 öncesi veri yok; faturalanacak tutar satırdaki `sellerInvoiceAmount`), ürünler `GET ms/product-query` (`size` en fazla 250), fiyat/stok `POST ms/product/tasks/price-stock-update` (`{"payload":{"integrator","skus":[...]}}`, en fazla 1000 kalem; liste + satış fiyatı birlikte, noktadan sonra tam 2 hane — servis ölçeği 2'ye sabitler) → task id, sonuç `POST ms/product/task-details/page-query`, kategori ağacı `GET cdn/categories` (tüm satıcılarda aynı; `IMemoryCache`'te 6 saat, AI'a ağaç değil `n11_search_categories` sunulur). **SOAP** (auth gövdede; adresler WSDL `soap:address`'ten: `ws/productService/`, `ws/returnService/`, `ws/sellerInvoiceService/`; zarf `XElement` ile elle kurulur, WCF proxy yok): sorular `GetProductQuestionList` (tarih `dd/MM/yyyy` zorunlu — boşsa son 7 gün; dakikada 1 istek), `GetProductQuestionDetail`, `SaveProductAnswer` (1-2048 karakter, soru bir kez yanıtlanır); iadeler `ClaimReturnList` (sayfa 20, durum varsayılan REQUESTED), `ClaimReturnApprove` (WSDL'e göre alan `claimReturnId`; dokümandaki `claimCancelId` yanlıştır), `ClaimReturnDeny`, `ClaimReturnPending`, `ClaimReturnDenyReasonTypes`, `ClaimReturnPendingReasonTypes`; fatura linki `SaveLinkSellerInvoice` (https, sipariş başına tek aktif link; e-ihracatta `invoiceNumber` 3 alfanümerik + 13 rakam ve `invoiceDateTime`). n11faturam linki `https://ebelge.n11faturam.com/ViewDocument.aspx?ID={VKN/TCKN}&UUID={uuid}&doctype={arcinv|outinvoice}` servis içinde üretilip aynı uçla kaydedilir. SOAP hatası: Fault → `faultstring`, `result.status != success` → `errorCode: errorMessage`, yetki hatası düz metin "Authentication failed" döner; hepsi `AppErrors.N11ApiError`. `ExtensionHttpRequestLoggingHandler` istek gövdesindeki `<appSecret>` değerini maskeler. Servis tipli model döner, router `ExecuteTypedAsync` ile JSON'a çevirir. HTTP `api/extension/n11/{orders, orders/invoice-link, orders/n11faturam-invoice-link, products, products/price-stock, products/task-detail, categories, categories/search, customer-questions, customer-questions/detail, customer-questions/answer, claims, claims/deny-reasons, claims/pending-reasons, claims/approve, claims/deny, claims/pend}`. Yazma tool'ları (fiyat/stok, soru yanıtı, iade onay/ret/erteleme, fatura linki) tool açıklamasında kullanıcı onayı ister. Extension kaydı: `Migrations/Extension/2026-09-22/AddN11Extension.sql`.
- **Eklenti istek logu (`dbo.ExtensionRequestLogs`) yalnız yazma işlemlerini tutar**: stok / fiyat güncelleme, soru cevaplama,
  iade onayı, fatura, kargo açma / iptal, Nebim `post`. Listeleme, sorgulama, oturum açma ve Nebim `RunProc` yazılmaz;
  AI Sohbet'in Nebim sorguları da kaydedilmez (`NebimQueryExecutionLogs` tablosunu kod kullanmaz), hatası yalnız
  `ILogger`'a düşer.
  - Tip işlemin adındaki fiilden çözülür (`ExtensionToolTypes.FromToolName`, `{sağlayıcı}_{fiil}_{nesne}`): `get`, `search`,
    `find`, `track` okumadır, tanınmayan fiil yazma sayılır. Yeni okuma işlemi bu fiillerden biriyle adlandırılır; adı bu
    biçimde olmayan çağrı tipini `IExtensionRequestLogContextAccessor.Set(..., toolType)` ile verir.
  - HTTP çağrılarını `extension-http-logger` istemcisi yazar (yazma işlemi içindeki `GET`'ler hariç). Token / oturum isteği
    şifre taşıdığı için loglamasız istemciyle (`CreateClient()`) atılır. SOAP kargo firmalarını (Aras, Yurtiçi, Sürat)
    `BaseCargoService`, Ticimax'i kendi servisleri yazar.
- **Kargo oluşturma (DHL, Aras, Yurtiçi, Sürat, Hepsijet)**: Tüm firmalar tek istek modeli alır: `Extension.Application/DTOs/Cargo/CreateCargoRequest` (Order + Recipient + Pieces), sonuç `CreateCargoResponse` (takip no, takip URL'i, ZPL barkodlar, ham cevap). Her servis `CreateCargoAsync` ile modeli kendi sözleşmesine çevirir: DHL `standardcmdapi/createOrder` (barkod ayrı adım), Aras SOAP `SetOrder` (IntegrationCode = ReferenceId), Yurtiçi SOAP `createShipment` (cargoKey = ReferenceId), Sürat SOAP `OrtakBarkodOlustur` (başarı kodu `016`, takip no ZPL'den), Hepsijet `delivery/sendDeliveryOrderEnhanced`. Yurtiçi/Sürat'ta `PaymentType` 1 (gönderici) → GO hesabı (`api_key_go`…), 2 (alıcı) → AO hesabı (`api_key_ao`…). İade gönderisi (paketi müşteri verir, şirket öder): `CreateReturnCargoRequest` (Order + Shipper + Pieces) → `ICargoSenderService.CreateReturnCargoAsync`; DHL'de ayrı uç `standardcmdapi/createReturnOrder` (yanıt `CreateReturnCargoResponse`: orderInvoiceId, orderInvoiceDetailId, shipperBranchCode, returnOrderLabelURL — müşteriye gönderilen etiket adresi), diğer firmalarda iade ucu olmadığı için normal gönderi açılır ve karşı taraf alıcı yazılır. Açılan gönderi `CargoShipments`'a `IsReturn = 1` ile düşer. WMS iade talebi kargosu (`WmsReturnClaimCargoService`) bu ucu kullanır; `OrderInvoiceId` takip numarası, `ReturnLabelUrl` takip URL'i kolonuna yazılır. İptal/silme tek modelle: `CancelCargoRequest` (ReferenceId zorunlu; DHL için opsiyonel ShipmentId, Yurtiçi/Sürat hesap seçimi için PaymentType, Hepsijet için Reason) → `CancelCargoAsync`: DHL `barcodecmdapi/cancelshipment` (PUT), Aras SOAP `CancelDispatch`, Yurtiçi SOAP `cancelShipment`, Sürat SOAP `GonderiSil` (kullanıcı adı yerine `customer_code_go`/`customer_code_ao`), Hepsijet `rest/delivery/deleteDeliveryOrder/{ReferenceId}` (404 = zaten silinmiş, başarılı). Ortak akış `BaseCargoService.RunCreateCargoAsync` / `RunCreateReturnCargoAsync` / `RunCancelCargoAsync`: doğrulama (`CARGO_001`), firma reddi/ağ hatası `CARGO_API` (502). **Açılan gönderi** `ICargoShipmentService` ile **ayrı scope'ta** `dbo.CargoShipments`'a yazılır: firma `ExtensionId` FK, `OrderNumber`, `ReferenceId` (`UQ(CompanyId, ReferenceId)`), `IsReturn`, `TrackingNumber`, `TrackingUrl`, `BarcodeZplCode`, `PackagingType`, `PaymentType`, `IsCashOnDelivery` + `CodAmount`, `PieceCount`/`Desi`/`Kg`, `IsCancelled` + `CancelledDate`. Bu tablo **log değil belge kaydıdır**: başarısız deneme satır açmaz, iptal yeni satır açmaz — mevcut satır işaretlenir; ham istek/cevap `dbo.ExtensionRequestLogs`'tadır (eski `dbo.CargoLogs` / `dbo.CargoLogOperations` kaldırıldı). HTTP `api/extension/{dhl|aras|yurtici|surat|hepsijet}/{create-cargo|cancel-cargo}`. Firma kodu `ExtensionDefinitions.Code`'tan gelir ve serbest yazılır (`dhl kargo`, `Sürat Kargo`, `hepsijet`); kanonik koda çevirme tek yerdedir: `Extension.Application/Services/Cargo/CargoProviderCodes.Resolve` (boşluk/aksan/büyük harf farkı temizlenir, tanınmayan kod `CARGO_002`). Aynı çözümleme kimlik bilgisi okumada (`MarketplaceCredentialProvider`) ve gönderi kaydında (`CargoShipmentService`) da uygulanır: kanonik kod tabloda birebir yoksa aktif tanımların kodları çözümlenip eşleştirilir. DHL Kargo eskiden MNG'ydi: hesap ve gateway aynı kaldığı için servis adresleri hâlâ `api.mngkargo.com.tr`'dir. Migration: `Migrations/Extension/2026-09-29/AddCargoShipments.sql` (eski `Migrations/Extension/2026-09-22/AddCargoLogs.sql` yerine geçer, iki log tablosunu düşürür).

### Credential Anahtarları (CompanyExtensionSettings)
| Provider | Zorunlu | Opsiyonel |
|----------|---------|-----------|
| `ikas` | `store_name`, `api_key`, `api_secret` | `api_version` (varsayılan `v1`), `mcp_token` (MCP anahtarı) |
| `trendyol` | `seller_id`, `api_key`, `api_secret` | — |
| `shopify` | `shop`, `access_token`, `api_version` | — |
| `boyner` | `seller_id`, `client_id`/`api_key`, `client_secret`/`api_secret` | `base_url`, `user_agent` |
| `beymen` | `api_key`, `api_secret` | `siteurl` (varsayılan `https://partner-api.beymen.com/`) |
| `idefix` | `vendor_id`, `api_key`, `api_secret` | `pim_base_url` (varsayılan `https://merchantapi.idefix.com/pim`), `oms_base_url` (varsayılan `https://merchantapi.idefix.com/oms`) |
| `hepsiburada` | `seller_id`, `api_key`, `user_agent` | `order_base_url`, `oms_base_url`, `catalog_base_url`, `listing_base_url`, `asktoseller_base_url` |
| `ticimax` | `siteurl`, `web_service_code` | — |
| `instagram` | `access_token` (Meta panelinde hesap için üretilen anahtar) | — (`instagram_account_id`, `instagram_username` bağlantı testi yazar, elle girilmez) |
| `modanisa` | `username`, `password` | `integrator_name` (boşsa `SelfIntegration`), `base_url` (varsayılan canlı) |
| `ciceksepeti` | `api_key` | `seller_id`, `integrator_name` (User-Agent için), `base_url` (varsayılan canlı) |
| `n11` | `api_key` (appKey), `api_secret` (appSecret) | `base_url` (varsayılan `https://api.n11.com/`), `integrator` (fiyat/stok isteğinde; boşsa `AIMessage`) |
| `dhlcargo` | `api_key`, `api_secret`, `customer_code`, `password` | — (iade gönderisinde taraf bilgisi siparişin müşterisinden gelir; `company_*` anahtarları okunmaz) |
| `arascargo` | `user_name`, `password` (takip için `customer_code`) | `ws_url` |
| `yurticicargo` | `api_key_go`/`user_name` + `api_secret_go`/`password` (gönderici ödemeli), `api_key_ao` + `api_secret_ao` (alıcı ödemeli) | `ws_url`, `tax_number`, `tax_office_name`, `tax_office_id` |
| `suratcargo` | `api_key_go`/`user_name` + `password_go`/`password` (gönderici ödemeli), `api_key_ao` + `password_ao` (alıcı ödemeli); iptal için `customer_code_go`/`customer_code` ve `customer_code_ao` | `ws_url` |
| `hepsijetcargo` | `user_name`, `password`; oluşturma için `company_name`, `abbreviation_code`, `company_address_id`, `xdock_abbreviation_code`, `sender_city`, `sender_address` | `sender_town` (boşsa `sender_city`) |
| `nebim` | `databaseName` + Integrator ile `nebim_integrator_url`, `userGroupCode`, `userName`, `password`; SQL ile `sql_server`, `sql_username`, `sql_password` | `use_sql_connection` (`true` / `false`, varsayılan kapalı; bkz. "Nebim bağlantısı") |
