using System.Text;
using System.Text.Json;
using BLL.AI;
using BLL.AI.Abstractions;
using BLL.DTOs.Listings;
using DAL.Models;
using DAL.UnitOfWork;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace BLL.ServiceExtension
{
    /// <summary>
    /// Turns a free-text (Arabic or English) search prompt into structured listing filters.
    /// It depends only on <see cref="IAiProviderResolver"/>, so the underlying model (Gemini,
    /// Claude, ...) can be swapped from configuration without touching this code.
    /// </summary>
    public class AiSearchService : IAiSearchService
    {
        // The category catalog changes rarely (seeded data); cache the prompt fragment so the
        // categories table is not queried on every search.
        private static string? _categoryCatalogCache;
        private static DateTime _categoryCatalogCachedAt;
        private static readonly TimeSpan CategoryCatalogTtl = TimeSpan.FromMinutes(10);

        private readonly IAiProviderResolver _providerResolver;
        private readonly IUnitOfWork _uow;
        private readonly string? _searchModel;

        public AiSearchService(IAiProviderResolver providerResolver, IUnitOfWork uow, IConfiguration configuration)
        {
            _providerResolver = providerResolver;
            _uow = uow;
            // Search runs often and needs no vision quality — a cheaper model than the
            // verification default keeps the gateway budget for KYB extraction.
            _searchModel = configuration["Ai:SearchModel"];
        }

        public async Task<ListingSearchParametersDto> ParseSearchQueryAsync(string userQuery)
        {
            var systemPrompt = $@"You are a smart search assistant for a B2B Industrial Symbiosis marketplace.
Your strict task is to extract search parameters from the user's input (which may be in Arabic or English) and return them EXCLUSIVELY as a raw, valid JSON object.
DO NOT wrap the response in markdown blocks. DO NOT add any conversational text or explanations.
If a specific filter is not mentioned in the user's request, set its value to null.

Here is the EXACT JSON structure you must return:
{{
   ""SearchTerm"": null,
   ""MinQuantity"": null,
   ""MaxQuantity"": null,
   ""MinPrice"": null,
   ""MaxPrice"": null,
   ""CategoryId"": null,
   ""Location"": null
}}

Guidelines:
- SearchTerm: ONLY the essential product/material keywords (2-4 words max). Copy the user's EXACT words verbatim — never translate, rephrase or substitute synonyms; only DROP filler words. ""عايز برادة حديد نقية بسعر معقول"" -> ""برادة حديد نقية"", ""محتاج PET مجروش بسعر كويس"" -> ""PET مجروش"".
- CategoryId: pick the single best matching ID from this exact catalog, or null when nothing fits. NEVER invent an ID that is not in the catalog. Prefer a specific subcategory over its parent when the request clearly names it.
{await GetCategoryCatalogAsync()}
- Location: extract the place/city/governorate name mentioned (Arabic or English) as plain text, e.g. ""Cairo"" or ""القاهرة"". Do NOT convert it to an ID.

Return ONLY the JSON object.";

            var provider = _providerResolver.GetActiveProvider();

            ListingSearchParametersDto? searchParams = null;
            try
            {
                var raw = await provider.CompleteAsync(new AiCompletionRequest
                {
                    SystemPrompt = systemPrompt,
                    UserPrompt = $"User Request: {userQuery}",
                    ExpectJson = true,
                    MaxOutputTokens = 512,
                    ModelOverride = _searchModel
                });

                searchParams = JsonSerializer.Deserialize<ListingSearchParametersDto>(
                    AiJson.Clean(raw),
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            }
            catch
            {
                // On any AI/parse failure, fall back to an empty filter set so search still works
                // (it simply returns the latest listings) instead of failing the request.
                searchParams = null;
            }

            searchParams ??= new ListingSearchParametersDto();
            // Prefer the AI's cleaned keywords (filler words stripped); fall back to the raw query.
            if (string.IsNullOrWhiteSpace(searchParams.SearchTerm))
                searchParams.SearchTerm = userQuery;
            return searchParams;
        }

        /// <summary>
        /// Builds the category list for the prompt from the real database IDs — a stale hardcoded
        /// map here once sent every search to the wrong category and returned zero results.
        /// </summary>
        private async Task<string> GetCategoryCatalogAsync()
        {
            if (_categoryCatalogCache is not null &&
                DateTime.UtcNow - _categoryCatalogCachedAt < CategoryCatalogTtl)
                return _categoryCatalogCache;

            try
            {
                var categories = await _uow.Repository<Category>().Query()
                    .AsNoTracking()
                    .OrderBy(c => c.Id)
                    .Select(c => new { c.Id, c.Name, c.ParentId })
                    .ToListAsync();

                var namesById = categories.ToDictionary(c => c.Id, c => c.Name);
                var sb = new StringBuilder();
                foreach (var c in categories)
                {
                    sb.Append("  ").Append(c.Id).Append(" = ").Append(c.Name);
                    if (c.ParentId is int parentId && namesById.TryGetValue(parentId, out var parentName))
                        sb.Append(" (subcategory of ").Append(parentName).Append(')');
                    sb.AppendLine();
                }

                _categoryCatalogCache = sb.ToString().TrimEnd();
                _categoryCatalogCachedAt = DateTime.UtcNow;
                return _categoryCatalogCache;
            }
            catch
            {
                // If the catalog can't be loaded, tell the model to skip the category filter
                // rather than let it guess IDs.
                return "  (category catalog unavailable — always set CategoryId to null)";
            }
        }
    }
}
