using System.Text;
using System.Text.Json;
using BLL.AI;
using BLL.AI.Abstractions;
using BLL.DTOs.Common;
using BLL.DTOs.Verification;
using BLL.Government;
using DAL.Models;
using DAL.Models.Enums;
using DAL.UnitOfWork;
using Microsoft.AspNetCore.Http;

namespace BLL.Managers.Verification
{
    public class VerificationManager : IVerificationManager
    {
        private const int MaxDocumentsAnalyzed = 5;

        private readonly IUnitOfWork _uow;
        private readonly IAiProviderResolver _providerResolver;
        private readonly IDocumentContentFetcher _documentFetcher;
        private readonly IGovernmentRegistryVerifier _governmentVerifier;

        public VerificationManager(
            IUnitOfWork uow,
            IAiProviderResolver providerResolver,
            IDocumentContentFetcher documentFetcher,
            IGovernmentRegistryVerifier governmentVerifier)
        {
            _uow = uow;
            _providerResolver = providerResolver;
            _documentFetcher = documentFetcher;
            _governmentVerifier = governmentVerifier;
        }

        // ── Pre-registration: extract straight from the upload, store nothing ──────────────────
        public async Task<BaseResponse<KybExtractionResultDto>> ExtractFromUploadAsync(
            KybExtractRequest request, CancellationToken cancellationToken = default)
        {
            var files = request.Files;
            if (files is null || files.Count == 0)
                return BaseResponse<KybExtractionResultDto>.Failure(
                    "At least one KYB document is required.", statusCode: 400);

            // 1. Size + extension gate (5 MB, .PNG/.JPG/.PDF) — reject before touching the AI gateway.
            foreach (var file in files)
            {
                var error = KybUpload.Validate(file);
                if (error is not null)
                    return BaseResponse<KybExtractionResultDto>.Failure(error, statusCode: 400);
            }

            // 2. Read the bytes and hand them to the active provider for extraction
            //    (PDFs are rasterized to PNG pages — the gateway only accepts images).
            var attachments = new List<AiAttachment>();
            foreach (var file in files.Take(MaxDocumentsAnalyzed))
                attachments.AddRange(await KybUpload.ToAttachmentsAsync(file, cancellationToken));

            var descriptors = files.Take(MaxDocumentsAnalyzed)
                .Select(f => ("document", f.FileName))
                .ToList();

            var declared = new DeclaredData(
                request.LegalName, request.CommercialRegistryNo, request.TaxCardNo,
                request.Address, request.Sector, request.OwnerName, request.NationalId);

            var outcome = await AnalyzeAsync(declared, attachments, descriptors, cancellationToken);
            if (outcome.Error is not null)
                return BaseResponse<KybExtractionResultDto>.Failure(outcome.Error, statusCode: 502);

            var analysis = outcome.Analysis!;
            var dto = new KybExtractionResultDto
            {
                ExtractedFields = analysis.ExtractedFields,
                ConfidenceScore = analysis.ConfidenceScore,
                Mismatches = analysis.Mismatches,
                Recommendation = analysis.Recommendation.ToString().ToLowerInvariant(),
                ValidityIssues = analysis.ValidityIssues,
                ModelVersion = outcome.ModelVersion,
                Files = files.Select(f => new AnalyzedFileDto
                {
                    FileName = f.FileName,
                    ContentType = f.ContentType,
                    SizeBytes = f.Length
                }).ToList()
            };

            var message = analysis.ValidityIssues.Count > 0
                ? "KYB documents are not acceptable: the document history is outdated."
                : "KYB documents analyzed.";

            return BaseResponse<KybExtractionResultDto>.Success(dto, message);
        }

