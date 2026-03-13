# .NET Version Upgrade Plan

## Overview

**Target**: Tüm projeleri net10.0'a yükseltme
**Scope**: 4 proje, ~2.4k LOC — 3 proje net472'den net10.0'a, 1 proje zaten net10.0

### Selected Strategy
**All-At-Once** — Tüm projeler tek seferde yükseltilecek.
**Rationale**: 4 proje, düşük karmaşıklık, API uyumsuzluğu yok, güvenlik açığı yok.

## Tasks

### 01-sdk-conversion: Klasik projeleri SDK-style'a dönüştürme

3 klasik proje (Domain.csproj, Application.csproj, Persistance.csproj) SDK-style formata dönüştürülmeli. Bu, TFM güncellemesi için ön koşuldur.

Etkilenen projeler: Domain.csproj, Application.csproj, Persistance.csproj

**Done when**: 3 proje SDK-style formatta ve çözüm başarıyla derleniyor.

---

### 02-upgrade-all-projects: TFM ve paket güncellemesi

Tüm projelerin TargetFramework değerini net10.0'a güncellemek ve paket sürümlerini yükseltmek. Microsoft.Extensions.DependencyInjection.Abstractions 8.0.2 → 10.0.5 güncellemesi dahil.

Etkilenen projeler: Domain.csproj, Application.csproj, Persistance.csproj
Paket güncellemesi: Microsoft.Extensions.DependencyInjection.Abstractions 8.0.2 → 10.0.5

**Done when**: Tüm projeler net10.0 hedefliyor, paketler güncel ve çözüm başarıyla derleniyor.

---

### 03-validation: Derleme ve test doğrulaması

Çözümün temiz derlenmesini ve tüm testlerin geçmesini doğrulamak.

**Done when**: Çözüm hatasız derleniyor ve varsa testler başarıyla geçiyor.
