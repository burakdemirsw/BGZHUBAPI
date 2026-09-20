using System;
using System.Collections.Generic;

namespace Wms.Application.DTOs.Setting
{
    /// <summary>Ayar kategorisi ve altındaki tanımlar (admin ekranı bu yapıyı çizer).</summary>
    public sealed record WmsSettingCategoryResponse(
        string CategoryCode,
        string? ModuleCode,
        string CategoryDescription,
        int SortOrder,
        List<WmsSettingResponse> Settings);

    /// <summary>
    /// Bir ayarın tanımı ve şirketteki değeri. <see cref="Value"/> şirket satırı varsa onun değeri,
    /// yoksa tanımdaki <see cref="DefaultValue"/>'dur; <see cref="IsOverridden"/> hangisi olduğunu söyler.
    /// </summary>
    public sealed record WmsSettingResponse(
        string SettingKey,
        string CategoryCode,
        string DisplayName,
        string? Description,
        string DataType,
        string InputType,
        bool IsRequired,
        string? DefaultValue,
        string? Value,
        bool IsOverridden,
        decimal? MinValue,
        decimal? MaxValue,
        string? ValidationRegex,
        int SortOrder,
        List<WmsSettingOptionResponse> Options);

    public sealed record WmsSettingOptionResponse(string OptionValue, string OptionLabel, int SortOrder);

    /// <summary>Şirket değerini yazar; Value boş gelirse şirket satırı silinir ve varsayılana dönülür.</summary>
    public sealed record UpsertWmsCompanySettingRequest(Guid CompanyId, string SettingKey, string? Value);
}
