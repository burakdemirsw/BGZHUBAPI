# Scenario Instructions — .NET Version Upgrade

## Scenario Parameters
- **Solution**: `C:\Users\ASUS\source\repos\AıMessage\AıMessage.slnx`
- **Target Framework**: net10.0 (.NET 10.0 LTS)
- **Repo Root**: `C:\Users\ASUS\source\repos\AıMessage`

## Source Control
- **Source branch**: `master`
- **Working branch**: `upgrade-to-NET10`
- **Pending changes action**: Committed before branch switch

## Preferences

### Flow Mode
**Automatic** — Run end-to-end, only pause when blocked or needing user input.

### Technical Preferences
- .NET 10 her yerde kullanılacak (kullanıcı tercihi)

### Execution Style
*(none yet)*

### Custom Instructions
*(none yet)*

### Commit Strategy
**After Each Task** — Her görev tamamlandıktan sonra commit.

## Strategy
**Selected**: All-at-Once
**Rationale**: 4 proje, düşük karmaşıklık, API uyumsuzluğu yok, tüm projeler aynı anda yükseltilebilir.

### Execution Constraints
- Tüm projeler birlikte yükseltilir — katman sıralaması yok
- SDK-style dönüşümü ön koşul olarak tamamlanmalı
- Tek bir build-fix geçişi — TFM ve paket güncellemelerinden sonra çözüm derlenmeli
- Test doğrulaması yükseltme tamamlandıktan sonra yapılacak

## Key Decisions Log
- All-at-Once strateji seçildi: 4 proje, düşük risk, net472→net10.0
