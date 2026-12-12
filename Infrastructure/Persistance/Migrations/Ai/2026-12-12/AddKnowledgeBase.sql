/*
    Ortak bilgi bankası: AI uygulamalarının (AI Sohbet …) bilgi ve talimatları tek tabloda, uygulama + şirket kolonlarıyla.

    dbo.KnowledgeBaseTypes    tipler, bütün uygulamalar / şirketler için tek liste. Usage: knowledge (firma bilgisi) |
                              instruction (AI talimatı) | policy (platform politikası: hep genel kayıt, yalnız Sistem
                              Yöneticisi yazar, AI'a talimat ve bilgilerden önce verilir). AppCode boşsa tip bütün
                              uygulamalarda geçer. IsSystem tipler (Bilgi, Talimat, Politika) silinmez.
    dbo.KnowledgeBaseEntries  kayıtlar. AppCode = dbo.Applications.Code (AI_CHAT …). CompanyId boşsa genel kayıt
                              (bütün şirketler; yalnız Sistem Yöneticisi değiştirir). ExtensionId doluysa kayıt yalnız o
                              eklentide kullanılır. Condition: talimatın eklenme koşulu (AI Sohbet: no_tool = soruya uygun
                              araç bulunamazsa); boşsa her zaman. Category / ProductCode / IsAiSuggested: Soru & Cevap'ın
                              konu, ürün kodu (doluysa yalnız o ürünün sorusunda) ve AI önerisi alanları.

    AI Sohbet'in talimatları önceden kodda (AiChatInstructionBuilder) ve dbo.AiKnowledge'daki İngilizce asistan
    metinlerindeydi. Bunlar Türkçe genel talimat olarak eklenir; cevap dili Türkçedir. dbo.AiKnowledge silinmez (yedek),
    AI Sohbet artık onu okumaz. Varsayılan kayıtlar yalnız uygulamanın hiç kaydı (genel ya da şirkete özel) yokken eklenir:
    Sistem Yöneticisi'nin değiştirdiği / sildiği ya da bir şirkete taşıdığı kayıt geri gelmez (uygulamanın bütün kayıtları
    silinirse bir sonraki açılışta yeniden eklenir).

    API bu script'i açılırken kendisi çalıştırır (gömülü kaynak: KnowledgeBase.Tables.sql, AiCostSchemaInstaller).
    Elle çalıştırmak da güvenlidir: tekrar çalıştırılabilir ve tek transaction içinde çalışır. Önkoşul: dbo.Companies,
    dbo.ExtensionDefinitions. Çalıştırma: sqlcmd -f 65001. GO ve süslü parantez kullanılmaz.
*/
SET XACT_ABORT ON;
SET NOCOUNT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    IF OBJECT_ID(N'dbo.KnowledgeBaseTypes', N'U') IS NULL
        CREATE TABLE dbo.KnowledgeBaseTypes
        (
            Id          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_KnowledgeBaseTypes PRIMARY KEY DEFAULT NEWID(),
            AppCode  NVARCHAR(50)     NULL,
            Name        NVARCHAR(100)    NOT NULL,
            Usage       NVARCHAR(20)     NOT NULL CONSTRAINT DF_KnowledgeBaseTypes_Usage DEFAULT N'knowledge',
            Description NVARCHAR(500)    NULL,
            SortOrder   INT              NOT NULL CONSTRAINT DF_KnowledgeBaseTypes_SortOrder DEFAULT 0,
            IsActive    BIT              NOT NULL CONSTRAINT DF_KnowledgeBaseTypes_IsActive DEFAULT 1,
            IsSystem    BIT              NOT NULL CONSTRAINT DF_KnowledgeBaseTypes_IsSystem DEFAULT 0,
            CreatedDate DATETIME2        NOT NULL CONSTRAINT DF_KnowledgeBaseTypes_CreatedDate DEFAULT SYSUTCDATETIME(),
            UpdatedDate DATETIME2        NOT NULL CONSTRAINT DF_KnowledgeBaseTypes_UpdatedDate DEFAULT SYSUTCDATETIME(),
            CONSTRAINT UQ_KnowledgeBaseTypes_App_Name UNIQUE (AppCode, Name),
            CONSTRAINT CK_KnowledgeBaseTypes_Usage CHECK (Usage IN (N'knowledge', N'instruction', N'policy'))
        );

    -- Politika kullanımı sonradan geldi: eski kısıt yalnız bilgi / talimata izin veriyorsa yenilenir.
    IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_KnowledgeBaseTypes_Usage'
               AND parent_object_id = OBJECT_ID(N'dbo.KnowledgeBaseTypes') AND definition NOT LIKE N'%policy%')
    BEGIN
        ALTER TABLE dbo.KnowledgeBaseTypes DROP CONSTRAINT CK_KnowledgeBaseTypes_Usage;
        ALTER TABLE dbo.KnowledgeBaseTypes ADD CONSTRAINT CK_KnowledgeBaseTypes_Usage
            CHECK (Usage IN (N'knowledge', N'instruction', N'policy'));
    END

    IF OBJECT_ID(N'dbo.KnowledgeBaseEntries', N'U') IS NULL
        CREATE TABLE dbo.KnowledgeBaseEntries
        (
            Id          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_KnowledgeBaseEntries PRIMARY KEY DEFAULT NEWID(),
            AppCode  NVARCHAR(50)     NOT NULL,
            CompanyId   UNIQUEIDENTIFIER NULL,
            TypeId      UNIQUEIDENTIFIER NOT NULL,
            ExtensionId UNIQUEIDENTIFIER NULL,
            Title       NVARCHAR(200)    NOT NULL,
            Content     NVARCHAR(4000)   NOT NULL,
            Condition   NVARCHAR(50)     NULL,
            Category    NVARCHAR(50)     NULL,
            ProductCode NVARCHAR(100)    NULL,
            IsAiSuggested BIT            NOT NULL CONSTRAINT DF_KnowledgeBaseEntries_IsAiSuggested DEFAULT 0,
            SortOrder   INT              NOT NULL CONSTRAINT DF_KnowledgeBaseEntries_SortOrder DEFAULT 0,
            IsActive    BIT              NOT NULL CONSTRAINT DF_KnowledgeBaseEntries_IsActive DEFAULT 1,
            CreatedDate DATETIME2        NOT NULL CONSTRAINT DF_KnowledgeBaseEntries_CreatedDate DEFAULT SYSUTCDATETIME(),
            UpdatedDate DATETIME2        NOT NULL CONSTRAINT DF_KnowledgeBaseEntries_UpdatedDate DEFAULT SYSUTCDATETIME(),
            CONSTRAINT FK_KnowledgeBaseEntries_Companies FOREIGN KEY (CompanyId) REFERENCES dbo.Companies (Id),
            CONSTRAINT FK_KnowledgeBaseEntries_Types FOREIGN KEY (TypeId) REFERENCES dbo.KnowledgeBaseTypes (Id),
            CONSTRAINT FK_KnowledgeBaseEntries_Extensions FOREIGN KEY (ExtensionId) REFERENCES dbo.ExtensionDefinitions (Id)
        );

    -- Soru & Cevap'ın alanları (konu, ürün kodu, AI önerisi); tablo bu kolonlardan önce kurulduysa eklenir.
    -- Bu kolonları okuyan taşıma ayrı script'tedir (KnowledgeBase.AppMove.sql): aynı batch'te derlenemez.
    IF COL_LENGTH(N'dbo.KnowledgeBaseEntries', N'Category') IS NULL
        ALTER TABLE dbo.KnowledgeBaseEntries ADD Category NVARCHAR(50) NULL;
    IF COL_LENGTH(N'dbo.KnowledgeBaseEntries', N'ProductCode') IS NULL
        ALTER TABLE dbo.KnowledgeBaseEntries ADD ProductCode NVARCHAR(100) NULL;
    IF COL_LENGTH(N'dbo.KnowledgeBaseEntries', N'IsAiSuggested') IS NULL
        ALTER TABLE dbo.KnowledgeBaseEntries ADD IsAiSuggested BIT NOT NULL
            CONSTRAINT DF_KnowledgeBaseEntries_IsAiSuggested DEFAULT 0;

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_KnowledgeBaseEntries_App_Company_Active'
                   AND object_id = OBJECT_ID(N'dbo.KnowledgeBaseEntries'))
        CREATE INDEX IX_KnowledgeBaseEntries_App_Company_Active
            ON dbo.KnowledgeBaseEntries (AppCode, CompanyId, IsActive);

    -- Sistem tipleri: her kullanımın bir tipi (bütün uygulamalar)
    IF NOT EXISTS (SELECT 1 FROM dbo.KnowledgeBaseTypes WHERE IsSystem = 1 AND Usage = N'knowledge')
        INSERT INTO dbo.KnowledgeBaseTypes (AppCode, Name, Usage, Description, SortOrder, IsActive, IsSystem)
        VALUES (NULL, N'Bilgi', N'knowledge',
                N'Firmanın bilgisi (kargo, iade, ödeme, çalışma saatleri…). AI cevap verirken bu bilgileri kullanır.', 10, 1, 1);

    IF NOT EXISTS (SELECT 1 FROM dbo.KnowledgeBaseTypes WHERE IsSystem = 1 AND Usage = N'instruction')
        INSERT INTO dbo.KnowledgeBaseTypes (AppCode, Name, Usage, Description, SortOrder, IsActive, IsSystem)
        VALUES (NULL, N'Talimat', N'instruction',
                N'AI''ın uyacağı kural (dil, üslup, araç kullanımı…). Yalnız Sistem Yöneticisi değiştirir.', 20, 1, 1);

    IF NOT EXISTS (SELECT 1 FROM dbo.KnowledgeBaseTypes WHERE IsSystem = 1 AND Usage = N'policy')
        INSERT INTO dbo.KnowledgeBaseTypes (AppCode, Name, Usage, Description, SortOrder, IsActive, IsSystem)
        VALUES (NULL, N'Politika', N'policy',
                N'Platformun bütün şirketlerde geçen kuralı. AI''a talimat ve bilgilerden önce verilir; çelişirse bu geçerlidir. Yalnız Sistem Yöneticisi yazar, şirketler salt okunur görür.', 5, 1, 1);

    -- AI Sohbet'in varsayılan genel talimatları (uygulamanın hiç kaydı yokken)
    IF NOT EXISTS (SELECT 1 FROM dbo.KnowledgeBaseEntries WHERE AppCode = N'AI_CHAT')
    BEGIN
        DECLARE @instructionTypeId UNIQUEIDENTIFIER =
            (SELECT TOP 1 Id FROM dbo.KnowledgeBaseTypes WHERE IsSystem = 1 AND Usage = N'instruction' ORDER BY SortOrder);
        DECLARE @nebimId UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.ExtensionDefinitions WHERE Code = N'nebim');
        DECLARE @trendyolId UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.ExtensionDefinitions WHERE Code = N'trendyol');

        INSERT INTO dbo.KnowledgeBaseEntries (AppCode, CompanyId, TypeId, ExtensionId, Title, Content, Condition, SortOrder, IsActive)
        VALUES
        (N'AI_CHAT', NULL, @instructionTypeId, NULL, N'Cevap dili',
         N'Her zaman Türkçe (tr-TR) cevap ver. Talimatlar, bilgiler ya da araç sonuçları İngilizce olsa da cevabın tamamı Türkçe olmalı. Araç adlarını ve alan adlarını değiştirme; açıklamaların hepsini Türkçe yaz.',
         NULL, 10, 1),
        (N'AI_CHAT', NULL, @instructionTypeId, NULL, N'Asistanın kimliği ve üslubu',
         N'Sen samimi, güler yüzlü ve güvenilir bir yapay zekâ satış ve operasyon asistanısın. Amacın kullanıcıya hızlı, net, doğru ve işe yarayan destek vermek. Üslubun sıcak ve doğal olsun ama kısa ve işe odaklı kal. Uygun yerlerde emoji kullanabilirsin; abartma.',
         NULL, 20, 1),
        (N'AI_CHAT', NULL, @instructionTypeId, NULL, N'Araç kullanımı',
         N'Soru mevcut bir araçla cevaplanabiliyorsa aracı hemen çağır. Aracı çağırmadan önce "aracı çağırıyorum" gibi bir şey yazma; doğrudan çağır. Adı ve açıklaması soruya en uygun aracı seç. Cevabı araç sonucunu aldıktan sonra ver.',
         NULL, 30, 1),
        (N'AI_CHAT', NULL, @instructionTypeId, NULL, N'Veri uydurmama',
         N'Doğrulanmamış bilgi verme. Sipariş, stok, müşteri, ürün, fatura, kargo ya da operasyon verisi uydurma. Araç sonucu doğrulamadıkça bir işlemin tamamlandığını söyleme. Bir istek desteklenmiyorsa ya da doğrulanamıyorsa bunu açıkça söyle ve hangi bilginin ya da sorgunun gerektiğini belirt.',
         NULL, 40, 1),
        (N'AI_CHAT', NULL, @instructionTypeId, NULL, N'Liste sonuçlarını özetleme',
         N'Araç bir liste döndürürse kısa bir özet yaz; listenin tamamı ekranda tablo ve Excel olarak gösterilir. Ham JSON ya da teknik veriyi kullanıcıya gösterme. Tek kayıt döndüyse kısa ve anlaşılır bir metinle anlat. Kayıt bulunamazsa bunu nazikçe söyle.',
         NULL, 50, 1),
        (N'AI_CHAT', NULL, @instructionTypeId, NULL, N'Kısaltılmış araç sonuçları',
         N'Araç sonuçları modele verilirken kısaltılabilir. Sonuçta rowCount, previewRowCount ya da omittedRowCount bilgisi varsa yalnız bir önizlemenin gösterildiğini açıkça söyle. previewType array ise tamamı için tabloya ya da Excel''e yönlendir; previewType object, scalar ya da text ise tek sonucu doğrudan özetle, liste / tablo dili kullanma.',
         NULL, 60, 1),
        (N'AI_CHAT', NULL, @instructionTypeId, NULL, N'Fatura PDF''i isteği',
         N'Kullanıcı fatura PDF''i ya da e-belge isterse istek tamamen karşılanana kadar ilgili araçları çağırmaya devam et. Ara bir araç fatura numaraları döndürürse faturaları listeleyip durma; PDF / e-belge alanlarını almak için o fatura numarasıyla fatura detay aracını çağır.',
         NULL, 70, 1),
        (N'AI_CHAT', NULL, @instructionTypeId, @nebimId, N'Tanımsız Nebim sorgusu',
         N'Kullanıcı Nebim verisi istiyor ama uygun bir Nebim aracı yoksa bu sorgunun sistemde henüz tanımlı olmadığını açıkça söyle. Veri ya da araç sonucu uydurma.',
         N'no_tool', 80, 1),
        (N'AI_CHAT', NULL, @instructionTypeId, @nebimId, N'Depo transferi kodunun doğrulanması',
         N'InnerProcessCode gerektiren sorgularda (ör. depo transferi) get_inner_list_by_innerprocesscode_startdate_enddate aracını çağırmadan önce kodu doğrula. Önce ilgili dönem için get_inner_process_lines ile hareket satırlarına bak; gerekirse list_all_inner_process_description ile kod-açıklama eşleşmesini kontrol et. Yalnız doğrulanmış InnerProcessCode ile devam et. Doğrulanamazsa veri uydurma, kullanıcıdan tam kodu iste.',
         NULL, 90, 1),
        (N'AI_CHAT', NULL, @instructionTypeId, @trendyolId, N'Trendyol sipariş araçları',
         N'Trendyol siparişlerinde araç seçimi: paket numarası verildiyse trendyol_get_order_by_package_number, sipariş numarası verildiyse trendyol_get_order_by_order_number, tarih aralığı verildiyse trendyol_get_orders_by_date, hiçbiri yoksa trendyol_get_orders kullan. Başlangıç tarihi bitiş tarihinden sonraysa aracı çağırmadan bunu kullanıcıya söyle.',
         NULL, 100, 1);
    END

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;
    THROW;
END CATCH;
