using DAL.Models.Enums;
using Microsoft.Extensions.Configuration;

namespace BLL.Government
{
    /// <summary>
    /// Demo/test verifier: confirms a company when its registry or tax number appears in the
    /// configured allow-list (Gov:KnownRegistryNumbers / Gov:KnownTaxNumbers), otherwise NotFound.
    /// Lets the full government-check flow run in presentations without touching the real portal.
    /// </summary>
    public class StubGovernmentVerifier : IGovernmentRegistryVerifier
    {
        private readonly HashSet<string> _knownRegistryNumbers;
        private readonly HashSet<string> _knownTaxNumbers;

        public StubGovernmentVerifier(IConfiguration configuration)
        {
            _knownRegistryNumbers = Load(configuration, "Gov:KnownRegistryNumbers");
            _knownTaxNumbers = Load(configuration, "Gov:KnownTaxNumbers");
        }

        public string Name => "Stub";

        public Task<GovRegistryCheckResult> VerifyAsync(
            string? commercialRegistryNo, string? taxNo, CancellationToken cancellationToken = default)
        {
            var registryHit = Normalize(commercialRegistryNo) is { } reg && _knownRegistryNumbers.Contains(reg);
            var taxHit = Normalize(taxNo) is { } tax && _knownTaxNumbers.Contains(tax);

            if (registryHit || taxHit)
            {
                return Task.FromResult(new GovRegistryCheckResult
                {
                    Status = GovCheckStatus.Confirmed,
                    Message = "Registry found on the government portal (stub).",
                    Entries =
                    {
                        new GovRegistryEntry
                        {
                            UnifiedCode = commercialRegistryNo,
                            Title = "(stub) registry entry",
                            Governorate = "-",
                            OpenedOn = "-"
                        }
                    }
                });
            }

            return Task.FromResult(new GovRegistryCheckResult
            {
                Status = GovCheckStatus.NotFound,
                Message = "No registry found for the given numbers (stub)."
            });
        }

        private static HashSet<string> Load(IConfiguration configuration, string key) =>
            new((configuration[key] ?? string.Empty)
                    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .Select(v => Normalize(v)!)
                    .Where(v => v is not null),
                StringComparer.OrdinalIgnoreCase);

        private static string? Normalize(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return null;
            // Compare digits only, so "789-456-123" matches "789456123".
            var digits = new string(value.Where(char.IsDigit).ToArray());
            return digits.Length == 0 ? value.Trim() : digits;
        }
    }
}
