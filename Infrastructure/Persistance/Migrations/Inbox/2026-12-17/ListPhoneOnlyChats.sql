/*
    Sohbetler: sitenin sohbetinde adını / telefonunu bırakıp hiç yazmayan ziyaretçiler de listelenir
    (StorefrontChatSession.IsListed). Yeni bırakılanlar kendiliğinden gelir; bu script önceden bırakılanları "değişti" diye
    işaretler, INBOX_SYNC işi ilk turunda (en geç birkaç dakika içinde) ortak listeye alır.

    API'DEN SONRA çalıştırılır: eski API mesajı olmayan oturumu atlar.
    İdempotenttir; tekrar çalıştırılabilir (ortak listeye girmiş oturuma dokunmaz).
    Çalıştırma: sqlcmd -f 65001
*/

UPDATE s
SET s.UpdatedDate = SYSUTCDATETIME()
FROM dbo.StorefrontChatSessions s
WHERE s.LastMessageDate IS NULL
  AND s.VisitorPhone IS NOT NULL
  AND NOT EXISTS (SELECT 1 FROM dbo.InboxConversations c WHERE c.Id = s.Id);
GO