        // ── Admin: re-run AI over a factory's permanently stored documents ─────────────────────
        public async Task<BaseResponse<AiVerificationResultDto>> RunAiVerificationAsync(int factoryId)
        {
            var factory = await _uow.Repository<Factory>().GetByIdAsync(factoryId);
            if (factory is null)
                return BaseResponse<AiVerificationResultDto>.Failure("Factory not found.", statusCode: 404);

            var documents = await _uow.Repository<Document>().FindAsync(d => d.FactoryId == factoryId);
            if (documents.Count == 0)
                return BaseResponse<AiVerificationResultDto>.Failure(
                    "No KYB documents found for this factory.", statusCode: 400);

            // 1. Pull document bytes (best-effort) so the model can read them.
            var attachments = new List<AiAttachment>();
            foreach (var doc in documents.Take(MaxDocumentsAnalyzed))
            {
                var attachment = await _documentFetcher.FetchAsync(doc.FileUrl);
                if (attachment is not null)
                    attachments.Add(attachment);
            }

            var descriptors = documents.Take(MaxDocumentsAnalyzed)
                .Select(d => (d.DocumentType, d.FileUrl))
                .ToList();

            var owner = await _uow.Repository<User>().GetByIdAsync(factory.UserId);
            var declared = new DeclaredData(
                factory.LegalName, factory.CommercialRegistryNo, factory.TaxCardNo,
                factory.Address, factory.Sector, owner?.Name, owner?.NationalId);

            // 2. Ask the active AI provider to extract and cross-check the data.
            var outcome = await AnalyzeAsync(declared, attachments, descriptors);
            if (outcome.Error is not null)
                return BaseResponse<AiVerificationResultDto>.Failure(outcome.Error, statusCode: 502);

            // 3. Attach the result to a verification case.
            var (aiResult, caseId) = await PersistAnalysisAsync(factoryId, outcome.Analysis!, outcome.ModelVersion);

            return BaseResponse<AiVerificationResultDto>.Success(
                ToDto(aiResult, caseId, factoryId),
                "AI verification completed.");
        }

        public async Task<BaseResponse<AiVerificationResultDto>> GetResultByCaseAsync(int verificationCaseId)
        {
            var result = await _uow.Repository<AIVerificationResult>()
                .FirstOrDefaultAsync(r => r.VerificationCaseId == verificationCaseId);

            if (result is null)
                return BaseResponse<AiVerificationResultDto>.Failure(
                    "No AI verification result for this case.", statusCode: 404);

            var verificationCase = await _uow.Repository<VerificationCase>().GetByIdAsync(verificationCaseId);
            var factoryId = verificationCase?.FactoryId ?? 0;

            return BaseResponse<AiVerificationResultDto>.Success(ToDto(result, verificationCaseId, factoryId));
        }

        // ── Admin: review queue ────────────────────────────────────────────────────────────────
        public async Task<IReadOnlyList<VerificationCaseDto>> ListCasesAsync(string? status = null)
        {
            var cases = string.IsNullOrWhiteSpace(status)
                ? await _uow.Repository<VerificationCase>().GetAllAsync()
                : Enum.TryParse<VerificationCaseStatus>(status, ignoreCase: true, out var parsed)
                    ? await _uow.Repository<VerificationCase>().FindAsync(c => c.Status == parsed)
                    : Array.Empty<VerificationCase>();

            return cases
                .OrderByDescending(c => c.CreatedAt)
                .Select(c => ToCaseDto(c, factoryVerificationStatus: null))
                .ToList();
        }

        // ── Admin: government registry check (استعلام عن سجل تجاري) ────────────────────────────
        public async Task<BaseResponse<VerificationCaseDto>> RunGovernmentCheckAsync(
            int verificationCaseId, int adminId, CancellationToken cancellationToken = default)
        {
            var caseRepo = _uow.Repository<VerificationCase>();
            var verificationCase = await caseRepo.GetByIdAsync(verificationCaseId);
            if (verificationCase is null)
                return BaseResponse<VerificationCaseDto>.Failure("Verification case not found.", statusCode: 404);

            var factory = await _uow.Repository<Factory>().GetByIdAsync(verificationCase.FactoryId);
            if (factory is null)
                return BaseResponse<VerificationCaseDto>.Failure("Factory not found.", statusCode: 404);

            var result = await _governmentVerifier.VerifyAsync(
                factory.CommercialRegistryNo, factory.TaxCardNo, cancellationToken);

            verificationCase.GovCheckStatus = result.Status;
            verificationCase.GovCheckedAt = DateTime.UtcNow;
            verificationCase.GovCheckedByAdminId = adminId;
            verificationCase.GovNotes = Truncate(result.Message, 1000);
            verificationCase.GovPayload = result.Entries.Count > 0
                ? JsonSerializer.Serialize(result.Entries)
                : null;
            caseRepo.Update(verificationCase);
            await _uow.SaveChangesAsync();

            var statusCode = result.Status == GovCheckStatus.Failed ? 502 : 200;
            return statusCode == 200
                ? BaseResponse<VerificationCaseDto>.Success(
                    ToCaseDto(verificationCase, factory.VerificationStatus.ToString().ToLowerInvariant()),
                    $"Government check completed: {result.Status}. {result.Message}")
                : BaseResponse<VerificationCaseDto>.Failure(result.Message, statusCode: 502);
        }

