using System;
using System.Collections.Generic;

namespace Extension.Persistance.Concretes.Services.Marketplace;

/// <summary>
/// İdefix AI tool adları; servis istek loglarını, router ise tool tanımlarını aynı adlarla yazar.
/// </summary>
internal static class IdefixToolNames
{
    public const string ProviderCode = "idefix";

    public const string GetProducts = "idefix_get_products";
    public const string UploadInventory = "idefix_update_price_and_inventory";
    public const string GetInventoryResult = "idefix_get_inventory_result";
    public const string GetOrders = "idefix_get_orders";
    public const string SendInvoiceLink = "idefix_send_invoice_link";
    public const string GetClaims = "idefix_get_claims";
    public const string GetCustomerQuestions = "idefix_get_customer_questions";
    public const string GetCustomerQuestion = "idefix_get_customer_question";
    public const string AnswerCustomerQuestion = "idefix_answer_customer_question";
    public const string GetOrderQuestions = "idefix_get_order_questions";
    public const string GetOrderQuestion = "idefix_get_order_question";
    public const string AnswerOrderQuestion = "idefix_answer_order_question";

    private static readonly HashSet<string> All = new(StringComparer.OrdinalIgnoreCase)
    {
        GetProducts,
        UploadInventory,
        GetInventoryResult,
        GetOrders,
        SendInvoiceLink,
        GetClaims,
        GetCustomerQuestions,
        GetCustomerQuestion,
        AnswerCustomerQuestion,
        GetOrderQuestions,
        GetOrderQuestion,
        AnswerOrderQuestion
    };

    public static bool Contains(string toolName) => All.Contains(toolName);
}
