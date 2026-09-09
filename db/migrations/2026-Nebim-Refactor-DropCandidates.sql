-- =====================================================================================
-- AıMessage → Nebim Chatbot Dönüşümü
-- Sprint 3: E-Ticaret / Sosyal Medya / Pazaryeri tablolarını KALDIRMAK için aday DROP script'i
--
-- UYARI:
-- 1) Önce tam DB yedeği alın.
-- 2) Staging'de test edin.
-- 3) Bu script ÖNCE hedef tablolara gelen tüm FK constraint'leri dinamik olarak drop eder,
--    SONRA tabloları kaldırır. Böylece "referenced by FK" hatası oluşmaz.
--    Ancak: korunan tablolardaki ilgili FK kolonları hâlâ dolu kalır — kod tarafında
--    (Entity + DbContext) navigation/property temizliği ayrıca yapılmalıdır.
-- 4) Bu adımlar EF Core Migration ile de yapılabilir; bu script yalnızca alternatif/inceleme amaçlıdır.
--
-- KORUNAN TABLOLAR (kullanıcı isteği ile):
--   * AwsS3Settings, CloudinarySettings
--   * Teams, TeamUsers, TeamSettings, TeamInvitations
--   * Shortcuts, ShortcutTypes
--   * ConversationSegments, Segments
--   * ConversationTags, Tags
--   * ConversationListDescriptions, ConversationLists
-- =====================================================================================

SET XACT_ABORT ON;
SET NOCOUNT ON;
BEGIN TRANSACTION;

-- ---------------------------------------------------------------------------
-- 0) Hedef tablo listesi (drop edilecekler)
-- ---------------------------------------------------------------------------
DECLARE @TargetTables TABLE (Name sysname PRIMARY KEY);

INSERT INTO @TargetTables (Name) VALUES
    -- Integration
    ('IntegrationCustomers'),
    ('IntegrationProperties'),
    ('IntegrationUsers'),
    ('IntegrationConnections'),
    ('IntegrationConnectionTypes'),
    ('Integrations'),
    ('IntegrationTypes'),
    -- Ürün / Katalog / Vector
    ('ProductEmbeddings'),
    ('Products'),
    ('FeedSyncJobs'),
    ('QdrantCollections'),
    ('QdrantSettings'),
    ('ItemPrices'),
    ('ItemPriceTypes'),
    ('ItemDescriptions'),
    ('Items'),
    -- Müşteri
    ('CustomerContacts'),
    ('CustomerAddresses'),
    ('CustomerDescriptions'),
    ('Customers'),
    ('CustomerTypes'),
    ('ContactTypes'),
    ('AddressTypes'),
    -- Sipariş
    ('OrderPayments'),
    ('OrderItems'),
    ('Orders'),
    ('OrderStatuses'),
    ('PaymentStatuses'),
    ('PaymentTypes'),
    ('InvoiceTypes'),
    -- Coğrafya
    ('Neighbourhoods'),
    ('Districts'),
    ('Cities'),
    ('Countries'),
    ('TaxOffices'),
    -- Ticket sistemi
    ('UserRequestMessages'),
    ('UserRequests'),
    ('RequestCategories'),
    ('RequestPriorities'),
    ('RequestStatuses');
    -- Sosyal medya bridge tabloları hâlâ hariç (Conversation.UserIntegrationUserSocialMediaAccountId
    -- NOT NULL FK'sı Conversation refactor'ünden sonra eklenmeli):
    --   UserIntegrationUserSocialMediaAccounts, UserSocialMediaAccountProperties,
    --   UserSocialMediaAccounts, SocialMediaAccounts

-- ---------------------------------------------------------------------------
-- 1) Hedef tablolara GELEN (referenced) FK'leri drop et
--    Kaynak tablo hedef listede olmasa bile (örn. AiKnowledge → IntegrationUsers)
--    constraint drop edilir; sadece FK kalkar, kaynak tablo etkilenmez.
-- ---------------------------------------------------------------------------
DECLARE @sql nvarchar(max);

SELECT @sql = STRING_AGG(
    CAST(
        N'ALTER TABLE ' + QUOTENAME(SCHEMA_NAME(fk_tbl.schema_id)) + N'.' + QUOTENAME(fk_tbl.name) +
        N' DROP CONSTRAINT ' + QUOTENAME(fk.name) + N';'
        AS nvarchar(max)),
    CHAR(13))
