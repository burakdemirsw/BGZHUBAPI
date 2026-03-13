
## [2026-03-13 15:12] 01-sdk-conversion

3 klasik projeyi (Domain, Application, Persistance) SDK-style formata dönüştürdüm. Tüm projeler bireysel olarak başarıyla derlendi. TargetFramework değiştirilmedi (hâlâ net472). Sorun yok.


## [2026-03-13 15:17] 02-upgrade-all-projects

3 projenin TFM'sini net472 → net10.0'a güncelledim. Microsoft.Extensions.DependencyInjection.Abstractions 8.0.2 → 10.0.5 yükseltildi. Eski .NET Framework referansları temizlendi. Tam çözüm derlemesi başarılı (4 proje, 0 hata).

