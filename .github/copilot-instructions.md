# Copilot Instructions

## Proje Yönergeleri
- Proje mimari kurallarına (Onion Architecture, Clean Code, DI, Auth yapısı, Middleware/hata yakalama) aykırı kod veya komut yazılırsa kullanıcıyı uyar. Instructions dosyasındaki kurallara kesinlikle uyulmalı.
- Detaylı mimari kurallar, katman sorumlulukları, auth akışı, middleware yapısı ve kodlama standartları için `.github/instructions/project-overview.instructions.md` dosyasına başvur.
- Projede nebim dışındaki extension tool tanımları veritabanından yönetilmeyecek; diğer tool'lar kod içinde hardcoded olarak tanımlanmalı.
- Extension tool yanıtları her zaman liste şeklinde olmayabilir; uygulama, liste olmayan veya tek nesne yüklerini düzgün bir şekilde ele almalıdır.

## HTTP Method Kuralları
- **KESİNLİKLE HttpPut veya HttpDelete kullanılmamalı!**
- Tüm endpoint'ler sadece `[HttpGet]` veya `[HttpPost]` kullanmalı.
- Update işlemleri için: `[HttpPost("update/{id:guid}")]`
- Delete işlemleri için: `[HttpPost("delete/{id:guid}")]`

## API Response Kuralları
- API'den dönen tüm response'lar `ApiResponse<T>` wrapper'ı içinde dönmeli.
- Controller action'ları doğrudan entity veya DTO dönmemeli.
- Başarılı yanıtlar: `ApiResponse<T>.Success(data)`
- Hata yanıtları: `ApiResponse<object>.Fail("mesaj", statusCode)`
- Silme/güncelleme: `ApiResponse<object>.NoContent("mesaj")`
- Oluşturma: `ApiResponse<T>.Created(data)`
- **SÖZLEŞME VE KURAL:** Projedeki tüm controller metotlarında (Action metodlarında) asenkron işlemler için mutlaka `CancellationToken` kabul edilmeli ve alt katmanlardaki çağrılara iletilmelidir. Bu kural asenkron çalışan tüm endpoint'ler için zorunludur.

## Yüksek Ölçeklenebilirlik Kuralları (10,000+ Eşzamanlı Kullanıcı)
- **Async/Await:** Her zaman `async/await` pattern kullanılmalı, `sync-over-async` kesinlikle yapılmamalı (`.Result`, `.Wait()` kullanılmamalı)
- **DbContext Lifetime:** DbContext **Scoped** olmalı, asla Singleton olmamalı
- **Lock Kullanımı:** `lock` statement kullanımından kaçınılmalı, gerekirse `SemaphoreSlim` tercih edilmelidir
- **Connection Pooling:** SQL connection pooling aktif olmalı, connection string'de `Max Pool Size` ayarlanmalı
- **Response Compression:** Gzip/Brotli compression middleware aktif olmalı
- **Rate Limiting:** Rate limiting middleware uygulanmalı (IP bazlı, kullanıcı bazlı)
- **Caching:** Sık erişilen veriler için Memory Cache veya Distributed Cache (Redis) kullanılmalı
- **Pagination:** Büyük veri setlerinde pagination **zorunlu**, `GetAll()` metodları limit parametresi almalı
- **N+1 Query Problemi:** Eager loading için `Include()`/`ThenInclude()` kullanılmalı, lazy loading kaçınılmalı
- **Tracking:** Read-only sorgularda `tracking: false` veya `AsNoTracking()` kullanılmalı
- **Bulk Operations:** Toplu işlemlerde `AddRangeAsync`, `RemoveRange` kullanılmalı, tek tek ekleme/silme yapılmamalı

## Entity ve DbContext Kuralları
- **ÖNEMLİ:** Eğer bir Entity class'ı değiştiriliyorsa (property ekleme/çıkarma/değiştirme, navigation property değişikliği), **MUTLAKA** `Infrastructure\Persistance\Context\AIMessageDbContext.cs` dosyasını kontrol et ve entity konfigürasyonunu güncelle.
- Entity mapping'leri (ToTable, HasKey, Property constraints, HasOne/HasMany ilişkileri, Ignore ayarları) DbContext'te açıkça tanımlanmalı.
- SQL şemasıyla entity arasında uyumsuzluk olmamalı (kolon adları, tipler, nullable durumlar, string length'leri, decimal precision).
- Entity değişikliği yapıldığında ilgili Repository, Service ve DTO'ların da güncellenmesi gerekip gerekmediği kontrol edilmeli.

## Kullanıcı Tercihleri
- Kullanıcı, AI yanıtında ara tool sorguları ve tüm ara çıktılar yerine yalnızca hedeflenen nihai verinin gösterilmesini tercih ediyor.
- Kullanıcı, asistanın yanıt tonunun sıcak, samimi ve daha fazla emoji içermesini, ancak yine de kısa ve profesyonel olmasını tercih ediyor. 😊
- Kullanıcı, `ShopifyService` içinde `MarketplaceToolResult` kullanılmamasını, `ShopifyOrder` gibi model tabanlı dönüş tercih edilmesini istiyor.