        public async Task<BaseResponse<VerificationCaseDto>> RecordGovernmentCheckAsync(
            int verificationCaseId, int adminId, GovCheckRequest request)
        {
            if (request.Status is GovCheckStatus.NotChecked or GovCheckStatus.Failed)
                return BaseResponse<VerificationCaseDto>.Failure(
                    "A manual record must be Confirmed, NotFound or Mismatch.", statusCode: 400);

            var caseRepo = _uow.Repository<VerificationCase>();
            var verificationCase = await caseRepo.GetByIdAsync(verificationCaseId);
            if (verificationCase is null)
                return BaseResponse<VerificationCaseDto>.Failure("Verification case not found.", statusCode: 404);

            var factory = await _uow.Repository<Factory>().GetByIdAsync(verificationCase.FactoryId);

            verificationCase.GovCheckStatus = request.Status;
            verificationCase.GovCheckedAt = DateTime.UtcNow;
            verificationCase.GovCheckedByAdminId = adminId;
            verificationCase.GovReference = Truncate(request.Reference, 100);
            verificationCase.GovNotes = Truncate(request.Notes, 1000);
            caseRepo.Update(verificationCase);
            await _uow.SaveChangesAsync();

            return BaseResponse<VerificationCaseDto>.Success(
                ToCaseDto(verificationCase,
                    factory?.VerificationStatus.ToString().ToLowerInvariant() ?? string.Empty),
                "Government check recorded.");
        }

        // ── Admin: final decision — approves (or rejects) the factory ──────────────────────────
        public async Task<BaseResponse<VerificationCaseDto>> DecideCaseAsync(
            int verificationCaseId, int reviewerId, VerificationDecision decision, string? notes)
        {
            var caseRepo = _uow.Repository<VerificationCase>();
            var verificationCase = await caseRepo.GetByIdAsync(verificationCaseId);
            if (verificationCase is null)
                return BaseResponse<VerificationCaseDto>.Failure("Verification case not found.", statusCode: 404);

            var reviewer = await _uow.Repository<User>().GetByIdAsync(reviewerId);
            if (reviewer is null)
                return BaseResponse<VerificationCaseDto>.Failure("Reviewer (officer) not found.", statusCode: 400);

            var factory = await _uow.Repository<Factory>().GetByIdAsync(verificationCase.FactoryId);
            if (factory is null)
                return BaseResponse<VerificationCaseDto>.Failure("Factory not found.", statusCode: 404);

            // Close the case with the human decision.
            verificationCase.Status = VerificationCaseStatus.Decided;
            verificationCase.Decision = decision;
            verificationCase.ReviewerId = reviewerId;
            verificationCase.Notes = notes ?? verificationCase.Notes;
            verificationCase.DecidedAt = DateTime.UtcNow;
            caseRepo.Update(verificationCase);

            // Reflect the decision on the factory.
            factory.VerificationStatus = decision == VerificationDecision.Approved
                ? VerificationStatus.Verified
                : VerificationStatus.Rejected;
            _uow.Repository<Factory>().Update(factory);

            // Immutable audit trail of the admin action.
            var audit = new AuditLog
            {
                AdminId = reviewerId,
                Action = decision == VerificationDecision.Approved ? "approve_kyb" : "reject_kyb",
                TargetEntity = "Factory",
                TargetId = factory.Id,
                Payload = JsonSerializer.Serialize(new
                {
                    verificationCaseId,
                    decision = decision.ToString(),
                    notes,
                    governmentCheck = verificationCase.GovCheckStatus.ToString(),
                    factoryVerificationStatus = factory.VerificationStatus.ToString()
                }),
                CreatedAt = DateTime.UtcNow
            };
            await _uow.Repository<AuditLog>().AddAsync(audit);

            await _uow.SaveChangesAsync();

            return BaseResponse<VerificationCaseDto>.Success(
                ToCaseDto(verificationCase, factory.VerificationStatus.ToString().ToLowerInvariant()),
                "Verification decision recorded.");
        }

