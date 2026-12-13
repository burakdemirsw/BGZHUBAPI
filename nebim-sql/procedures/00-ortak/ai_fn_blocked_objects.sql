-- Özel sorgularda okunamayacak tablo / view / fonksiyonlar: parola, anahtar, token, kart numarası taşıyan bir kolonu
-- olan nesneler ile kullanıcı / oturum tabloları. Liste kolon adlarından canlı çıkar; yeni tablo kendiliğinden kapsanır.
-- Kullananlar: ai_save_custom_query (kaydı reddeder), ai_describe_tables (göstermez).
CREATE OR ALTER FUNCTION [dbo].[ai_fn_blocked_objects] ()
RETURNS TABLE
AS
RETURN
(
    SELECT o.object_id
    FROM sys.objects AS o
    WHERE o.name LIKE 'ZT%User%'
          OR o.name LIKE 'ZT%Session%'
          OR o.name LIKE 'ZT%Password%'
          OR EXISTS
          (
              SELECT 1
              FROM sys.columns AS c
              WHERE c.object_id = o.object_id
                    AND (
                            c.name COLLATE Latin1_General_CI_AI LIKE '%password%'
                            OR c.name COLLATE Latin1_General_CI_AI LIKE '%pwd%'
                            OR c.name COLLATE Latin1_General_CI_AI LIKE '%sifre%'
                            OR c.name COLLATE Latin1_General_CI_AI LIKE '%secret%'
                            OR c.name COLLATE Latin1_General_CI_AI LIKE '%token%'
                            OR c.name COLLATE Latin1_General_CI_AI LIKE '%api%key%'
                            OR c.name COLLATE Latin1_General_CI_AI LIKE '%creditcardnum%'
                            OR c.name COLLATE Latin1_General_CI_AI LIKE '%connectionstring%'
                        )
          )
);
GO
