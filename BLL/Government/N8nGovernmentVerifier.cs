using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using DAL.Models.Enums;
using Microsoft.Extensions.Configuration;

namespace BLL.Government
{
    /// <summary>
    /// Delegates the government registry check to an external n8n workflow via a webhook.
    ///
    /// This keeps the fragile, browser-and-geo-bound automation OUT of the API: the backend (which
    /// can deploy anywhere, e.g. MonsterASP) just POSTs the numbers to the workflow and stores what
    /// comes back. The n8n instance runs where it can actually reach the portal — a machine with an
    /// Egyptian IP and a browser — and returns the result as JSON.
    ///
    /// Request  (POST Gov:N8nWebhookUrl, optional Bearer Gov:N8nApiKey):
    ///   { "commercialRegistryNo": "...", "taxNo": "..." }
    /// Response (the workflow must return):
    ///   { "status": "Confirmed|NotFound|Mismatch|Failed", "message": "...",
    ///     "entries": [ { "unifiedCode": "...", "title": "...", "governorate": "...", "openedOn": "..." } ] }
    /// </summary>
    public class N8nGovernmentVerifier : IGovernmentRegistryVerifier
    {
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly string? _webhookUrl;
        private readonly string? _apiKey;
        private readonly TimeSpan _timeout;

        public N8nGovernmentVerifier(IHttpClientFactory httpClientFactory, IConfiguration configuration)
        {
            _httpClientFactory = httpClientFactory;
            _webhookUrl = configuration["Gov:N8nWebhookUrl"];
            _apiKey = configuration["Gov:N8nApiKey"];
            _timeout = TimeSpan.FromSeconds(
                double.TryParse(configuration["Gov:N8nTimeoutSeconds"], out var s) ? s : 180);
        }

        public string Name => "N8n";

        public async Task<GovRegistryCheckResult> VerifyAsync(
            string? commercialRegistryNo, string? taxNo, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(_webhookUrl))
                return GovRegistryCheckResult.Failed("n8n webhook is not configured (Gov:N8nWebhookUrl).");

            if (string.IsNullOrWhiteSpace(commercialRegistryNo) && string.IsNullOrWhiteSpace(taxNo))
                return GovRegistryCheckResult.Failed("No registry or tax number to check.");

            try
            {
                var payload = JsonSerializer.Serialize(new { commercialRegistryNo, taxNo });
                using var request = new HttpRequestMessage(HttpMethod.Post, _webhookUrl)
                {
                    Content = new StringContent(payload, Encoding.UTF8, "application/json")
                };
                if (!string.IsNullOrWhiteSpace(_apiKey))
                    request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);

                var client = _httpClientFactory.CreateClient();
                client.Timeout = _timeout;

                using var response = await client.SendAsync(request, cancellationToken);
                var body = await response.Content.ReadAsStringAsync(cancellationToken);

                if (!response.IsSuccessStatusCode)
                    return GovRegistryCheckResult.Failed(
                        $"n8n workflow returned {(int)response.StatusCode}: {Trim(body)}");

                return Parse(body);
            }
            catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                return GovRegistryCheckResult.Failed($"n8n workflow timed out after {_timeout.TotalSeconds:0}s.");
            }
            catch (Exception ex)
            {
                return GovRegistryCheckResult.Failed($"Could not reach the n8n workflow: {ex.Message}");
            }
        }

        private static GovRegistryCheckResult Parse(string body)
        {
            try
            {
                using var doc = JsonDocument.Parse(body);
                var root = doc.RootElement;

                // n8n's "Respond to Webhook" sometimes wraps the payload in an array or a body field.
                if (root.ValueKind == JsonValueKind.Array && root.GetArrayLength() > 0)
                    root = root[0];
                if (root.TryGetProperty("body", out var wrapped) && wrapped.ValueKind == JsonValueKind.Object)
                    root = wrapped;

                var status = GetString(root, "status");
                var result = new GovRegistryCheckResult
                {
                    Status = Enum.TryParse<GovCheckStatus>(status, ignoreCase: true, out var parsed)
                        ? parsed
                        : GovCheckStatus.Failed,
                    Message = GetString(root, "message") ?? string.Empty
                };

                if (root.TryGetProperty("entries", out var entries) && entries.ValueKind == JsonValueKind.Array)
                {
                    foreach (var e in entries.EnumerateArray())
                        result.Entries.Add(new GovRegistryEntry
                        {
                            UnifiedCode = GetString(e, "unifiedCode"),
                            Title = GetString(e, "title"),
                            Governorate = GetString(e, "governorate"),
                            OpenedOn = GetString(e, "openedOn")
                        });
                }

                if (string.IsNullOrWhiteSpace(result.Message))
                    result.Message = result.Status == GovCheckStatus.Confirmed
                        ? $"Government portal returned {result.Entries.Count} registry entr{(result.Entries.Count == 1 ? "y" : "ies")}."
                        : result.Status.ToString();

                return result;
            }
            catch
            {
                return GovRegistryCheckResult.Failed($"n8n workflow returned an unreadable response: {Trim(body)}");
            }
        }

        private static string? GetString(JsonElement element, string name) =>
            element.ValueKind == JsonValueKind.Object &&
            element.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String
                ? v.GetString()
                : null;

        private static string Trim(string s) => s.Length <= 300 ? s : s[..300];
    }
}
