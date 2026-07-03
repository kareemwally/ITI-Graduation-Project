using CloudinaryDotNet;
using CloudinaryDotNet.Actions;

namespace BLL.Managers.CloudinaryManager
{
    public class CloudinaryService : ICloudinaryService
    {
        private static readonly string[] ImageExtensions =
            { ".jpg", ".jpeg", ".png", ".gif", ".bmp", ".jfif", ".webp" };

        private readonly Cloudinary _cloudinary;

        public CloudinaryService(IConfiguration configuration)
        {
            var account = new Account(
                configuration["Cloudinary:CloudName"],
                configuration["Cloudinary:ApiKey"],
                configuration["Cloudinary:ApiSecret"]
            );

            _cloudinary = new Cloudinary(account);
        }

        public async Task<string> UploadFileAsync(IFormFile file, string folderName)
        {
            if (file == null || file.Length == 0)
                return string.Empty;

            using var stream = file.OpenReadStream();
            return await UploadStreamAsync(stream, file.FileName, folderName);
        }

        public async Task<string> UploadBytesAsync(byte[] data, string fileName, string folderName)
        {
            if (data == null || data.Length == 0)
                return string.Empty;

            using var stream = new MemoryStream(data);
            return await UploadStreamAsync(stream, fileName, folderName);
        }

        private async Task<string> UploadStreamAsync(Stream stream, string fileName, string folderName)
        {
            var extension = Path.GetExtension(fileName).ToLower();

            if (ImageExtensions.Contains(extension))
            {
                var uploadParams = new ImageUploadParams
                {
                    File = new FileDescription(fileName, stream),
                    Folder = folderName
                };
                var uploadResult = await _cloudinary.UploadAsync(uploadParams);

                if (uploadResult.Error != null)
                    throw new Exception("خطأ أثناء رفع الملف ");

                return uploadResult.SecureUrl.ToString();
            }
            else
            {
                var uploadParams = new RawUploadParams
                {
                    File = new FileDescription(fileName, stream),
                    Folder = folderName
                };
                var uploadResult = await _cloudinary.UploadAsync(uploadParams);

                if (uploadResult.Error != null)
                    throw new Exception("خطأ أثناء رفع الملف ");

                return uploadResult.SecureUrl.ToString();
            }
        }
    }
}
