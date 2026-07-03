using DAL.Models.Common;

namespace DAL.Models
{
    /// <summary>
    /// KYB document held in the database between registration and the admin's decision.
    /// The bytes live here so the admin can review the files; on approval they are moved to
    /// permanent storage (Cloudinary) as <see cref="Document"/> rows and this row is deleted.
    /// </summary>
    public class PendingDocument : BaseEntity
    {
        public int FactoryId { get; set; }
        public string DocumentType { get; set; } = null!;
        public string FileName { get; set; } = null!;
        public string ContentType { get; set; } = null!;
        public long SizeBytes { get; set; }
        public byte[] Data { get; set; } = null!;
        public DateTime UploadedAt { get; set; } = DateTime.UtcNow;

        // Navigation
        public Factory Factory { get; set; } = null!;
    }
}
