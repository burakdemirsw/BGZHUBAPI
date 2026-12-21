 using System;
using System.Collections.Generic;
using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// Şirket bilgileri
    /// </summary>
    public class Company : BaseEntity
    {
        public string Name { get; set; } = string.Empty;
        public string? TaxNumber { get; set; }
        public string? TaxOffice { get; set; }
        public string? TradeRegisterNo { get; set; }
        public string? MersisNo { get; set; }
        public string? Phone { get; set; }
        public string? Email { get; set; }
        public string? Website { get; set; }
        public string? LogoUrl { get; set; }

        public string? Country { get; set; }
        public string? City { get; set; }
        public string? District { get; set; }
        public string? Address { get; set; }
        public string? PostalCode { get; set; }

        public bool IsBlocked { get; set; }

        /// <summary>
        /// Şirkete özel giriş akışı (örn. <c>instagram_review</c>: Meta incelemecisi girişte Eklenti Ayarları'na, Instagram
        /// bağlanınca Sohbetler'e gider). Ekranı yoktur, yalnız veritabanından verilir; boşsa giriş her zamanki gibidir.
        /// Kodun anlamı client'tadır (<c>constants/login-flows.ts</c>), girişte <c>AuthResponse.LoginFlow</c> ile gider.
        /// </summary>
        public string? LoginFlowCode { get; set; }

        // Navigation
        // Sohbet ve AI iliskileri Ai.Domain katmaninda yasar; Domain oraya bagimli olamayacagi icin navigation tutulmaz.
        public virtual ICollection<CompanySetting> CompanySettings { get; set; } = [];
        // Extension iliskileri Extension.Domain katmaninda yasar; Domain oraya bagimli olamayacagi icin navigation tutulmaz.
        public virtual ICollection<Shortcut> Shortcuts { get; set; } = [];
    }
}
