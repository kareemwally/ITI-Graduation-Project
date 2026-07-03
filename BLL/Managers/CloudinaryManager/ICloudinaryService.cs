using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace BLL.Managers.CloudinaryManager
{
    public interface ICloudinaryService
    {
        Task<string> UploadFileAsync(IFormFile file, string folderName);

        /// <summary>Uploads raw bytes (e.g. a pending KYB document being promoted on admin approval).</summary>
        Task<string> UploadBytesAsync(byte[] data, string fileName, string folderName);
    }
}
