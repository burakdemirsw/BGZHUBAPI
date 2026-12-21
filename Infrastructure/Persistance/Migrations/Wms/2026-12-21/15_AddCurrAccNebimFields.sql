/*
    RAFTAKİP cari kartı: Nebim cdCurrAcc'ta olup bizde olmayan, tanım tablosu gerektirmeyen dört alan (kullanıcı isteği, 2026-12-21).

      Nebim cdCurrAcc              Bizde (dbo.WmsCurrAcc; firma veritabanında Wms öneki yok)
      IsSubjectToEShipment         IsSubjectToEShipment   e-irsaliye mükellefi mi
      MersisNum                    MersisNum              MERSİS numarası (kurumsal cari, e-belgelerde kullanılır)
      IsVIP                        IsVIP                  VIP müşteri
      IBAN                         IBAN                   carinin banka hesabı (Nebim'de 30 karakter; bizde uluslararası en uzun IBAN'a göre 34)

    Alınmayan cdCurrAcc alanları (tanım tablosu ya da süreç bizde yok): unvan, baba adı, ticari fatura düzenleme, sözleşme tarihi,
    vade formülü, üretim, alacak bakiyesine izin, kur tipi, yalnız seçili döviz, müşteri / tedarikçi tipi, mağaza hiyerarşisi, indirim /
    kâr / lot / ödeme planı / fiyat / promosyon grupları, satış kanalı, barkod tipi, masraf merkezi, muhasebe tipi, ASN zorunluluğu,
    banka / şube / hesap tipi / hesap no / SWIFT, asgari bakiye, hesap açılış / kapanış, e-fatura / e-irsaliye başlangıç tarihi, e-fatura
    onay kuralı, satın alma talebi, DBS, seri numarası takibi, bloke / kilit (bizde IsActive).

    Firma veritabanlarında ve şablonda çalışır (Wms öneki basılırken atılır):
      tools/company-db/Update-CompanyDatabases.ps1 -ScriptPath <bu dosya>

    SIRA: yeni API yayınlanmadan ÖNCE (yeni API kolonları okur). Yalnız ekler, idempotenttir. Kolonlar CreateWmsDatabase.sql'deki
    tanımla aynıdır.
*/
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
GO

IF OBJECT_ID(N'dbo.WmsCurrAcc', N'U') IS NULL OR OBJECT_ID(N'dbo.WmsItemTypes', N'U') IS NULL
BEGIN
    RAISERROR(N'İptal edildi: bu script firma veritabanına ve şablona basılır (Update-CompanyDatabases.ps1).', 16, 1);
    SET NOEXEC ON;
END
GO

IF COL_LENGTH(N'dbo.WmsCurrAcc', N'IsSubjectToEShipment') IS NULL ALTER TABLE dbo.WmsCurrAcc ADD IsSubjectToEShipment BIT NOT NULL DEFAULT 0;  -- e-irsaliye mükellefi
IF COL_LENGTH(N'dbo.WmsCurrAcc', N'MersisNum') IS NULL ALTER TABLE dbo.WmsCurrAcc ADD MersisNum NVARCHAR(20) NULL;  -- MERSİS numarası
IF COL_LENGTH(N'dbo.WmsCurrAcc', N'IsVIP') IS NULL ALTER TABLE dbo.WmsCurrAcc ADD IsVIP BIT NOT NULL DEFAULT 0;  -- VIP müşteri
IF COL_LENGTH(N'dbo.WmsCurrAcc', N'IBAN') IS NULL ALTER TABLE dbo.WmsCurrAcc ADD IBAN NVARCHAR(34) NULL;  -- carinin IBAN'ı
GO

SET NOEXEC OFF;
GO
