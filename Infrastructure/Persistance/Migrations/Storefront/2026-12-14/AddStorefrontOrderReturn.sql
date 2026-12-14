/*
    E-Ticaret AI Asistanı — sohbetten iade / değişim talebi.

      dbo.StorefrontWidgets  IsOrderReturnEnabled (varsayılan kapalı): telefonunu doğrulayan ziyaretçi sohbetten talep açabilir.
                             Talep dbo.WmsReturnClaims'e (Sipariş Takip & İade) yazılır; ayrı tablo yoktur.

    Var olan kayıtlar değişmez. İdempotenttir. API açılırken de çalışır (gömülü: StorefrontOrderReturn.Fields.sql,
    AppSchemaInstaller); API'nin bu sürümü kolon olmadan sohbetleri okuyamaz. GO ve süslü ayraç kullanılmaz (EF, script'i biçim
    metni olarak okur).
    Önkoşul: CreateStorefrontTables.sql.
*/
IF COL_LENGTH(N'dbo.StorefrontWidgets', N'IsOrderReturnEnabled') IS NULL
    ALTER TABLE dbo.StorefrontWidgets
        ADD IsOrderReturnEnabled BIT NOT NULL CONSTRAINT DF_StorefrontWidgets_IsOrderReturnEnabled DEFAULT 0;
