#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using Application.DTOs.DatabaseSchema;

namespace Persistance.Concretes.Services
{
    /// <summary>
    /// Hangi tablonun hangi uygulamaya ait olduğu. Tablo, adının başıyla eşleşen en uzun ön ekin grubuna girer
    /// (WmsReturnClaims → "WmsReturn" → Sipariş Takip, WmsSyncStates → "Wms" → WMS · Ayar); eşleşmeyen tablo "Diğer"de görünür.
    /// Yeni uygulama eklenince buraya bir satır eklenir.
    /// </summary>
    internal static class DatabaseSchemaGroups
    {
        private const string OtherCode = "OTHER";
        private const string BackupCode = "BACKUP";

        // Migration'ların değiştirmeden önce aldığı kopyalar: RoleUsers_Bak_20261212
        private const string BackupMarker = "_Bak_";

        private sealed record Definition(string Code, string Title, bool IsApp, params string[] Prefixes);

        // Sıra ekrandaki sıradır; uygulama kodları client'taki APP_DEFINITIONS ile aynıdır
        private static readonly Definition[] Definitions =
        {
            new("AI_CHAT", "AI Sohbet", true,
                "Conversation", "Message", "Segment", "Tags", "Shortcut", "Nebim", "AiChat", "AiMessage", "AiToolGap",
                "ExtensionChatFeature"),
            new("MARKETPLACE_QUESTIONS", "Soru & Cevap Merkezi", true, "MarketplaceQuestion"),
            new("ORDER_TRACKING", "Sipariş Takip & İade", true,
                "OrderTracking", "VerificationCode", "CargoShipment", "CargoLog", "WmsOrderTracking", "WmsReturn",
                "WmsAfterReturnClaim", "WmsBeforeReturnClaim", "WmsBeforeClaim"),
            new("ORDER_SMS", "E-Ticaret SMS", true, "OrderSms"),
            new("SMART_ALERTS", "Otomasyonlar", true, "SmartAlert"),
            new("CART_REMINDER", "Sepet Hatırlatma", true, "CartReminder"),
            new("STOREFRONT_ASSISTANT", "Web Sitesi AI Asistanı", true, "Storefront"),
            // WMS 100'den çok tablodur; tek diyagramda okunmadığı için konularına bölünür
            new("WMS_ITEM", "WMS · Ürün", true, "WmsItem", "WmsBasePrice", "WmsBatch", "WmsColor", "WmsLabel"),
            new("WMS_CUSTOMER", "WMS · Cari & Adres", true,
                "WmsCurrAcc", "WmsCommunicationType", "WmsCountry", "WmsState", "WmsCity", "WmsDistrict", "WmsQuarter", "WmsTaxOffice"),
            new("WMS_ORDER", "WMS · Sipariş", true,
                "WmsOrder", "WmsClaim", "WmsPaymentMethod", "WmsShipmentMethod", "WmsDeliveryCompany"),
            new("WMS_INVOICE", "WMS · Fatura & Para Birimi", true, "WmsInvoice", "WmsCurrency"),
            new("WMS_WAREHOUSE", "WMS · Depo & Stok", true,
                "WmsWarehouse", "WmsShel", "WmsStock", "WmsStore", "WmsOffice", "WmsInner", "WmsPick", "WmsPivot"),
            new("WMS", "WMS · Ayar & Günlük", true, "Wms"),
            new("ACCOUNT", "Şirket, Kullanıcı & Yetki", false,
                "Compan", "User", "TeamUser", "Role", "Menu", "Application", "RegisterInvitation"),
            new("EXTENSION", "Eklentiler", false, "Extension", "CompanyExtension"),
            new("AI", "AI Altyapısı", false, "Ai", "KnowledgeBase"),
            new("NOTIFICATION", "Bildirimler", false, "Notification", "Push", "CompanyPushNotification"),
            new("SUBSCRIPTION", "Abonelik", false, "Plan", "Subscription", "PayTr"),
            new("SYSTEM", "Sistem & Ayarlar", false,
                "AppLog", "BackgroundJob", "Deploy", "BlockedIp", "ReleaseNote", "ExchangeRate", "Mail",
                "Cloudinary", "AwsS3", "FeedSyncJob", "CannedAnswer", "Cities", "Countries", "Districts", "Neighbourhoods",
                "AddressDistrict", "AddressQuarter"),
            new(OtherCode, "Diğer", false),
            new(BackupCode, "Yedek Tablolar", false)
        };

        private static readonly (string Prefix, string Code)[] Rules = Definitions
            .SelectMany(definition => definition.Prefixes.Select(prefix => (Prefix: prefix, definition.Code)))
            .OrderByDescending(rule => rule.Prefix.Length)
            .ToArray();

        /// <summary>Tablonun grup kodu; tableName şema adı olmadan verilir.</summary>
        public static string Resolve(string tableName)
        {
            if (tableName.Contains(BackupMarker, StringComparison.OrdinalIgnoreCase))
                return BackupCode;

            foreach ((string prefix, string code) in Rules)
            {
                if (tableName.StartsWith(prefix, StringComparison.Ordinal))
                    return code;
            }

            return OtherCode;
        }

        /// <summary>Verilen kodlardan en az bir tablosu olan gruplar, ekrandaki sırayla.</summary>
        public static List<DatabaseSchemaGroupResponse> ToResponses(IReadOnlySet<string> usedCodes) => Definitions
            .Where(definition => usedCodes.Contains(definition.Code))
            .Select(definition => new DatabaseSchemaGroupResponse(definition.Code, definition.Title, definition.IsApp))
            .ToList();
    }
}
