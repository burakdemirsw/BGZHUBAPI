using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Ai.Application.DTOs.AiModelSetting;

namespace Ai.Application.Services
{
    /// <summary>
    /// Model bazlı ayar tanımları (AiModelSettingDefinitions) ve değerleri (AiModelSettings).
    /// </summary>
    public interface IAiModelSettingService
    {
        /// <summary>
        /// Modelin ayar tanımlarını SortOrder sırasıyla döner.
        /// </summary>
        Task<List<AiModelSettingDefinitionResponse>> GetDefinitionsAsync(Guid aiModelId);

        /// <summary>
        /// Modele yeni ayar tanımı ekler; Key model içinde tekil olmalıdır.
        /// </summary>
        Task<AiModelSettingDefinitionResponse> CreateDefinitionAsync(CreateAiModelSettingDefinitionRequest request);

        /// <summary>
        /// Ayar tanımını günceller.
        /// </summary>
        Task UpdateDefinitionAsync(Guid id, UpdateAiModelSettingDefinitionRequest request);

        /// <summary>
        /// Ayar tanımını ve ona bağlı değerleri siler.
        /// </summary>
        Task DeleteDefinitionAsync(Guid id);

        /// <summary>
        /// Modelin ayar değerlerini tanım sırasıyla döner.
        /// </summary>
        Task<List<AiModelSettingResponse>> GetByModelIdAsync(Guid aiModelId);

        /// <summary>
        /// Ayar değerini id ile döner.
        /// </summary>
        Task<AiModelSettingResponse> GetByIdAsync(Guid id);

        /// <summary>
        /// Modele ayar değeri ekler; tanım aynı modele ait olmalı ve her tanım için tek değer olabilir.
        /// </summary>
        Task<AiModelSettingResponse> CreateAsync(CreateAiModelSettingRequest request);

        /// <summary>
        /// Ayar değerini günceller.
        /// </summary>
        Task UpdateAsync(Guid id, UpdateAiModelSettingRequest request);

        /// <summary>
        /// Ayar değerini siler.
        /// </summary>
        Task DeleteAsync(Guid id);
    }
}
