-- BGZHUB: Nebim Integrator'ı olmayan müşteride SQL Server bağlantısı için kullanıcı. Nebim sorumlusu (sysadmin) bir kez
-- çalıştırır; önce aşağıdaki üç değeri yazar. Tekrar çalıştırılabilir. API bu dosyayı okumaz, müşteriye elden verilir.
--
-- Verilen yetkiler ve nedenleri:
--   okuma (db_datareader)                  : AI Sohbet sorularını Nebim tablolarından cevaplar
--   prosedür / fonksiyon oluşturma         : ai_ ile başlayan okuma prosedürlerini API kendisi kurar ve günceller
--   ai_ prosedürlerini çalıştırma          : dbo şemasında EXECUTE
--   tanım görme, bağımlılık görünümü       : ai_run_query, sorgunun hangi tabloları okuduğunu denetler
-- Tablolara yazma (INSERT / UPDATE / DELETE) yetkisi verilmez.
-- SQL portu yalnız BGZHUB sunucusunun IP adresine açılmalıdır.
USE [NEBIM_VERITABANI];   -- 1) Nebim veritabanının adı
GO

IF SUSER_ID(N'bgzhub') IS NULL   -- 2) kullanıcı adı değişecekse dosyadaki bütün bgzhub'lar değiştirilir
    CREATE LOGIN [bgzhub] WITH PASSWORD = N'BURAYA_GUCLU_BIR_SIFRE_YAZIN', CHECK_POLICY = ON;   -- 3) şifre
IF USER_ID(N'bgzhub') IS NULL
    CREATE USER [bgzhub] FOR LOGIN [bgzhub];
GO

ALTER ROLE [db_datareader] ADD MEMBER [bgzhub];
GRANT CREATE PROCEDURE, CREATE FUNCTION, VIEW DEFINITION TO [bgzhub];
GRANT ALTER, EXECUTE ON SCHEMA::dbo TO [bgzhub];
GRANT SELECT ON sys.sql_expression_dependencies TO [bgzhub];
GO
