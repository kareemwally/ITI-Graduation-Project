using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace BLL.AI
{
    /// <summary>
    /// Deterministic document-history check for KYB verification. The model only *extracts* the
    /// renewal/expiry dates printed on the documents; whether that history is acceptable is
    /// business logic and is decided here in code, never by the LLM.
    /// </summary>
    public static class KybValidity
    {
        /// <summary>
        /// Egyptian commercial registries are renewed on a 5-year cycle. When a document shows a
        /// renewal date but no explicit validity end, a renewal older than this predates any
        /// acceptable verification window.
        /// </summary>
        public const int MaxRenewalAgeYears = 5;

        /// <summary>One unacceptable-history finding (kept both human-readable and mergeable).</summary>
        public sealed record Issue(string Field, string Found, string Reason);

        /// <summary>
        /// Inspects the extracted fields and returns every date that makes the documents
        /// unacceptable at <paramref name="verificationDate"/>. Empty list = history is fine.
        /// Unreadable/missing dates are not issues — low confidence already covers those.
        /// </summary>
        public static IReadOnlyList<Issue> Evaluate(string extractedFieldsJson, DateTime verificationDate)
        {
            var issues = new List<Issue>();

            JsonNode? root;
            try
            {
                root = JsonNode.Parse(extractedFieldsJson);
            }
            catch
            {
                return issues;
            }
            if (root is null)
                return issues;

            var registryExpiry = ParseDate(root["registryExpiryDate"]);
            var registryRenewal = ParseDate(root["registryRenewalDate"]);
            var taxCardExpiry = ParseDate(root["taxCardExpiryDate"]);

            if (registryExpiry is { } re && re < verificationDate)
                issues.Add(new Issue(
                    "registryExpiryDate", Iso(re),
                    $"Commercial registry validity ended {Iso(re)} — its renewal history predates the verification date ({Iso(verificationDate)})."));

            if (taxCardExpiry is { } te && te < verificationDate)
                issues.Add(new Issue(
                    "taxCardExpiryDate", Iso(te),
                    $"Tax card validity ended {Iso(te)} — it predates the verification date ({Iso(verificationDate)})."));

            // No printed expiry on the registry: fall back to the renewal cycle.
            if (registryExpiry is null && registryRenewal is { } rr &&
                rr < verificationDate.AddYears(-MaxRenewalAgeYears))
                issues.Add(new Issue(
                    "registryRenewalDate", Iso(rr),
                    $"Commercial registry was last renewed {Iso(rr)}, more than {MaxRenewalAgeYears} years before the verification date ({Iso(verificationDate)})."));

            return issues;
        }

        /// <summary>
        /// Appends the validity issues to the (possibly null) mismatches JSON array, so the
        /// finding survives everywhere mismatches are stored and displayed.
        /// </summary>
        public static string MergeIntoMismatches(
            string? mismatchesJson, IReadOnlyList<Issue> issues, DateTime verificationDate)
        {
            JsonArray array;
            try
            {
                array = string.IsNullOrWhiteSpace(mismatchesJson)
                    ? new JsonArray()
                    : JsonNode.Parse(mismatchesJson) as JsonArray ?? new JsonArray();
            }
            catch
            {
                array = new JsonArray();
            }

            foreach (var issue in issues)
            {
                array.Add(new JsonObject
                {
                    ["field"] = issue.Field,
                    ["declared"] = $"must be valid on {Iso(verificationDate)} (verification date)",
                    ["found"] = issue.Found
                });
            }

            return array.ToJsonString();
        }

        private static DateTime? ParseDate(JsonNode? node)
        {
            if (node is not JsonValue value || !value.TryGetValue<string>(out var text) ||
                string.IsNullOrWhiteSpace(text))
                return null;

            string[] formats = { "yyyy-MM-dd", "yyyy/MM/dd", "dd/MM/yyyy", "dd-MM-yyyy" };
            if (DateTime.TryParseExact(text.Trim(), formats, CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out var exact))
                return exact.Date;

            return DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out var loose)
                ? loose.Date
                : null;
        }

        private static string Iso(DateTime d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }
}
