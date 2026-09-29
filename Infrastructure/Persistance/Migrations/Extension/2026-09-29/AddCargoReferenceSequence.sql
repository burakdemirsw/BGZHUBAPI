/*
    dbo.CargoReferenceNumbers: kargo firmalarına giden referans (entegrasyon) numarası üreteci.

    Firmalar referans numarasının hesap genelinde tekil olmasını ister; belge numarası (1-RC-1)
    biçimi bazı firmalarda kabul edilmediği için gönderiye sürekli artan 10 haneli bir sayı verilir.

    Neden tablo değil SEQUENCE:
      - Numara üretimi atomiktir, satır kilidi beklenmez.
      - Transaction geri alınsa bile numara geri dönmez; firmaya gitmiş bir numara ikinci kez üretilmez.

    Aralık: 1.000.000.000 - 9.999.999.999 (her zaman 10 hane, döngü yok).

    Script tekrar çalıştırılabilir; var olan üretecin sırası korunur.
*/
USE NebimAI;
GO

SET NOCOUNT ON;
GO

IF NOT EXISTS (SELECT 1 FROM sys.sequences WHERE object_id = OBJECT_ID(N'dbo.CargoReferenceNumbers'))
    CREATE SEQUENCE dbo.CargoReferenceNumbers
        AS BIGINT
        START WITH 1000000000
        INCREMENT BY 1
        MINVALUE 1000000000
        MAXVALUE 9999999999
        NO CYCLE
        CACHE 50;
GO