        // ── Shared helpers ─────────────────────────────────────────────────────────────────────

        /// <summary>The applicant's self-declared data, used for mismatch detection (all optional).</summary>
        private sealed record DeclaredData(
            string? LegalName, string? CommercialRegistryNo, string? TaxCardNo,
            string? Address, string? Sector, string? OwnerName, string? NationalId);

        /// <summary>Runs the active provider over the attachments and parses the structured result.</summary>
        private async Task<ModelOutcome> AnalyzeAsync(
            DeclaredData declared, IReadOnlyList<AiAttachment> attachments,
            IReadOnlyList<(string type, string label)> descriptors,
            CancellationToken cancellationToken = default)
        {
            var provider = _providerResolver.GetActiveProvider();
            try
            {
                var raw = await provider.CompleteAsync(new AiCompletionRequest
                {
                    SystemPrompt = BuildSystemPrompt(),
                    UserPrompt = BuildUserPrompt(declared, descriptors),
                    Attachments = attachments,
                    ExpectJson = true,
                    MaxOutputTokens = 1500
                }, cancellationToken);

                var analysis = ParseAnalysis(raw);

                // Deterministic document-history gate: the model only extracted the dates; whether
                // the renewal history predates the verification date is decided here, in code.
                var today = DateTime.UtcNow.Date;
                var validityIssues = KybValidity.Evaluate(analysis.ExtractedFields, today);
                if (validityIssues.Count > 0)
                {
                    analysis.Recommendation = AIRecommendation.Reject;
                    analysis.Mismatches = KybValidity.MergeIntoMismatches(analysis.Mismatches, validityIssues, today);
                    analysis.ValidityIssues = validityIssues.Select(i => i.Reason).ToList();
                }

                return new ModelOutcome { Analysis = analysis, ModelVersion = provider.ModelVersion };
            }
            catch (Exception ex)
            {
                return new ModelOutcome { Error = $"AI verification failed: {ex.Message}", ModelVersion = provider.ModelVersion };
            }
        }

        /// <summary>Saves an analysis result onto the factory's open case (delete-old/add-new on re-run).</summary>
        private async Task<(AIVerificationResult result, int caseId)> PersistAnalysisAsync(
            int factoryId, AnalysisResult analysis, string modelVersion)
        {
            var verificationCase = await GetOrCreateOpenCaseAsync(factoryId);

            var aiResult = new AIVerificationResult
            {
                ExtractedFields = analysis.ExtractedFields,
                ConfidenceScore = analysis.ConfidenceScore,
                Mismatches = analysis.Mismatches,
                AIRecommendation = analysis.Recommendation,
                ModelVersion = modelVersion,
                CreatedAt = DateTime.UtcNow
            };

            var resultRepo = _uow.Repository<AIVerificationResult>();
            if (verificationCase.Id != 0)
            {
                // Existing case: replace any prior AI result (1..1 unique key) — "delete old, add new".
                var existing = await resultRepo.FirstOrDefaultAsync(r => r.VerificationCaseId == verificationCase.Id);
                if (existing is not null)
                    resultRepo.Remove(existing);

                aiResult.VerificationCaseId = verificationCase.Id;
                await resultRepo.AddAsync(aiResult);

                verificationCase.Status = VerificationCaseStatus.UnderReview;
                _uow.Repository<VerificationCase>().Update(verificationCase);
            }
            else
            {
                // Brand-new case: let EF insert the case and its result together.
                verificationCase.AIVerificationResult = aiResult;
                await _uow.Repository<VerificationCase>().AddAsync(verificationCase);
            }

            await _uow.SaveChangesAsync();
            return (aiResult, verificationCase.Id);
        }

