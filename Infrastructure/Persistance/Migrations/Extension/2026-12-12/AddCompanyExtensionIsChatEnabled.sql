/*
    AI Sohbet: eklentinin sohbette kullanılıp kullanılmayacağı.

    dbo.CompanyExtensions
        IsChatEnabled   1: açık eklenti sohbette görünür ve AI ondan bilgi alır; 0: eklenti şirkette açık kalır (sipariş,
                        ürün vb. ekranlar kullanır) ama sohbette görünmez, etiketle yazılsa da kullanılmaz.

    Var olan kayıtlar 1 ile dolar; bugünkü davranış değişmez. Tekrar çalıştırılabilir.
*/
IF COL_LENGTH('dbo.CompanyExtensions', 'IsChatEnabled') IS NULL
BEGIN
    ALTER TABLE dbo.CompanyExtensions
        ADD IsChatEnabled bit NOT NULL
            CONSTRAINT DF_CompanyExtensions_IsChatEnabled DEFAULT (1);
END
GO
