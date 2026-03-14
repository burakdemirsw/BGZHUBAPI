# Copilot Instructions

## Proje Yönergeleri
- Proje mimari kurallarına (Onion Architecture, Clean Code, DI, Auth yapısı, Middleware/hata yakalama) aykırı kod veya komut yazılırsa kullanıcıyı uyar. Instructions dosyasındaki kurallara kesinlikle uyulmalı.
- Detaylı mimari kurallar, katman sorumlulukları, auth akışı, middleware yapısı ve kodlama standartları için `.github/instructions/project-overview.instructions.md` dosyasına başvur.

## HTTP Method Kuralları
- **KESİNLİKLE HttpPut veya HttpDelete kullanılmamalı!**
- Tüm endpoint'ler sadece `[HttpGet]` veya `[HttpPost]` kullanmalı.
- Update işlemleri için: `[HttpPost("update/{id:guid}")]`
- Delete işlemleri için: `[HttpPost("delete/{id:guid}")]`

## Entity ve DbContext Kuralları
- **ÖNEMLİ:** Eğer bir Entity class'ı değiştiriliyorsa (property ekleme/çıkarma/değiştirme, navigation property değişikliği), **MUTLAKA** `Infrastructure\Persistance\Context\AIMessageDbContext.cs` dosyasını kontrol et ve entity konfigürasyonunu güncelle.
- Entity mapping'leri (ToTable, HasKey, Property constraints, HasOne/HasMany ilişkileri, Ignore ayarları) DbContext'te açıkça tanımlanmalı.
- SQL şemasıyla entity arasında uyumsuzluk olmamalı (kolon adları, tipler, nullable durumlar, string length'leri, decimal precision).
- Entity değişikliği yapıldığında ilgili Repository, Service ve DTO'ların da güncellenmesi gerekip gerekmediği kontrol edilmeli.
