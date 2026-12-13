/*
    dbo.Conversations'a AI sohbetinin bağlı olduğu müşteri kaydı eklenir (ör. Sohbetler ekranındaki "AI'ya sor" paneli).
      - SourceAppCode  : kaydın uygulaması (AppCodes). STOREFRONT_ASSISTANT: sitedeki müşteri sohbeti
      - SourceRecordId : kaydın kimliği. STOREFRONT_ASSISTANT'ta dbo.StorefrontChatSessions.Id
    İkisi birlikte doludur; AI Sohbet ekranında açılan sohbette boştur. Kayıt başına tek AI sohbeti vardır
    (UQ_Conversations_Source): iki kullanıcı aynı müşteriyi aynı anda açsa da ikinci sohbet oluşmaz. Kaydın tablosuna FK
    yoktur; kayıt silinirse sohbet kalır, yalnız müşterinin adı gösterilmez.

    İdempotenttir. API açılırken de çalışır (gömülü: ConversationSource.Tables.sql, AiCostSchemaInstaller); API'nin bu
    sürümü kolonlar olmadan sohbetleri okuyamaz. GO ve süslü ayraç kullanılmaz (EF, script'i biçim metni olarak okur).
    Önkoşul: dbo.Conversations.
*/
IF COL_LENGTH(N'dbo.Conversations', N'SourceAppCode') IS NULL
    ALTER TABLE dbo.Conversations ADD SourceAppCode NVARCHAR(50) NULL;

IF COL_LENGTH(N'dbo.Conversations', N'SourceRecordId') IS NULL
    ALTER TABLE dbo.Conversations ADD SourceRecordId UNIQUEIDENTIFIER NULL;

-- Yeni kolon aynı batch'te derlenemediği için dinamik SQL
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.Conversations') AND name = N'UQ_Conversations_Source')
    EXEC (N'CREATE UNIQUE INDEX UQ_Conversations_Source
                ON dbo.Conversations (CompanyId, SourceAppCode, SourceRecordId)
                WHERE SourceRecordId IS NOT NULL;');
