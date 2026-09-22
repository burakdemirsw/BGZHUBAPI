namespace Extension.Persistance.Concretes.Services.Marketplace;

/// <summary>
/// n11 AI tool adları; servis istek loglarını, router ise tool tanımlarını aynı adlarla yazar.
/// </summary>
internal static class N11ToolNames
{
    public const string ProviderCode = "n11";

    public const string GetOrders = "n11_get_orders";
    public const string SaveInvoiceLink = "n11_save_invoice_link";
    public const string SaveN11FaturamInvoiceLink = "n11_save_n11faturam_invoice_link";
    public const string GetProducts = "n11_get_products";
    public const string UpdatePriceAndStock = "n11_update_price_and_stock";
    public const string GetTaskDetail = "n11_get_task_detail";
    public const string GetCategories = "n11_get_categories";
    public const string SearchCategories = "n11_search_categories";
    public const string GetCustomerQuestions = "n11_get_customer_questions";
    public const string GetCustomerQuestionDetail = "n11_get_customer_question_detail";
    public const string AnswerCustomerQuestion = "n11_answer_customer_question";
    public const string GetClaims = "n11_get_claims";
    public const string GetClaimDenyReasons = "n11_get_claim_deny_reasons";
    public const string GetClaimPendingReasons = "n11_get_claim_pending_reasons";
    public const string ApproveClaim = "n11_approve_claim";
    public const string DenyClaim = "n11_deny_claim";
    public const string PendClaim = "n11_pend_claim";
}
