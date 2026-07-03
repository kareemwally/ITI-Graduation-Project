namespace BLL.DTOs.Verification
{
    /// <summary>Metadata of a KYB document held pending the admin's decision (no bytes).</summary>
    public class PendingDocumentDto
    {
        public int Id { get; set; }
        public int FactoryId { get; set; }
        public string DocumentType { get; set; } = null!;
        public string FileName { get; set; } = null!;
        public string ContentType { get; set; } = null!;
        public long SizeBytes { get; set; }
        public DateTime UploadedAt { get; set; }
    }

    /// <summary>A pending document's raw content, for streaming to the admin review UI.</summary>
    public class PendingDocumentFileDto
    {
        public string FileName { get; set; } = null!;
        public string ContentType { get; set; } = null!;
        public byte[] Data { get; set; } = null!;
    }
}
