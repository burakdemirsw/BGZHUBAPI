-- İç işlem fişleri (sayım, depolar arası transfer, sarf...) tarih aralığına göre. En fazla 7 gün. Sayfalı.
-- @InnerProcessCode: ai_list_all_inner_process_description'dan. Çıkan InnerNumber: ai_get_inner_process_lines
--#tool get_inner_list_by_innerprocesscode_startdate_enddate
--#description Depo iç işlem fişleri (sayım, transfer, giriş / çıkış), tarih aralığına göre. Kodlar: list_all_inner_process_description. Çıkan InnerNumber ile get_inner_process_lines.
--#param InnerProcessCode: İç işlem kodu, örn. WT (transfer), CI (sayım girişi)
--#param StartDate date: Başlangıç tarihi, yyyy-MM-dd
--#param EndDate date: Bitiş tarihi, yyyy-MM-dd
--#returns InnerNumber, OperationDate, OperationTime, Description, WarehouseCode, WarehouseDescription, ToWarehouseCode, ToWarehouseDescription
CREATE OR ALTER PROCEDURE [dbo].[ai_get_inner_list_by_innerprocesscode_startdate_enddate]
    @InnerProcessCode NVARCHAR(255),
    @StartDate NVARCHAR(40),
    @EndDate NVARCHAR(40),
    @Page NVARCHAR(10) = NULL,
    @PageSize NVARCHAR(10) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @From DATE, @To DATE, @Skip INT, @Take INT;
    SELECT @From = StartDate, @To = EndDate FROM dbo.ai_fn_date_range(@StartDate, @EndDate);
    SELECT @Skip = SkipRows, @Take = TakeRows FROM dbo.ai_fn_paging(@Page, @PageSize);

    IF @From IS NULL OR @To IS NULL OR @From > @To OR DATEDIFF(DAY, @From, @To) > 7
    BEGIN
        RAISERROR('Tarih araligi en fazla 7 gun olabilir ve baslangic tarihi bitis tarihinden sonra olamaz.', 16, 1);
        RETURN;
    END;

    SELECT h.InnerNumber,
           h.OperationDate,
           h.OperationTime,
           h.Description,
           h.WarehouseCode,
           WarehouseDescription = w.WarehouseDescription,
           h.ToWarehouseCode,
           ToWarehouseDescription = tw.WarehouseDescription,
           TotalCount = COUNT(*) OVER (),
           TotalPages = CAST(CEILING(COUNT(*) OVER () * 1.0 / @Take) AS INT)
    FROM trInnerHeader AS h WITH (NOLOCK)
        LEFT JOIN cdWarehouseDesc AS w WITH (NOLOCK)
            ON w.WarehouseCode = h.WarehouseCode
               AND w.LangCode = 'TR'
        LEFT JOIN cdWarehouseDesc AS tw WITH (NOLOCK)
            ON tw.WarehouseCode = h.ToWarehouseCode
               AND tw.LangCode = 'TR'
    WHERE h.InnerProcessCode = @InnerProcessCode
          AND h.OperationDate BETWEEN @From AND @To
    ORDER BY h.OperationDate DESC,
             h.OperationTime DESC,
             h.InnerNumber DESC
    OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;
END;
GO
