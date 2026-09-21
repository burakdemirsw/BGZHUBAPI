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
| **Extension.Persistance** | Extension.Application, Extension.Domain, Ai.Application, Persistance, Application, Domain | Api, Ai.Persistance |
| **Api** | Application, Domain, Persistance*, Ai.Persistance*, Extension.Persistance* | — |

> *Api → Persistance / Ai.Persistance / Extension.Persistance referansları sadece
> `AddPersistanceServices()`, `AddAiServices()` ve `AddExtensionServices()` DI çağrıları içindir.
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
  ├── Password → HMAC-SHA256 hash
  ├── Token oluştur (AccessToken + RefreshToken)
  ├── User kaydet (RefreshToken + RefreshTokenEndDate ile)
  ├── Hoş geldin maili at (IsFirst=true MailSetting ile, hata olsa bile register engellenmez)
  └── Token dön
```

**Login:**
```
POST /api/auth/login (Public)
  ↓
AuthService.LoginAsync()
  ├── Email ile user bul → bulunamadı? → throw InvalidCredentials (401)
  ├── Password hash karşılaştır → eşleşmedi? → throw InvalidCredentials (401)
  ├── IsBlocked? → throw UserBlocked (403)
  ├── Token oluştur
  ├── RefreshToken güncelle + LastLoginDate set et
  └── Token dön
