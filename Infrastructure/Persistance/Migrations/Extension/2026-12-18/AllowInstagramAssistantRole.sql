-- Sosyal Medya AI Asistanı'nın cevabı InstagramMessages'a RoleCode = 4 (InstagramCodes.MessageRoles.Assistant) ile yazılır.
-- Tablo açılırken kısıt yalnız 1, 2, 3'e izin veriyordu: asistanın kaydı reddediliyor, mesaj Instagram'a gitse de yazışmaya
-- okuma işiyle "Instagram uygulamasından yazıldı" (3) olarak düşüyor, AI de onu temsilci cevabı sayıp konuşmada duruyordu.
-- Tekrar çalıştırılabilir: kısıt 4'ü zaten kabul ediyorsa dokunulmaz.
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;

IF OBJECT_ID(N'dbo.InstagramMessages', N'U') IS NOT NULL
   AND NOT EXISTS (
       SELECT 1 FROM sys.check_constraints
       WHERE parent_object_id = OBJECT_ID(N'dbo.InstagramMessages')
         AND name = N'CK_InstagramMessages_Role'
         AND definition LIKE N'%(4)%')
BEGIN
    IF EXISTS (SELECT 1 FROM sys.check_constraints
               WHERE parent_object_id = OBJECT_ID(N'dbo.InstagramMessages') AND name = N'CK_InstagramMessages_Role')
        ALTER TABLE dbo.InstagramMessages DROP CONSTRAINT CK_InstagramMessages_Role;

    ALTER TABLE dbo.InstagramMessages WITH CHECK
        ADD CONSTRAINT CK_InstagramMessages_Role CHECK (RoleCode IN (1, 2, 3, 4));
END
GO
