/*
    AI hafızası: AI Sohbet'te AI'ın kullanıcının kararından, düzeltmesinden ya da tercihinden kendisi yazdığı notlar. Ayrı tablo
    açılmaz; ortak Bilgi Bankası tablosunda (dbo.KnowledgeBaseEntries) işaretli kayıt olarak durur.
      - MemoryScope     : NULL = Bilgi Bankası'nın kendi kaydı; company = firmadaki herkesin sorularında geçer; personal = yalnız
                          OwnerUserId'nin sorularında geçer. Hafıza kayıtları Bilgi Bankası ekranında görünmez, AI Sohbet
                          Ayarlar → Hafıza'da yönetilir.
      - OwnerUserId     : kişisel hafızanın sahibi (dbo.Users.Id); firma hafızasında NULL.
      - CreatedByUserId : kaydı yazdıran kullanıcı (firma hafızasında "kim kaydetti" bilgisi).
      - Reason          : kararın nedeni, kullanıcının sözüyle.
      - ConversationId  : kaydın çıktığı AI Sohbet sohbeti (dbo.Conversations.Id); sohbet silinirse kayıt kalır.

    API'nin bu sürümü kolonlar olmadan Bilgi Bankası'nı okuyamaz: API'den önce çalıştırılır. Eski API kolonları okumaz, onu
    bozmaz. İdempotenttir. GO ve süslü ayraç kullanılmaz. Önkoşul: dbo.KnowledgeBaseEntries.
*/
SET XACT_ABORT ON;
SET NOCOUNT ON;
-- Filtreli indeks bu ayarlar açıkken kurulur (sqlcmd varsayılanı kapalıdır)
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET NUMERIC_ROUNDABORT OFF;

IF COL_LENGTH(N'dbo.KnowledgeBaseEntries', N'MemoryScope') IS NULL
    ALTER TABLE dbo.KnowledgeBaseEntries ADD MemoryScope NVARCHAR(20) NULL;

IF COL_LENGTH(N'dbo.KnowledgeBaseEntries', N'OwnerUserId') IS NULL
    ALTER TABLE dbo.KnowledgeBaseEntries ADD OwnerUserId UNIQUEIDENTIFIER NULL;

IF COL_LENGTH(N'dbo.KnowledgeBaseEntries', N'CreatedByUserId') IS NULL
    ALTER TABLE dbo.KnowledgeBaseEntries ADD CreatedByUserId UNIQUEIDENTIFIER NULL;

IF COL_LENGTH(N'dbo.KnowledgeBaseEntries', N'Reason') IS NULL
    ALTER TABLE dbo.KnowledgeBaseEntries ADD Reason NVARCHAR(1000) NULL;

IF COL_LENGTH(N'dbo.KnowledgeBaseEntries', N'ConversationId') IS NULL
    ALTER TABLE dbo.KnowledgeBaseEntries ADD ConversationId UNIQUEIDENTIFIER NULL;

-- Yeni kolonlar aynı batch'te derlenemediği için dinamik SQL
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_KnowledgeBaseEntries_MemoryScope')
    EXEC (N'ALTER TABLE dbo.KnowledgeBaseEntries ADD CONSTRAINT CK_KnowledgeBaseEntries_MemoryScope
                CHECK (MemoryScope IS NULL
                    OR (MemoryScope = N''company'' AND OwnerUserId IS NULL AND CompanyId IS NOT NULL)
                    OR (MemoryScope = N''personal'' AND OwnerUserId IS NOT NULL AND CompanyId IS NOT NULL));');

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.KnowledgeBaseEntries') AND name = N'IX_KnowledgeBaseEntries_Memory')
    EXEC (N'CREATE INDEX IX_KnowledgeBaseEntries_Memory
                ON dbo.KnowledgeBaseEntries (AppCode, CompanyId, MemoryScope, OwnerUserId)
                WHERE MemoryScope IS NOT NULL;');
