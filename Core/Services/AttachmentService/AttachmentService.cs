using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using Services.Abstractions;
using Shared.Dtos.OutfitDtos;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Services.AttachmentService
{
    public class AttachmentService : IAttachmentService
    {
        private readonly List<string> _allowedExtensions;
        private const int _allowedMaxSize = 5 * 1024 * 1024;
        public AttachmentService(IOptions<AttachmentOptions> attachmentOptions)
        {
            _allowedExtensions = attachmentOptions.Value.AllowedExtensions;
        }
        public async Task<string?> UploadAsync(IFormFile file, string folderName)
        {
            var extension = Path.GetExtension(file.FileName).ToLower(); 
            var contentType = file.ContentType.ToLower(); 

            bool isAllowedExtension = _allowedExtensions.Contains(extension);
            bool isAllowedMimeType = contentType.StartsWith("image/");

            if (!isAllowedExtension || !isAllowedMimeType)
                return null;

            if (file.Length > _allowedMaxSize)
                return null;

            var folderPath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "files", folderName);
            if (!Directory.Exists(folderPath))
                Directory.CreateDirectory(folderPath);

            var fileName = $"{Guid.NewGuid()}{extension}";

            var filePath = Path.Combine(folderPath, fileName);

            using var fileStream = new FileStream(filePath, FileMode.Create);

            await file.CopyToAsync(fileStream);

            return fileName;
        }

        public bool Delete(string filePath)
        {
            if (File.Exists(filePath))
            {
                File.Delete(filePath);
                return true;
            }
            return false;
        }
    }

}


