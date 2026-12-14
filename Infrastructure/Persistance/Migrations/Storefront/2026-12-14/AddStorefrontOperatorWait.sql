/*
    E-Ticaret AI Asistanı — İdare etme modu (Ayarlar > Çalışma Saatleri): yetkiliye bildirilen talebe mağaza cevap yazmazsa
    müşteriye bir kez "talebiniz iletildi, bilginiz olsun" mesajı yazılır.

      dbo.StorefrontWidgets.IsOperatorWaitMessageEnabled   0 (varsayılan): kapalı, mesaj yazılmaz
      dbo.StorefrontWidgets.OperatorWaitMinutes            bildirimden kaç dakika sonra
      dbo.StorefrontWidgets.OperatorWaitMessage            mağazanın metni; boşsa hazır metin
      dbo.StorefrontChatSessions.OperatorWaitMessageDate   mesajın yazılacağı an (UTC); yazılınca ya da istek kapanınca boşalır

    Var olan kayıtlarda davranış değişmez. İdempotenttir. API açılırken de çalışır (gömülü: StorefrontOperatorWait.Fields.sql,
    AppSchemaInstaller); API'nin bu sürümü kolonlar olmadan sohbetleri ve asistan ayarlarını okuyamaz. GO ve süslü ayraç
    kullanılmaz (EF, script'i biçim metni olarak okur).
    Önkoşul: CreateStorefrontTables.sql.
*/
IF COL_LENGTH(N'dbo.StorefrontWidgets', N'IsOperatorWaitMessageEnabled') IS NULL
    ALTER TABLE dbo.StorefrontWidgets
        ADD IsOperatorWaitMessageEnabled BIT NOT NULL CONSTRAINT DF_StorefrontWidgets_IsOperatorWaitMessageEnabled DEFAULT 0;

IF COL_LENGTH(N'dbo.StorefrontWidgets', N'OperatorWaitMinutes') IS NULL
    ALTER TABLE dbo.StorefrontWidgets
        ADD OperatorWaitMinutes INT NOT NULL CONSTRAINT DF_StorefrontWidgets_OperatorWaitMinutes DEFAULT 15;

IF COL_LENGTH(N'dbo.StorefrontWidgets', N'OperatorWaitMessage') IS NULL
    ALTER TABLE dbo.StorefrontWidgets ADD OperatorWaitMessage NVARCHAR(300) NULL;

IF COL_LENGTH(N'dbo.StorefrontChatSessions', N'OperatorWaitMessageDate') IS NULL
    ALTER TABLE dbo.StorefrontChatSessions ADD OperatorWaitMessageDate DATETIME2 NULL;

-- Yeni kolon aynı batch'te derlenemediği için dinamik SQL
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.StorefrontChatSessions') AND name = N'IX_StorefrontChatSessions_OperatorWait')
    EXEC (N'CREATE INDEX IX_StorefrontChatSessions_OperatorWait
                ON dbo.StorefrontChatSessions (OperatorWaitMessageDate)
                WHERE OperatorWaitMessageDate IS NOT NULL;');