FROM sys.foreign_keys fk
INNER JOIN sys.tables fk_tbl  ON fk_tbl.object_id  = fk.parent_object_id
INNER JOIN sys.tables ref_tbl ON ref_tbl.object_id = fk.referenced_object_id
INNER JOIN @TargetTables t    ON t.Name = ref_tbl.name;

IF @sql IS NOT NULL AND LEN(@sql) > 0
BEGIN
    PRINT N'--- Referenced FK drops ---';
    EXEC sys.sp_executesql @sql;
END

-- ---------------------------------------------------------------------------
-- 2) Hedef tabloların KENDİ üzerlerindeki (giden) FK'leri drop et
-- ---------------------------------------------------------------------------
SET @sql = NULL;

SELECT @sql = STRING_AGG(
    CAST(
        N'ALTER TABLE ' + QUOTENAME(SCHEMA_NAME(fk_tbl.schema_id)) + N'.' + QUOTENAME(fk_tbl.name) +
        N' DROP CONSTRAINT ' + QUOTENAME(fk.name) + N';'
        AS nvarchar(max)),
    CHAR(13))
FROM sys.foreign_keys fk
INNER JOIN sys.tables fk_tbl ON fk_tbl.object_id = fk.parent_object_id
INNER JOIN @TargetTables t   ON t.Name = fk_tbl.name;

IF @sql IS NOT NULL AND LEN(@sql) > 0
BEGIN
    PRINT N'--- Outbound FK drops ---';
    EXEC sys.sp_executesql @sql;
END

-- ---------------------------------------------------------------------------
-- 3) Artık FK yok — tabloları drop et
-- ---------------------------------------------------------------------------
DECLARE @drop nvarchar(max);

SELECT @drop = STRING_AGG(
    CAST(N'DROP TABLE IF EXISTS ' + QUOTENAME(SCHEMA_NAME(st.schema_id)) + N'.' + QUOTENAME(st.name) + N';' AS nvarchar(max)),
    CHAR(13))
FROM @TargetTables t
INNER JOIN sys.tables st ON st.name = t.Name;  -- sadece gerçekten var olanlar

IF @drop IS NOT NULL AND LEN(@drop) > 0
BEGIN
    PRINT N'--- Table drops ---';
    EXEC sys.sp_executesql @drop;
END

-- ---------------------------------------------------------------------------
-- 4) Doğrulama: kalan hedef tabloları raporla (hâlâ varsa)
-- ---------------------------------------------------------------------------
IF EXISTS (SELECT 1 FROM @TargetTables t INNER JOIN sys.tables st ON st.name = t.Name)
BEGIN
    PRINT N'--- UYARI: hâlâ mevcut hedef tablolar ---';
    SELECT t.Name AS StillExists
    FROM @TargetTables t
    INNER JOIN sys.tables st ON st.name = t.Name;
END
ELSE
BEGIN
    PRINT N'--- OK: tüm hedef tablolar başarıyla kaldırıldı ---';
END

-- ---------------------------------------------------------------------------
-- KORUNANLAR (drop EDİLMİYOR)
-- ---------------------------------------------------------------------------
-- AwsS3Settings, CloudinarySettings
-- Teams, TeamUsers, TeamSettings, TeamInvitations
-- Shortcuts, ShortcutTypes
-- ConversationSegments, Segments
-- ConversationTags, Tags
-- ConversationListDescriptions, ConversationLists
-- Notifications, NotificationTypes, NotificationUsers
-- MailSettings, NetGsmSettings
-- Menus, RoleMenus
-- AppLogs, UserInvoices

COMMIT TRANSACTION;
-- ROLLBACK TRANSACTION; -- test için

-- =====================================================================================
-- SONRAKI ADIM: Korunan tablolarda kalan "yetim" kolonlar (örn. AiKnowledge.IntegrationUserId,
-- Prompt.IntegrationId, Conversation.CustomerId vb.) EF Core migration ile nullable yapılmalı
-- veya kaldırılmalı. Kod tarafında ilgili Entity property'leri temizlenmeli.
-- =====================================================================================