        private async Task<VerificationCase> GetOrCreateOpenCaseAsync(int factoryId)
        {
            var cases = await _uow.Repository<VerificationCase>()
                .FindAsync(c => c.FactoryId == factoryId);

            var latestOpen = cases
                .Where(c => c.Status != VerificationCaseStatus.Decided)
                .OrderByDescending(c => c.CreatedAt)
                .FirstOrDefault();

            return latestOpen ?? new VerificationCase
            {
                FactoryId = factoryId,
                Status = VerificationCaseStatus.UnderReview,
                CreatedAt = DateTime.UtcNow
            };
        }

        private static string BuildSystemPrompt() =>
@"You are a KYB (Know-Your-Business) verification officer for an Egyptian industrial marketplace.
You are given a company's self-declared data and images/PDFs of its official documents. The
documents may include a commercial registry extract, a tax card, the owner's national ID, and an
owner selfie holding the ID. Identify what each attached document is, then extract every field
below from whichever document carries it, and compare the result to the declared data.

Return EXCLUSIVELY a single raw JSON object (no markdown, no prose) with this exact shape:
{
  ""extractedFields"": {
    ""legalName"": null,
    ""commercialRegistryNo"": null,
    ""taxCardNo"": null,
    ""address"": null,
    ""governorate"": null,
    ""sector"": null,
    ""ownerName"": null,
    ""nationalId"": null,
    ""establishmentDate"": null,
    ""capital"": null,
    ""registryRenewalDate"": null,
    ""registryExpiryDate"": null,
    ""taxCardExpiryDate"": null
  },
  ""confidenceScore"": 0.0,
  ""mismatches"": [ { ""field"": "".."", ""declared"": "".."", ""found"": "".."" } ],
  ""recommendation"": ""approve""
}

Where each field typically appears:
- legalName, commercialRegistryNo, address, governorate, sector, establishmentDate, capital -> commercial registry.
- registryRenewalDate is the commercial registry's most recent renewal date (تاريخ التجديد); registryExpiryDate is its validity end (ساري حتى) -> commercial registry.
- taxCardNo (and a second copy of legalName / address / sector) -> tax card. taxCardExpiryDate is the tax card's validity end date.
- ownerName, nationalId -> national ID document.
- the owner selfie carries no text; use it only to judge authenticity, not field extraction.

Rules:
- confidenceScore is a number between 0 and 1: your overall confidence that the documents are authentic and consistent with the declared data.
- recommendation must be one of: approve, review, reject.
- Extract each value in its original language exactly as printed (Arabic or English). Do not translate.
- EXCEPTION — dates: registryRenewalDate, registryExpiryDate, taxCardExpiryDate and establishmentDate must be ISO format yyyy-MM-dd, converting Arabic-Indic digits (e.g. ٢٠٢٧/٠٨/٢٧ -> 2027-08-27). Set them to null when not printed. Do NOT judge whether a date is expired — extraction only.
- governorate is the Egyptian governorate implied by the address (e.g. ""Cairo"" / ""القاهرة"").
- If a field cannot be read in any document, set it to null.
- Add one mismatch entry for every declared value that conflicts with what you found (compare legalName, commercialRegistryNo, taxCardNo, address, sector, ownerName, nationalId). NEVER report a field whose declared value is (not provided) — omit it entirely. Return an empty array when everything matches.
- Recommend 'reject' for clear conflicts (different registry/tax number, different name or national id), 'review' for low confidence or missing/unreadable documents, 'approve' otherwise.";

        private static string BuildUserPrompt(
            DeclaredData declared, IReadOnlyList<(string type, string label)> descriptors)
        {
            static string V(string? value) => string.IsNullOrWhiteSpace(value) ? "(not provided)" : value;

            var sb = new StringBuilder();
            sb.AppendLine("Company self-declared data:");
            sb.AppendLine($"- LegalName: {V(declared.LegalName)}");
            sb.AppendLine($"- CommercialRegistryNo: {V(declared.CommercialRegistryNo)}");
            sb.AppendLine($"- TaxCardNo: {V(declared.TaxCardNo)}");
            sb.AppendLine($"- Sector: {V(declared.Sector)}");
            sb.AppendLine($"- Address: {V(declared.Address)}");
            sb.AppendLine($"- OwnerName: {V(declared.OwnerName)}");
            sb.AppendLine($"- NationalId: {V(declared.NationalId)}");
            sb.AppendLine();
            sb.AppendLine($"Attached documents ({descriptors.Count} total, up to {MaxDocumentsAnalyzed} analyzed):");
            foreach (var (type, label) in descriptors)
                sb.AppendLine($"- {type}: {label}");
            return sb.ToString();
        }