```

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
| Public endpoint'ler | Sadece `AuthController` → login, register, refresh-token |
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

### 5.5 AI ve Sohbet Katmanları (Ai.Domain / Ai.Application / Ai.Persistance)

**Amacı**: Sohbet (conversation/message) ve AI (asistan, model, sağlayıcı, chat akışı, tool yetersizliği,
prompt) alanı çekirdek katmanlardan ayrı üç projede yaşar.

| Proje | Konum | İçeriği |
|-------|-------|---------|
| `Ai.Domain` | `Core/Ai.Domain/` | 27 entity: `AiAssistant`, `AiKnowledge(+Type)`, `AiMessage`, `AiModel(+Setting/Definition)`, `AiProvider(+Setting/Definition)`, `AiRequestLog`, `AiToolGap(+Reason)`, `Conversation(+List/ListDescription/Note/Segment/Tag/ToolCall/Type)`, `Message`, `MessageReactionReason`, `Prompt(+AiAssistant/Type)`, `Tag` |
| `Ai.Application` | `Core/Ai.Application/` | `DTOs/{Ai,AiAssistant,AiModel…,Chat,Conversation*,Message,Prompt*,Tag}`, `Repositories/{Ai,Communication}`, `Services/{Ai,Chat,Communication}`. LLM/chat konfigürasyonu (`AiChatLlmOptions`, `AiChatProcessingOptions`, `AiRequestLogFineTuneOptions`) da buradadır |
| `Ai.Persistance` | `Infrastructure/Ai.Persistance/` | `Concretes/Repositories/{Ai,Communication}`, `Concretes/Services/` (AI CRUD servisleri), `Concretes/Services/AiChatServices/` (chat akışı + `Validators/`), `Concretes/Services/Communication/` (conversation/message servisleri), `ServiceRegistration.cs` (`AddAiServices`) |

**Kuralları:**
- `Ai.Domain` yalnızca `Domain`'e bağımlıdır. Ters yön **yasak**: `Company` ve `Segment` artık
  `Conversations` / `AiAssistants` / `ConversationSegments` gibi navigation tutmaz; ilişki
  `OnModelCreating` içinde `WithMany()` ile FK üzerinden kurulur.
- AI chat, extension'lara **yalnızca `Extension.Application` sözleşmeleri** üzerinden erişir
  (`IMarketplaceToolRouter`, `INebimToolRouter`, `IExtensionRequestLogService` …).
  `Ai.Persistance` → `Extension.Persistance` referansı **yasak**.
- Sohbet dışı kalanlar çekirdek `Persistance`'ta kalır: `Notification*`, `Shortcut*`, `Segment`,
  `Dashboard`, `Presence`. Bunlar AI tiplerine `Ai.Domain` / `Ai.Application` üzerinden erişir.
- `IChatNotificationService` sözleşmesi `Ai.Application`'da, SignalR implementasyonu Api katmanındadır.

---

### 5.6 Extension Katmanları (Extension.Domain / Extension.Application / Extension.Persistance)

**Amacı**: Pazaryeri, website, kargo, ERP (Nebim) ve e-fatura entegrasyonları çekirdek katmanlardan
ayrı üç projede yaşar. Yeni bir sağlayıcı eklemek çekirdek Domain/Application/Persistance'a dokunmaz.

| Proje | Konum | İçeriği |
|-------|-------|---------|
| `Extension.Domain` | `Core/Extension.Domain/` | `ExtensionCategory`, `ExtensionDefinition`, `ExtensionSettingDefinition`, `ExtensionFunctionTool`, `CompanyExtension`, `CompanyExtensionSetting`, `ConversationMessageExtension`, `ExtensionRequestLog`, `NebimQuery*` entity'leri |
| `Extension.Application` | `Core/Extension.Application/` | `IXxxService` / `IXxxRepository` sözleşmeleri ve DTO'lar: `DTOs/{Marketplace,InvoiceIntegrator,Nebim,ExtensionRequestLog,Company}`, `Services/{Marketplace,InvoiceIntegrator,Nebim}`, `Repositories/{Extension,Nebim}` |
| `Extension.Persistance` | `Infrastructure/Extension.Persistance/` | `Concretes/Repositories/`, `Concretes/Services/{Marketplace,Website,Cargo,Erp/Nebim,InvoiceIntegrator}`, `ServiceRegistration.cs` (`AddExtensionServices`) |

**Kuralları:**
- `Extension.Domain`, `Domain` ve `Ai.Domain`'e bağımlıdır (`BaseEntity` + `Company`/`User`/`Conversation`/`Message` navigation'ları).
  Ters yön **yasak**: `Domain` entity'leri extension tiplerine navigation tutmaz, yalnızca FK (`ExtensionId`) taşır
  (`AiKnowledge`, `AiToolGap`, `ConversationToolCall`, `Company`, `Message`). İlişki `OnModelCreating` içinde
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
  (bağlı tanımlar koda FK verir), bağlı tanımı olan kategori silinmez. Migration: `Migrations/AddExtensionCategories.sql`.
- `ExtensionDefinition.Mention` alanının okunma biçimi `Extension.Application/ExtensionMentionAliases.cs`
  içindedir; hem AI chat (`AiChatExtensionResolver`) hem de `ExtensionFunctionToolService` aynı
  çözümlemeyi kullandığı için sözleşme katmanında tutulur.

---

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
   - `ILogService` ile `AppLogs` tablosuna yazar (IP, path, method, query, stacktrace)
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
- `ILogService` interface'i 3 metod sunar: `LogErrorAsync`, `LogWarningAsync`, `LogInfoAsync`
- Sadece `ExceptionHandlingMiddleware` tarafından kullanılır (şu an)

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
- Create'de `Id = Guid.NewGuid()`, `CreatedDate = DateTime.UtcNow`, `UpdatedDate = DateTime.UtcNow`
- İlişkili entity'ler tek servis altında toplanabilir (AddressService, AppService pattern'i)

---

## 9. Mevcut Servis Haritası

| Controller | Service | Entity'ler | Notlar |
|------------|---------|-----------|--------|
| `AuthController` | `AuthService` | User, Token | Public (no auth), register sonrası mail |
| `UsersController` | `UserService` | User | |
| `RolesController` | `RoleService` | Role | |
| `MenusController` | `MenuService` | Menu | |
| `RoleMenusController` | `RoleMenuService` | RoleMenu | Rol-Menü ilişkisi |
| `RoleUsersController` | `RoleUserService` | RoleUser | Rol-Kullanıcı ilişkisi |
| `ItemsController` | `ItemService` | Item | by-application filtresi |
| `UserCompaniesController` | `UserCompanyService` | UserCompany | |
| `AddressesController` | `AddressService` | Country, City, District | Birleşik servis |
| `AppsController` | `AppService` | Application, ApplicationUser, ApplicationProperty | Birleşik servis |
| `MailSettingsController` | `MailSettingService` | MailSetting | CRUD + mail gönderme (`/send`) |
| `NetGsmSettingsController` | `NetGsmSettingService` | NetGsmSetting | SMS ayarları |
| `NvidiaController` | `NvidiaService` | AiProvider, AiModel, AiProviderSetting, AiModelSetting (okuma) | NVIDIA NIM `chat/completions` + `models`; `?aiProviderId=` opsiyonel, model AiModels'te kayıtlı olmalı |
| `AiProviderSettingsController` | `AiProviderSettingService` | AiProviderSettingDefinition, AiProviderSetting | Birleşik servis; tanımlar `definitions/*`, değerler kök rota |
| `AiModelSettingsController` | `AiModelSettingService` | AiModelSettingDefinition, AiModelSetting | Birleşik servis; tanımlar `definitions/*`, değerler kök rota |
| `AiToolGapsController` | `AiToolGapService` | AiToolGap, AiToolGapReason | Tool yetersizlik kayıtları (`paged`, çözüm işaretleme) + tür kataloğu (`reasons/*`, IsActive ile kayıt aç/kapa) |
| `ExtensionRequestLogsController` | `ExtensionRequestLogService` | ExtensionRequestLog (okuma) | Extension dış API çağrı logları: `paged` (şirket/sağlayıcı/tool/başarı/konuşma/tarih filtresi), `by-conversation`, `failed`, `reports/usage` (sağlayıcı/tool/gün kırılımı, SQL'de gruplanır; JSON gövdeleri yalnızca `GET {id}`'de döner) |

---

## 10. Geliştirme Notları

- **TFM**: `net10.0` — değiştirme
- **Nullable**: Tüm projelerde `enable`
- **ImplicitUsings**: Api projesinde `enable`
- **DB**: SQL Server, `ConnectionStrings:DefaultConnection`
- **JWT Config**: `Token:SecurityKey`, `Audience`, `Issuer`, `AccessTokenExpirationMinutes`, `RefreshTokenExpirationMinutes`
- **API Docs**: Development'ta `/scalar/v1` (Scalar UI, BluePlanet theme)
- **Klasör yapısı**: Repository'ler `Concretes/Repositories/`, Service'ler `Concretes/Services/`

### WMS Sipariş Aktarımı (pazaryeri / website → WmsOrders)
- **Katmanlar**: sözleşme `Wms.Application/Services/{IWmsOrderImportService, IWmsOrderSyncService, IWmsOrderSourceAdapter}`, normalize model `Wms.Application/DTOs/OrderImport/` (`WmsOrderImportRequest`: müşteri + adresler + satırlar + kargo, tutarlar KDV dahil birim). İmplementasyon `Wms.Persistance/Concretes/Services/OrderImport/` (`WmsOrderImportService` tabloları açar, `WmsOrderSyncService` mağazaları tarar, `WmsOrderSyncBackgroundService` periyodik çalışır), sağlayıcı çevirileri `OrderImport/Adapters/` (trendyol, hepsiburada, ikas, shopify, boyner, beymen, ticimax; ideasoft ham JSON döndüğü için yok). HTTP: `WmsOrderImportController` → `api/wms/order-import/{sync, import-by-number, import, sync-states/paged}`.
- **Tek transaction'da açılan tablolar**: `WmsCustomers` (+`WmsCustomerDesc`, `WmsCustomerCommunications` e-posta/telefon, `WmsCustomerAddresses` hash'li teslimat/fatura, `WmsCustomerDefault`), `WmsItems` (+`WmsItemDescriptions`, `WmsColor`/`WmsColorDesc`, `WmsItemDim1`/`Desc`, `WmsItemVariants`, `WmsItemBarcodes`), `WmsOrders`, `WmsOrderPostalAddresses` (1 teslimat, 2 fatura), `WmsOrderLines` + `WmsOrderLineCurrencies`, `WmsOrderPayments`, `WmsOrderCargos` (IsCurrent), `WmsIntegrationInbox`, eksikse `WmsCountry`/`WmsState`/`WmsCity`/`WmsDistrict`/`WmsTaxOffice` (+Desc) ve `WmsCodeSequences`. Bu servis repository yerine doğrudan `WmsDbContext` kullanır (≈20 tablo, tek transaction, `CreateExecutionStrategy` içinde). Üretilen EF konfigürasyonlarında ilişki (`HasOne`/`HasForeignKey`) tanımı **yoktur**; EF tek `SaveChanges` içinde ana kayıt/alt kayıt INSERT sırasını çözemez. Bu yüzden ana kayıtlar `FlushAsync` ile ayrı turda yazılır (müşteri → açıklama/iletişim/adres → varsayılan, ürün/renk/beden → açıklama/varyant → barkod, sipariş başlığı → adres/satır/kargo, satır → tutar). Yeni bir FK'lı tablo eklenirse `FlushAsync` noktası da eklenmelidir; transaction bölünmez.
- **Şema kuralları (CreateWmsDatabase.sql)**: (1) Audit kolonları `CreatedUserId` / `LastUpdatedUserId` **NOT NULL**'dur; oturum kullanıcısı yoksa `IWmsSystemUserProvider` sistem kullanıcısını (dbo.Users'taki en eski kayıt) yazar, seed'ler de aynı kullanıcıya yazılır. (2) Ofis ve depo zorunludur (`WmsOrders`, `WmsInvoices`, `WmsClaims`): şirkette aktif ofis/depo yoksa aktarım hata verir, hiçbir satır yazılmaz — kurulumda her şirkete `M` / `1-1-1` (Merkez Ofis / Merkez Depo) açılır. (3) Başka tabloda takip edilen veri ana tabloda tekrar edilmez: sipariş müşterinin adını/e-postasını/telefonunu, satır ürün adını/renk-beden adını/görselini, kargo ham firma adını taşımaz — hepsi kod veya Id ile bağlanır (görsel `WmsItemVariants.ImageUrl`). (4) Ham JSON veritabanında saklanmaz; yalnızca `PayloadHash` (SHA-256) tutulur, gerekirse sağlayıcıdan tekrar çekilir. (5) Durum ve ödeme belge başlığında metin değildir: `WmsOrders.StatusCode` → `WmsOrderStatus(+Desc)`, `WmsClaims.StatusCode` → `WmsClaimStatus(+Desc)`, ödemeler `WmsOrderPayments` (yöntem + tutar + döviz). Sağlayıcının ham durumu yalnızca `WmsOrderStatusMappings` / `WmsClaimStatusMappings` tablolarındadır. (6) Vergi dairesi metin değil `TaxOfficeCode`'dur (`WmsTaxOffice(+Desc)`, Nebim `cdTaxOffice`'ten 1033 satır). (7) Sipariş türü ve süreç kodu da kod tablosundan gelir: `WmsOrders.OrderTypeCode` → `WmsOrderType(+Desc)` (Nebim `bsOrderType`: 1 Alınan, 3 Verilen), `WmsOrders.ProcessCode` / `WmsInvoices.ProcessCode` → `WmsProcess(+Desc)` (Nebim `bsProcess`: 17 kod, `TransTypeCode` 1 giriş / 2 çıkış / 3 dahili).
- **Mağaza (Store)**: `dbo.WmsStores` (+`WmsStorePostalAddresses`) — depo tablolarıyla aynı desendedir.
  Mağazanın cari kartı ayrı tablo değildir: `WmsStores (CompanyId, CustomerTypeCode = 5, CustomerCode)` →
  `dbo.WmsCustomers` FK'sı ile bağlanır, mağaza ünvanı belgelerde tekrar edilmez. Depo ve belgeler mağazaya
  yalnızca `StoreCode` (NULL olabilir) ile bağlanır: `WmsWarehouses`, `WmsOrders`, `WmsInvoices`,
  `WmsInnerHeaders`, `WmsStock`, `WmsShelfStock`, `WmsShelfCounts`, `WmsPickings`. Bu tabloların bir kısmı
  mağaza tablosundan önce oluştuğu için FK'lar şemanın sonundaki ALTER TABLE bloğunda kurulur.
- **Depo kodu**: `1-{WarehouseTypeCode}-{sıra}` (ör. `1-1-1`, `1-1-2`). Kod istekle gelmez; sıra numarası
  `WmsCodeSequences (CompanyId, SequenceCode='Warehouse-{tip}')` satırından kilitlenerek alınır.
  Müşteri kodu, sipariş numarası ve depo kodu aynı üreteci kullanır: `IWmsCodeSequenceService`.
- **Müşteri kodu**: `1-{CustomerTypeCode}-{sıra}` (ör. `1-4-1`, `1-4-2`). Sıra numarası `WmsCodeSequences (CompanyId, SequenceCode='Customer-{tip}')` satırından `UPDLOCK, HOLDLOCK` ile alınır; eşzamanlı aktarımlar aynı kodu üretemez. Sağlayıcı müşteri kimliği koda karışmaz, kartta `ExternalCustomerId`'dedir (eşleştirme sırası: ExternalCustomerId → e-posta → telefon).
- **Kurallar**: tekillik `(CompanyId, ExtensionCode, SourceOrderKey)` — `WmsOrders.ExtensionCode` sağlayıcı adını metin olarak tutmaz, `dbo.ExtensionDefinitions (Code)`'a FK verir (tanımsız kod aktarımı durdurur); diğer WMS tabloları (müşteri, iade, gelen kutusu, eşleme tabloları) aynı kodu henüz `SourceProvider` alanında tutar — Trendyol/Boyner/Beymen'de paket/gönderi id'si, diğerlerinde sipariş id'si; aynı ham JSON (`PayloadHash`) ikinci kez işlenmez; `SourceLastModifiedDate` eskiyse güncelleme atlanır. WMS `OrderNumber` = `1-{ProcessCode}-{sıra}` (ör. `1-RSD-1`); sıra müşteri kodundaki gibi `WmsCodeSequences (SequenceCode='Order-{ProcessCode}')` üzerinden kilitlenerek alınır ve yalnızca sipariş ilk kez açılırken üretilir. Süreç ve tür `WmsOrderSync:DefaultProcessCode` (varsayılan `RSD`) ve `DefaultOrderTypeCode` (varsayılan 1) ayarlarından gelir; kod `WmsProcess`/`WmsOrderType`'ta yoksa aktarım durur. Barkod `WmsItemBarcodes`'ta varsa katalog kaydı esastır; yoksa stok/model kodundan ürün, renk/beden adından kod (`LACIVERT`, `38`) üretilir. Durum/ödeme/kargo çevirileri `WmsOrderStatusMappings`, `WmsPaymentMethodMappings`, `WmsDeliveryCompanyMappings` tablolarından okunur; eşleşmeyenler uyarı olarak döner, kod tarafında sabit yoktur. Ülke/il/ilçe/vergi dairesi `WmsCountry`/`WmsCityDesc`/`WmsDistrictDesc`/`WmsTaxOfficeDesc` ile eşlenir; eşleşmeyen kod `EnsureCodeTablesAsync` içinde aktarımın transaction'ında açılır (`TR.SANLIU`, `TR.34.KADIKOY`, `VD.KADIKOY` gibi addan üretilen deterministik kod; kısaltma çakışırsa sıra numarası eklenir). Yeni il bir `WmsState`'e bağlanmak zorunda olduğundan sağlayıcı bölge göndermezse ilin adıyla il grubu da açılır; ülke kodu gelmezse `WmsOrderSync:DefaultCountryCode` kullanılır. Açılan kayıtlar uyarı olarak döner. Kargo ücreti `KARGO` hizmet ürünüyle (ItemTypeCode 4) ayrı satırdır. `PickedQuantity`/`ReturnedQuantity` ve sağlayıcıdan gelmeyen mevcut satırlar korunur.
- **Senkron**: kaldığı yer `WmsSyncStates (CompanyExtensionId, EntityType=1)`; pencere = `LastSyncedDate − OverlapMinutes` → şimdi (ilk çalışmada `InitialLookbackDays`), sağlayıcı sınırına göre parçalanır (Trendyol/Boyner 14 gün, Hepsiburada 24 saat). Sağlayıcı sorgusu patlarsa pencere ilerlemez; tek siparişin hatası diğerlerini durdurmaz (inbox'ta Error). Config `appsettings.json → WmsOrderSync` (`Enabled` varsayılan false, `IntervalMinutes`, `InitialLookbackDays`, `OverlapMinutes`, `MaxOrdersPerRun`, `DefaultVatRate`, `ShippingFeeVatRate`, `DefaultCountryCode`, `DefaultProcessCode`, `DefaultOrderTypeCode`).
- **Aktarım ayarları (şirket + extension)**: `dbo.WmsOrderImportSettings` — belge kodları ve müşteri kuralları
  tablodan çözülür. Çözümleme sırası: `(CompanyId, ExtensionCode)` satırı → `(CompanyId, NULL)` şirket geneli satırı →
  `appsettings → WmsOrderSync`. Alanlar: `ProcessCode`, `OrderTypeCode`, `OfficeCode`, `WarehouseCode`,
  `CustomerTypeCode`, `DefaultCurrencyCode` (hepsi ilgili kod tablosuna FK),
  `IsNewCustomerPerOrder` (her siparişte yeni müşteri kartı), `IsMatchCustomerBy{ExternalId,Email}`.
  Sevkiyat yöntemi, KDV oranları, kargo satırı, kod tablosu otomatik açma, aktarım filtreleri ve
  senkron penceresi **tabloda tutulmaz**; değerleri `WmsOrderSyncOptions` ve sabit varsayılanlardan gelir
  (`WmsOrderImportSettingService.ResolveAsync`). Sözleşme `Wms.Application/Services/IWmsOrderImportSettingService`,
  implementasyon `Wms.Persistance/.../OrderImport/WmsOrderImportSettingService`, HTTP `api/wms/order-import-settings`
  (`POST paged`, `resolved/{companyId}?extensionCode=`). Ayar servis scope'u boyunca şirket + sağlayıcı
  başına bir kez okunur; admin panelindeki değişiklik sonraki taramada yansır. Kurulumda her şirkete bir şirket geneli
  satır (`ExtensionCode = NULL`) seed edilir: `RSD` / tür 1 / şirketin varsayılan ofis-deposu / müşteri tipi 4 / `TRY`.
- **Eksik eşleme otomatik açılır**: durum, ödeme yöntemi ve kargo firması eşlemesi bulunamazsa
  (`IsCreateMissingMapping = 1`) satır aktarım sırasında açılır ve `IsAutoCreated = 1` ile işaretlenir.
  Hedef, kod tablosundaki `MatchKeywords` (virgüllü anahtar kelimeler; `WmsOrderStatus`, `WmsClaimStatus`, `WmsPaymentMethod`)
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
- **Kurulum sırası** (önkoşul: dbo.Users, dbo.Companies ve dbo.ExtensionDefinitions dolu olmalı): `ResetWmsDatabase.sql` → `CreateWmsDatabase.sql` → `SeedWmsGeography.sql` → `SeedWmsTaxOffices.sql` (hepsi NebimAI'de, `sqlcmd -f 65001`). Seed'ler dbo.Users boşsa durur. `validate-schema.sh` scripti şemayı LocalDB'de iki kez kurarak doğrular (idempotency + FK). Raporlama görünümleri ayrıca kurulur: `CreateWmsViews.sql` (`WmsAllOrders` satır bazlı — Nebim `AllOrders` karşılığı, `WmsAllOrderHeaders` sipariş başına tek satır, `WmsAllCustomers`; açıklamalar `TR` dilinden okunur). Kurulu veritabanını güncellemek için `Migrations/Wms/AddWmsSettingsAndOperationLogs.sql` (aktarım ayarları + eşleme otomatik açma kolonları + işlem günlüğü + WMS ayar tabloları) çalıştırılır.
- **Üreteç**: Şema değişince `generate-entities.py` → `generate-api.py` sırasıyla çalıştırılır (entity + EF konfigürasyonu, DTO + repository/servis/controller). `export-nebim-taxoffices.py` Nebim `cdTaxOffice`/`cdTaxOfficeDesc`'ten `SeedWmsTaxOffices.sql` üretir. Üretilen CRUD servislerinde kullanıcı zorunludur (`CreateAsync/UpdateAsync(..., Guid userId)`), controller'lar `WmsControllerBase.RequiredUserId` kullanır.
- **Ekran (liste + detay) uçları**: sipariş, müşteri ve ürün ekranları üretilmiş CRUD'dan ayrı, salt okunur
  sorgu servislerinden beslenir: `IWmsOrderQueryService`, `IWmsCustomerQueryService`, `IWmsItemQueryService`
  (sözleşme `Wms.Application/Services/`, DTO `Wms.Application/DTOs/{Order,Customer,Item}/`, implementasyon
  `Wms.Persistance/Concretes/Services/Queries/`). HTTP: `POST api/wms/{orders|customers|items}/list` (filtreli sayfalama)
  ve `GET api/wms/{orders|customers|items}/{id}/details` (tek istekte tüm bölümler); controller'lar `Wms{Order,Customer,Item}ViewsController`,
  aynı rota ön ekindeki üretilmiş CRUD uçlarıyla (`paged`, `{id}`, `update`, `delete`) çakışmaz. Bir kayıt ≈15 tabloya
  yayıldığı için bu servisler de `WmsDbContext`'i doğrudan (AsNoTracking) kullanır. Önce sayfa kesilir, özet alanlar
  (tutar, kargo, ödeme, stok) SQL alt sorgusuyla yalnızca sayfadaki kayıtlar için hesaplanır; kod açıklamaları (TR)
  `WmsDescriptionLookups` ile geçen kodlar için toplu okunur. Müşteri/ürün detayındaki son siparişler sipariş listesiyle
  aynı şekli taşır (`IWmsOrderQueryService.GetListAsync`, müşteri / `ItemCode` filtresi).
- **Listeleme = sayfalama (WMS'te istisnasız)**: `Presentation/Api/Controllers/Wms/` altındaki hiçbir uç liste tamamını
  dönmez. Tüm listelemeler `POST api/wms/{rota}/paged` + gövdede `PaginationRequest` (şirketsiz kod tablolarında
  `AdminPaginationRequest`) alır ve `PagedResult<T>` döner; `GET by-company/{companyId}` ve filtresiz `GET` uçları yoktur.
  Sayfa numarası/boyutu `Wms.Application/DTOs/Common/WmsPagination` ile kıstırılır (varsayılan 20, en fazla 200).
  `SearchTerm` tablonun metin kolonlarında, `SortBy`/`SortDescending` tüm kolonlarında çalışır; sıralama verilmezse
  en yeni kayıt başa gelir. Üretilen kodda bu davranış `generate-api.py` şablonundadır — yeni kolon eklendiğinde
  arama/sıralama kendiliğinden kapsar, elle uç yazılmaz.

### AI Chat Yük Mimarisi (10.000 eşzamanlı istek hedefi)
- **Config**: `appsettings.json` → `AiChatProcessing` (`MaxConcurrentChats`, `MaxConcurrentLlmCalls`, `QueueCapacity`, `DebounceSeconds`, `LlmTimeoutSeconds`, `LlmMaxRetries`, `ConfigCacheSeconds`, `NebimConnectionCacheSeconds`).
- **İki giriş yolu**: `POST /api/conversations/{id}/reply` senkron (yanıtı bekler), `POST /api/conversations/{id}/reply-async` kuyruğa alır (202) → yanıt SignalR `NewMessage` olayıyla `conversation_{id}` grubuna gider (`PresenceHub.JoinConversation`).
- **Eşzamanlılık**: `IAiChatConcurrencyLimiter` (singleton) → global sohbet slotu + global LLM slotu + konuşma bazlı kilit. Her iki giriş yolu da bu limitten geçer.
- **Kuyruk**: `IAiChatQueueService` (bounded Channel) → `AiChatBackgroundService` (conversation bazlı debounce). Kuyruk yoluyla gelen mesajlar DB'ye yazılmış olmalıdır (`AiChatRequest.UserMessageId`); servis son asistan yanıtından sonraki tüm kullanıcı mesajlarını tek turda birleştirir.
- **Önbellek**: `IAiChatContextService` asistan/model/bilgi tabanı/extension/Nebim erişimini, `OpenAiClientService` sağlayıcı ayarlarını, `NebimToolRouter` query kataloğunu `IMemoryCache` ile `ConfigCacheSeconds` süresince tutar. Admin panelinden yapılan değişiklikler bu süre içinde yansır.
- **AiChatService parçaları** (`Ai.Persistance/Concretes/Services/AiChatServices/`): `AiChatExtensionResolver` (/reply & @mention), `AiChatInstructionBuilder` (prompt + guidance), `AiToolArgumentResolver` (CALLBACK_PARAM_), `AiToolResultPreviewBuilder` (modele giden özet), `AiChatRenderPayloadBuilder` (frontend blokları), `AiChatExcelExportBuilder` (şu an akışta çağrılmıyor), `AiToolGapDetector` (tool yetersizliği tespiti). Bunlar saf fonksiyondur; veri erişimi yalnızca `AiChatService` ve `AiChatContextService`'te olur.
- **Tool yetersizliği** (`AiToolGaps` + `AiToolGapReasons`, tüm extension'lar): `AiToolGapDetector` tool seçiminden sonra (Nebim kataloğunda aktif tool yok, extension'ın tool'u yok; Nebim'de mesaja göre ön eleme yapılmaz, tüm aktif tool'lar modele sunulur), her tool çağrısından sonra (hata, boş sonuç) ve tur limitinde tür üretir; `AiChatService` → `IAiToolGapService.RecordAsync` yazar. Türler `Domain.Enums.AiToolGapReasonCode` ↔ `AiToolGapReasons.Code`; `IsActive=0` olan tür kaydedilmez (ToolReturnedNoData varsayılan kapalı). Kayıt hatası sohbeti bozmaz (loglanır), aynı mesaj + tür + tool ikinci kez yazılmaz. Model yalnızca o turda kendisine sunulan tool'ları çalıştırabilir; sunulmayan (eski prompt'tan kalma/uydurulmuş) bir tool çağrısı çalıştırılmaz, modele hata olarak döner ve ToolExecutionFailed olarak kaydedilir.
- **LLM sağlayıcıları (SQL tabanlı)**: İstemci, asistanın `AiProviderId`'sinden seçilir; tür `AiProviders.FirmDescription`'dan çözülür (`AiProviderKind`: adında "openai" / "ollama" / "nvidia" geçmesi yeterli, "Open AI" de tanınır). Tanınmayan sağlayıcı (örn. Anthropic) veya sağlayıcısız çağrı `AiChatLlm:Provider` türündeki ilk aktif sağlayıcıya düşer ve o sağlayıcının kendi modelleri kullanılır. Ayarlar tanım tabanlıdır (Extension deseni, CompanyId yok): sağlayıcı bazlı `api_key`, `api_url`, `timeout_seconds` → `AiProviderSettingDefinitions` + `AiProviderSettings`; model bazlı `temperature`, `top_p`, `input_token_limit`, `output_token_limit`, `input_price`, `output_price` → `AiModelSettingDefinitions` + `AiModelSettings` (`AiModels`'te token limiti/fiyat kolonu yok). Runtime yalnızca `AiSettingKeys`'teki sabit anahtarları okur (büyük/küçük harf duyarsız); pasif tanım yok sayılır, değer boşsa tanımın `DefaultValue`'su kullanılır, DB'de yoksa `AiChatLlm:*` yedeği. Tanım sahibinden (sağlayıcı/model) cascade, değer tanımdan cascade silinir; değerin sahip FK'sı NO ACTION'dır. `AiSettings` tablosu kaldırıldı (`Migrations/ReplaceAiSettingsWithSettingDefinitions.sql`). Model sırası: asistanın `AiModelId`'si, sonra `PriorityOrder`. NVIDIA'da `max_tokens` = `output_token_limit`, maliyet = `input_price`/`output_price` model ayarları (1M token başına USD). Sağlayıcı/model/ayar okumaları `IAiChatContextService`'te önbelleklenir. Tüm sağlayıcılar HTTP'yi `ILlmHttpTransport` (singleton; global LLM slotu + 429/5xx retry) üzerinden atar.
- **DB**: `AddDbContextPool` kullanılır. Yük testinde `ConnectionStrings:DefaultConnection` içine `Max Pool Size` (örn. 300) eklenmesi ve `MaxConcurrentChats` ile uyumlu tutulması gerekir.

---

## 11. ⚠️ Kural İhlali Uyarı Politikası

Copilot, aşağıdaki ihlallerden herhangi birini tespit ederse **kodu uygulamadan önce kullanıcıyı uyarır**,
sebebini açıklar ve doğru yaklaşımı önerir.

| # | İhlal Kategorisi | Örnekler |
|---|-----------------|----------|
| 1 | **Onion Architecture** | Domain'e EF Core/ASP.NET referansı; Application'dan Persistance'a bağımlılık; Persistance'tan Api'ye referans |
| 2 | **DI Kuralları** | Somut sınıf inject etme (`new XxxService()`); Controller'a repository inject etme; `ServiceRegistration` dışında DI kaydı |
| 3 | **Controller Sorumluluğu** | Controller içinde entity oluşturma, DTO↔Entity mapping, null check, iş mantığı yazma |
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

| Sağlayıcı | Dokümantasyon | Interface → Implementasyon | Provider kodu | Sipariş listeleme metodu |
|-----------|---------------|----------------------------|---------------|--------------------------|
| İkas | https://api.myikas.com/api/v1/admin/graphql (Admin GraphQL, Apollo Sandbox) | `IIkasService` → `Website/IkasService.cs` | `ikas` | `GetOrdersAsync(IkasOrderQuery)` → `IkasOrderPage` |
| Trendyol | https://developers.trendyol.com/reference/getproductbase | `ITrendyolService` → `Marketplace/TrendyolService.cs` | `trendyol` | `GetOrdersAsync(TrendyolOrderQuery)`, `GetOrdersByDateRangeAsync(...)` |
| Shopify | https://shopify.dev/docs/api/admin-graphql/2026-04 | `IShopifyService` → `Website/ShopifyService.cs` (sorgular `GraphQl/ShopifyGraphQlQueries.cs`) | `shopify` | `GetOrderListAsync(ShopifyOrderListQuery)` → `ShopifyOrderPage` |
| Boyner | https://merchant.boyner.com.tr/api-documentation | `IBoynerService` → `Marketplace/BoynerService.cs` | `boyner` | `GetOrdersAsync(BoynerOrderQuery)` → `BoynerOrderResponse` |
| Beymen | https://partner-docs.beymen.com/ (soru-cevap: https://partner-docs.beymen.com/#soru-cevap-entegrasyonu) | `IBeymenService` → `Marketplace/BeymenService.cs` | `beymen` | `GetOrdersAsync(BeymenOrderQuery)` → `BeymenOrderResponse` |
| Hepsiburada | https://developers.hepsiburada.com/tr/companies/hepsiburada?category=baslangic&product=baslangic&version=v1.0&guide=getting-started&view=guide — sipariş listeleme referansı: https://developers.hepsiburada.com/tr/hepsiburada/reference/get_orders-merchantid-merchantid — Satıcıya Sor: https://developers.hepsiburada.com/tr/companies/hepsiburada?category=saticiya-sor-entegrasyonu&product=saticiya-sor-entegrasyonu&version=v1.0&op=Soru+Listesi&view=endpoint | `IHepsiburadaService` → `Marketplace/HepsiburadaService.cs` | `hepsiburada` | `GetOrderListAsync(HepsiburadaOrderListQuery)` → `HepsiburadaOrderPageResponse` |
| Trendyol E-Faturam (InvoiceIntegrator) | https://developers.trendyolefaturam.com/OpenApi/trendyol-e-faturam-entegrasyon-dokumani (bireysel API kullanıcısı; Docusaurus SPA — şema sayfanın JS chunk'larında gömülü) | `ITrendyolEFaturamService` (`Core/Extension.Application/Services/InvoiceIntegrator/`) → `Extension.Persistance/Concretes/Services/InvoiceIntegrator/TrendyolEFaturamService.cs`; DTO'lar `Core/Extension.Application/DTOs/InvoiceIntegrator/` | `trendyolefaturam` | — (fatura oluşturma/iptal/durum, mükellef sorgulama) |
| Ticimax | SOAP (site bazlı): `https://{site}/Servis/SiparisServis.svc`, `https://{site}/Servis/UyeServis.svc`, `https://{site}/Servis/UrunServis.svc` — örnek site: https://outfit-man.com | `ITicimaxService` → `Website/TicimaxService.cs`; WCF proxy'ler `Core/Application/Connected Services/Ticimax{Order,Customer,Product}Service/` | `ticimax` | `GetOrdersAsync(TicimaxOrderQuery)` → `List<WebSiparis>` |

### Sağlayıcı Notları
- **İkas**: Token `POST https://{store_name}.myikas.com/api/admin/oauth/token` (client_credentials); GraphQL `https://api.myikas.com/api/{api_version}/admin/graphql`. `listOrder` sorgusu `IkasGraphQlQueries.BuildListOrderQuery` içinde; tarih filtresi `orderedAt` (unix ms), sayfa limiti en fazla 200. AI tool'u `ikas_get_orders` orderNumber verilmezse listeleme yapar; çıktı her iki yolda da düz `List<IkasOrder>`'dır (render katmanı bu şekli bekler).
- **Trendyol**: `ITrendyolService` tipli model döner (`TrendyolOrderResponse`, `TrendyolClaimResponse`, `TrendyolQuestionResponse`, `TrendyolProductInventoryResponse` vb.; modeller Trendyol örnek servis cevaplarına göredir), hata/doğrulamada `InvalidOperationException` fırlatır; router sonucu JSON'a çevirir. Kargo takip numarası gibi long'u aşabilen kimlikler `NumberOrStringJsonConverter` ile string tutulur. `https://apigw.trendyol.com/integration/{order|product|qna|inventory}/sellers/{seller_id}/...`; Basic auth (`api_key:api_secret`), tarihler unix ms, `page`/`size` sayfalama. Sipariş listesi `GET /orders` (`size` en fazla 200); paket bazlı ayrı GET yok, paket numarası `GET /orders?shipmentPackageIds={id}` ile sorgulanır. Müşteri soruları `qna` modülü: `GET /questions/filter` (tarih aralığı en fazla 14 gün, parametresiz son 1 hafta, `size` en fazla 50, `status` WAITING_FOR_ANSWER/ANSWERED/REPORTED/REJECTED/UNANSWERED) ve `POST /questions/{id}/answers` (`{"text"}` 10-2000 karakter, yalnızca WAITING_FOR_ANSWER cevaplanır, süre 3 iş günü). İadeler `order` modülü: `GET /claims` (`claimIds` verilirse diğer filtreler yok sayılır; `claimItemStatus` Created/WaitingInAction/Accepted/Cancelled/Rejected/Unresolved/InAnalysis/WaitingFraudCheck) ve `PUT /claims/{claimId}/items/approve` (`{"claimLineItemIdList":[...],"params":{}}`, yalnızca WaitingInAction onaylanır; 48 saat aksiyonsuz kalan iade otomatik kabul edilir). Ürün listeleme `product` modülü V2: `GET /products/approved/inventory-and-price` (filtresiz tüm onaylı ürünler; `barcode`, `barcodes` en fazla 50, `productMainId`, `stockCode`, `contentId`, `status` archived/blacklisted/locked/onSale/notOnSale, `orderByDirection`; `size` en fazla 100, page × size en fazla 10.000, ötesi `nextPageToken`). V1 `GET /products` (filterProducts) 15 Ekim 2026'da kapanır, kullanılmaz. Stok/fiyat güncelleme `inventory` modülü: `POST /products/price-and-inventory` (`{"items":[{barcode, quantity?, salePrice?, listPrice?}]}`, en fazla 1000 kalem, quantity en fazla 20.000, salePrice ≤ listPrice, aynı istek 15 dk tekrar edilemez, yalnızca değişen alanlar gönderilir) → `batchRequestId`; sonuç `product` modülü `GET /products/batch-requests/{batchRequestId}` (kalem bazlı IN_PROGRESS/SUCCESS/FAILED, 4 saat saklanır). Yazma tool'ları (`trendyol_answer_customer_question`, `trendyol_approve_claim_items`, `trendyol_update_price_and_inventory`) tool açıklamasında kullanıcı onayı ister.
- **Shopify**: `https://{shop}.myshopify.com/admin/api/{api_version}/graphql.json`; tek sorgu maliyet limiti 1000 puan → sipariş listesinde sayfa boyutu en fazla 10 ve alan seti tekil sorguya göre dardır (`OrderListFields`). Arama söz dizimi: `created_at:>=`, `financial_status:`, `fulfillment_status:`. Uygulama 60 günden eski siparişleri yalnızca `read_all_orders` scope'u ile görebilir.
- **Boyner**: `https://merchantapi.boyner.com.tr/sapigw/suppliers/{seller_id}/...`; Trendyol ile aynı sözleşme (Basic auth, unix ms, `page`/`size`).
- **Beymen**: Prod `https://partner-api.beymen.com/`, test `https://stage-partner-api.beymen.com/` (`siteurl` ile değiştirilir); Basic auth (`api_key:api_secret`), tarihler `yyyy-MM-dd` (gün hassasiyetinde), `page`/`size` sayfalama. Siparişler `GET /orders`. Müşteri soruları: `GET /questions/filter` (`status` sayısal QnAStatus: 0 PendingResponse, 1 IssueReported, 2 Rejected, 3 PendingPlatformReview, 4 MerchantResponded, 5 PlatformResponded; servis enum adını da kabul edip sayıya çevirir; `size` varsayılan 10), `POST /questions/{id}/answer` (`{"answer"}`) ve `POST /questions/{id}/report-issue` (`{"reportReason"}`); yazma uçları gövdesiz 200 döner, servis `{"success":true}` ile sarar. Yazma tool'ları (`beymen_answer_customer_question`, `beymen_report_question_issue`) tool açıklamasında kullanıcı onayı ister.
- **Hepsiburada**: Tekil sipariş/paket sorgusu `order_base_url` (varsayılan `https://mpop.hepsiburada.com`); listeleme OMS `oms_base_url` (varsayılan `https://oms-external.hepsiburada.com`) → `GET /orders/merchantid/{seller_id}?offset&limit&begindate&enddate`. `limit` en fazla 100, `offset` 0'dan başlar; tarih biçimi `yyyy-MM-dd HH:mm`; aralık en fazla 24 saat (aşılırsa Hepsiburada `enddate`'i yok sayıp `begindate`+24s uygular). Satıcıya Sor `asktoseller_base_url` (varsayılan `https://api-asktoseller-merchant.hepsiburada.com`, test `https://api-asktoseller-merchant-sit.hepsiburada.com`), diğer API'lerden farklı olarak `merchantId` header'ı da ister: `GET /api/v1.0/issues` (`page` 1 tabanlı, `size` varsayılan 25; `status` sayısal 1 WaitingForAnswer / 2 Answered / 3 Rejected / 4 AutoClosed, çoklu durum tekrarlı `status=` parametresiyle; `sortBy` 0 CreatedAt / 1 ModifiedAt, `desc` varsayılan true; `source` 1 sipariş dışı / 2 siparişle ilgili; servis enum adını da kabul edip sayıya çevirir), `POST /api/v1.0/issues/{number}/answer` (multipart/form-data: `Answer` en fazla 2000 karakter + opsiyonel `file[]`; cevap süresi 1 iş günü, `expireDate` dolunca soru AutoClosed olur ve cevaplanamaz) ve `GET /api/v1.0/issues/count` (durum bazlı sayılar). Yanıt şeması belgelenmediğinden bu üç uç ham JSON (`MarketplaceToolResult`) döner. Yazma tool'u (`hepsiburada_answer_customer_question`) tool açıklamasında kullanıcı onayı ister.
- **Trendyol E-Faturam**: Canlı `https://apigateway.trendyolecozum.com`, test `https://stage-apigateway.trendyolefaturam.com` (`base_url`). `POST /api/auth/signin` (`{email,password}`) token'ı yanıt header'ında `x-access-token` olarak döner; sonraki isteklerde aynı header gönderilir. Token `IMemoryCache`'te JWT `exp`'e kadar tutulur, 401'de bir kez yeniden giriş yapılır; signIn loglamasız istemciyle atılır (şifre ExtensionRequestLogs'a düşmez). Fatura gövdelerindeki zorunlu `companyId`/`userId` istekte yoksa `company_id`/`user_id` ayarından, o da yoksa token claim'lerinden doldurulur; `source` varsayılanı `WEB`. Tutarlar **kuruş** (`long`): 114,55 TL → 11455. İnternet satışı e-arşivde `paymentInfo.purchaseUrl` + `paymentMeans` ve `deliveryInfo` zorunlu. Uçlar: `GET /api/invoice/taxpayers/{taxId}`, `POST .../documents/earchive`, `earchive-by-file` ve `outgoing-einvoice-by-file` (multipart: `invoiceFile` XML + `additionalInformation` JSON), `POST .../earchive/cancel`, `GET .../earchive/status/{uuid}`, `POST .../outgoing-einvoice`, `GET .../outgoing-einvoice/status/{uuid}`, `GET .../sent-reply/{companyId}/{uuid}`, `POST .../outgoing-einvoice/resend`. İptal/yeniden gönderim gövdesiz 200 döner; hatalar problem+json (`title`/`detail`). Status kodları: 10 PROCESSING … 205 CONFIRMED, 305 CANCELLED, 405 FAILED. AI tool'ları yalnızca sorgu + onaylı yazma (`trendyolefaturam_get_taxpayers`, `_get_earchive_status`, `_get_einvoice_status`, `_get_sent_reply`, `_cancel_earchive`, `_resend_einvoice`); fatura oluşturma yalnızca HTTP (`api/extension/trendyolefaturam/...`) üzerinden. Extension kaydı: `Migrations/AddTrendyolEFaturamExtension.sql`.
- **Ticimax**: WCF `BasicHttpBinding` (https ise Transport security). `SelectSiparis(UyeKodu, WebSiparisFiltre, WebSiparisSayfalama)`; int filtrelerde `-1` = tümü. Sıralama `ID DESC`, sayfa boyutu en fazla 100, ürün/ödeme detayları (`UrunGetir`/`OdemeGetir`) açık gelir. Servis hatası yutulur ve boş liste döner (log'a yazılır).

### Credential Anahtarları (CompanyExtensionSettings)
| Provider | Zorunlu | Opsiyonel |
|----------|---------|-----------|
| `ikas` | `store_name`, `api_key`, `api_secret` | `api_version` (varsayılan `v1`) |
| `trendyol` | `seller_id`, `api_key`, `api_secret` | — |
| `shopify` | `shop`, `access_token`, `api_version` | — |
| `boyner` | `seller_id`, `client_id`/`api_key`, `client_secret`/`api_secret` | `base_url`, `user_agent` |
| `beymen` | `api_key`, `api_secret` | `siteurl` (varsayılan `https://partner-api.beymen.com/`) |
| `hepsiburada` | `seller_id`, `api_key`, `user_agent` | `order_base_url`, `oms_base_url`, `catalog_base_url`, `listing_base_url`, `asktoseller_base_url` |
| `ticimax` | `siteurl`, `web_service_code` | — |
| `trendyolefaturam` | `email`, `password` | `base_url` (varsayılan canlı gateway), `source` (varsayılan `WEB`), `company_id`, `user_id` (boşsa token'dan) |
| `nebim` | `nebim_integrator_url`, `databaseName`, `userGroupCode`, `userName`, `password` | — (Nebim veritabanına doğrudan bağlanılmaz; tüm sorgular Integrator `RunProc` ile `NebimQueries.ProcedureName` üzerinden çalışır) |
