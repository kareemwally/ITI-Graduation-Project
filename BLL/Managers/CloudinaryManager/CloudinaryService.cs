using BLL.Settings;
using CloudinaryDotNet;
using CloudinaryDotNet.Actions;
using DAL.Models.ExceptionModels;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace BLL.Managers.CloudinaryManager
{
    public class CloudinaryService : ICloudinaryService
    {
        private static readonly string[] ImageExtensions =
            { ".jpg", ".jpeg", ".png", ".gif", ".bmp", ".jfif", ".webp" };

        private static readonly string[] VideoExtensions =
            { ".mp4", ".mov", ".avi", ".mkv", ".wmv", ".flv", ".webm" };

        private readonly Cloudinary _cloudinary;

        public CloudinaryService(IOptions<CloudinarySettings> settings)
        {
            var account = new Account(
                settings.Value.CloudName,
                settings.Value.ApiKey,
                settings.Value.ApiSecret
            );

            _cloudinary = new Cloudinary(account);
        }

        public async Task<bool> DeleteFileAsync(string fileUrl, string resourceType = "image")
        {
            if (string.IsNullOrWhiteSpace(fileUrl))
                return false;

            try
            {
                var uri = new Uri(fileUrl);
                var segments = uri.Segments;

                var publicIdWithExtension = string.Join("", segments.SkipWhile(s => !s.Contains("upload/")).Skip(1));
                var publicId = Path.ChangeExtension(publicIdWithExtension, null);

                DeletionParams deletionParams = resourceType.ToLower() switch
                {
                    "video" => new DeletionParams(publicId) { ResourceType = ResourceType.Video },
                    "raw" => new DeletionParams(publicId) { ResourceType = ResourceType.Raw },
                    _ => new DeletionParams(publicId) { ResourceType = ResourceType.Image }
                };

                var result = await _cloudinary.DestroyAsync(deletionParams);
                if (result.Result.ToLower() != "ok")
                    throw new CloudinaryUploadException("فشل حذف الملف من سيرفر الميديا.");

                return true;
            }
            catch (CloudinaryUploadException)
            {
                throw;
            }
            catch
            {
                throw new CloudinaryUploadException("حدث خطأ غير متوقع أثناء محاولة حذف الملف");
            }
        }

        public async Task<string> UploadFileAsync(IFormFile file, string folderName)
        {
            if (file == null || file.Length == 0)
                return string.Empty;

            return await UploadStreamAsync(file.OpenReadStream(), file.FileName, folderName);
        }

        public async Task<string> UploadBytesAsync(byte[] data, string fileName, string folderName)
        {
            if (data == null || data.Length == 0)
                return string.Empty;

            using var stream = new MemoryStream(data);
            return await UploadStreamAsync(stream, fileName, folderName);
        }

        public async Task<string> UploadPdfAsync(byte[] pdfBytes, string fileName, string folderName)
        {
            if (pdfBytes == null || pdfBytes.Length == 0)
                return string.Empty;

            using var stream = new MemoryStream(pdfBytes);
            var uploadParams = new RawUploadParams
            {
                File = new FileDescription(fileName, stream),
                Folder = folderName
            };

            var uploadResult = await _cloudinary.UploadAsync(uploadParams);
            if (uploadResult.Error != null)
                throw new CloudinaryUploadException($"فشل رفع ملف PDF '{fileName}' إلى السيرفر");

            return uploadResult.SecureUrl.ToString();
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
                var result = await _cloudinary.UploadAsync(uploadParams);
                if (result.Error != null)
                    throw new CloudinaryUploadException($"فشل رفع الملف '{fileName}' إلى السيرفر");
                return result.SecureUrl.ToString();
            }

            if (VideoExtensions.Contains(extension))
            {
                var uploadParams = new VideoUploadParams
                {
                    File = new FileDescription(fileName, stream),
                    Folder = folderName
                };
                var result = await _cloudinary.UploadLargeAsync(uploadParams);
                if (result.Error != null)
                    throw new CloudinaryUploadException($"فشل رفع الفيديو '{fileName}' إلى السيرفر");
                return result.SecureUrl.ToString();
            }

            var rawParams = new RawUploadParams
            {
                File = new FileDescription(fileName, stream),
                Folder = folderName
            };
            var rawResult = await _cloudinary.UploadAsync(rawParams);
            if (rawResult.Error != null)
                throw new CloudinaryUploadException($"فشل رفع الملف '{fileName}' إلى السيرفر");
            return rawResult.SecureUrl.ToString();
        }
    }
}
