using BLL.AI.Abstractions;
using Microsoft.AspNetCore.Http;

namespace BLL.AI
{
    /// <summary>
    /// Validation rules and conversion helpers for KYB documents that are uploaded directly
    /// for AI analysis (the "verify-first" flow), before anything is stored.
    /// </summary>
    public static class KybUpload
    {
        /// <summary>Maximum accepted size per document: 5 MB.</summary>
        public const long MaxFileSizeBytes = 5L * 1024 * 1024;

        /// <summary>Extensions the AI gateway can read (images + PDF).</summary>
        public static readonly IReadOnlyCollection<string> AllowedExtensions =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".png", ".jpg", ".jpeg", ".pdf" };

        /// <summary>
        /// Validates a single uploaded document. Returns <c>null</c> when the file is acceptable,
        /// otherwise a human-readable reason it was rejected.
        /// </summary>
        public static string? Validate(IFormFile file)
        {
            if (file is null || file.Length == 0)
                return "File is empty.";

            if (file.Length > MaxFileSizeBytes)
                return $"File '{file.FileName}' is {file.Length / (1024.0 * 1024.0):0.0} MB; the maximum is 5 MB.";

            var extension = Path.GetExtension(file.FileName);
            if (string.IsNullOrEmpty(extension) || !AllowedExtensions.Contains(extension))
                return $"Unsupported file type '{extension}' for '{file.FileName}'. Allowed: .PNG, .JPG, .PDF.";

            return null;
        }

        /// <summary>PDF pages rasterized per document — registry extracts are often multi-page scans.</summary>
        public const int MaxPdfPagesConverted = 3;

        /// <summary>
        /// Reads an already-validated upload into attachments for the model. Images pass through
        /// as-is; PDFs are rasterized to PNG pages first, because the gateway's vision models only
        /// accept image formats (gif/jpeg/png/webp).
        /// </summary>
        public static async Task<IReadOnlyList<AiAttachment>> ToAttachmentsAsync(
            IFormFile file, CancellationToken cancellationToken = default)
        {
            var bytes = await ToBytesAsync(file, cancellationToken);

            if (!Path.GetExtension(file.FileName).Equals(".pdf", StringComparison.OrdinalIgnoreCase))
            {
                return new[]
                {
                    new AiAttachment { MimeType = MimeFor(file.FileName), Base64Data = Convert.ToBase64String(bytes) }
                };
            }

            return RasterizePdf(bytes);
        }

        /// <summary>
        /// Rasterizes a PDF's first pages to PNG attachments. Used both for direct uploads and for
        /// documents re-fetched from storage (e.g. Cloudinary) on admin AI re-runs — the gateway's
        /// vision models reject PDFs outright.
        /// </summary>
        public static IReadOnlyList<AiAttachment> RasterizePdf(byte[] pdfBytes)
        {
            var attachments = new List<AiAttachment>();
            // 150 DPI keeps an A4 page ~1200x1700 px — sharp enough to read, small enough to send.
            foreach (var page in PDFtoImage.Conversion.ToImages(
                pdfBytes, options: new PDFtoImage.RenderOptions(Dpi: 150)))
            {
                using (page)
                {
                    if (attachments.Count >= MaxPdfPagesConverted)
                        continue; // keep enumerating so every rendered bitmap is disposed

                    using var encoded = page.Encode(SkiaSharp.SKEncodedImageFormat.Png, 90);
                    attachments.Add(new AiAttachment
                    {
                        MimeType = "image/png",
                        Base64Data = Convert.ToBase64String(encoded.ToArray())
                    });
                }
            }
            return attachments;
        }

        /// <summary>Reads an upload's raw bytes (e.g. to hold a pending KYB document in the database).</summary>
        public static async Task<byte[]> ToBytesAsync(IFormFile file, CancellationToken cancellationToken = default)
        {
            using var memory = new MemoryStream();
            await file.CopyToAsync(memory, cancellationToken);
            return memory.ToArray();
        }

        private static string MimeFor(string fileName) =>
            Path.GetExtension(fileName).ToLowerInvariant() switch
            {
                ".png" => "image/png",
                ".jpg" or ".jpeg" => "image/jpeg",
                ".pdf" => "application/pdf",
                _ => "application/octet-stream"
            };
    }
}