        private static AnalysisResult ParseAnalysis(string raw)
        {
            var result = new AnalysisResult
            {
                ExtractedFields = "{}",
                ConfidenceScore = 0m,
                Mismatches = null,
                Recommendation = AIRecommendation.Review
            };

            try
            {
                using var doc = JsonDocument.Parse(AiJson.Clean(raw));
                var root = doc.RootElement;

                if (root.TryGetProperty("extractedFields", out var fields))
                    result.ExtractedFields = fields.GetRawText();

                if (root.TryGetProperty("confidenceScore", out var score) &&
                    score.ValueKind == JsonValueKind.Number)
                    result.ConfidenceScore = Math.Clamp(score.GetDecimal(), 0m, 1m);

                if (root.TryGetProperty("mismatches", out var mismatches) &&
                    mismatches.ValueKind == JsonValueKind.Array)
                {
                    // The model sometimes flags fields the applicant never declared — drop those:
                    // a "(not provided)" declared value can't conflict with anything.
                    var real = mismatches.EnumerateArray()
                        .Where(m => m.TryGetProperty("declared", out var declared)
                                    && declared.ValueKind == JsonValueKind.String
                                    && !string.IsNullOrWhiteSpace(declared.GetString())
                                    && declared.GetString() != "(not provided)")
                        .ToList();
                    result.Mismatches = real.Count == 0 ? null : JsonSerializer.Serialize(real);
                }

                if (root.TryGetProperty("recommendation", out var rec) &&
                    rec.ValueKind == JsonValueKind.String &&
                    Enum.TryParse<AIRecommendation>(rec.GetString(), ignoreCase: true, out var parsed))
                    result.Recommendation = parsed;
            }
            catch
            {
                // Keep the safe defaults (Review, 0 confidence) on any parse failure.
            }

            return result;
        }

        private static AiVerificationResultDto ToDto(AIVerificationResult e, int caseId, int factoryId) => new()
        {
            Id = e.Id,
            VerificationCaseId = caseId,
            FactoryId = factoryId,
            ExtractedFields = e.ExtractedFields,
            ConfidenceScore = e.ConfidenceScore,
            Mismatches = e.Mismatches,
            Recommendation = e.AIRecommendation.ToString().ToLowerInvariant(),
            ModelVersion = e.ModelVersion,
            CreatedAt = e.CreatedAt
        };

        private static string? Truncate(string? value, int max) =>
            string.IsNullOrEmpty(value) || value.Length <= max ? value : value[..max];

        private static VerificationCaseDto ToCaseDto(VerificationCase c, string? factoryVerificationStatus) => new()
        {
            Id = c.Id,
            FactoryId = c.FactoryId,
            Status = c.Status.ToString(),
            Decision = c.Decision?.ToString(),
            ReviewerId = c.ReviewerId,
            Notes = c.Notes,
            CreatedAt = c.CreatedAt,
            DecidedAt = c.DecidedAt,
            FactoryVerificationStatus = factoryVerificationStatus ?? string.Empty,
            GovCheckStatus = c.GovCheckStatus.ToString(),
            GovCheckedAt = c.GovCheckedAt,
            GovCheckedByAdminId = c.GovCheckedByAdminId,
            GovReference = c.GovReference,
            GovPayload = c.GovPayload,
            GovNotes = c.GovNotes
        };

        private sealed class ModelOutcome
        {
            public AnalysisResult? Analysis { get; set; }
            public string ModelVersion { get; set; } = "unspecified";
            public string? Error { get; set; }
        }

        private sealed class AnalysisResult
        {
            public string ExtractedFields { get; set; } = "{}";
            public decimal ConfidenceScore { get; set; }
            public string? Mismatches { get; set; }
            public AIRecommendation Recommendation { get; set; }

            /// <summary>Human-readable reasons the document history was rejected (empty when fine).</summary>
            public List<string> ValidityIssues { get; set; } = new();
        }
    }
}
