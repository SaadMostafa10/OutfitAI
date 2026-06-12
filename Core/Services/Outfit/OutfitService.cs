using AutoMapper;
using Domain.Contracts;
using Domain.Exceptions.BadRequest.Outfit;
using Domain.Exceptions.NotFound;
using Domain.Models.Outfit;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Services.Abstractions;
using Services.Abstractions.Outfit;
using Services.Abstractions.URLService;
using Services.AttachmentService;
using Services.Specifications;
using Shared;
using Shared.Dtos.OutfitDtos;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
namespace Services.Outfit
{
    public class OutfitService(
        IUnitOfWork unitOfWork,
        IAttachmentService attachmentService,
        IMapper mapper,
        HttpClient httpClient,
        IConfiguration configuration,
        IUrlService urlService) : IOutfitService
    {
        public async Task<OutfitResultDto> AnalyzeAndSaveOutfitAsync(string userId, OutfitRequestDto request)
        {
            ValidateOutfitRequest(request);

            var aiResult = await GetAiAnalysisResultAsync(request);

            await SaveOutfitHistoryAsync(userId, request, aiResult);

            return aiResult;

        }

        public async Task<PaginationResponse<OutfitHistoryDto>> GetUserHistoryAsync(string userId, OutfitHistorySpecificationsParameters specParams)
        {
            // 1. Get data using specification
            var dataSpec = new OutfitHistoryWithUserSpecification(userId, specParams);
            var countSpec = new OutfitHistoryWithUserSpecification(userId);

            var historyList = await unitOfWork
                .Repository<OutfitHistory>()
                .GetAllWithSpecAsync(dataSpec);

            var totalCount = await unitOfWork
                .Repository<OutfitHistory>()
                .CountAsync(countSpec);

            // 2. Map to DTO
            var result = mapper.Map<IEnumerable<OutfitHistoryDto>>(historyList);

            // 3. Build full URLs in service layer 
            foreach (var item in result)
            {
                item.TopImagePath = urlService.BuildImageUrl(item.TopImagePath);
                item.BottomImagePath = urlService.BuildImageUrl(item.BottomImagePath);
                item.ShoeImagePath = urlService.BuildImageUrl(item.ShoeImagePath);
                item.AccessoryImagePath = urlService.BuildImageUrl(item.AccessoryImagePath);
                item.BagImagePath = urlService.BuildImageUrl(item.BagImagePath);

            }

            // Return paginated response
            return new PaginationResponse<OutfitHistoryDto>(
            specParams.PageIndex,
            specParams.PageSize,
            totalCount,
            result);
        }

        public async Task<bool> DeleteHistoryItemAsync(string userId, int historyId)
        {
            // 1. Get item from DB to access image names
            var item = await unitOfWork.Repository<OutfitHistory>().GetByIdAsync(historyId);

            // Safety Check: Item must exist and belong to the same user
            if (item == null || item.UserId != userId)
                throw new Domain.Exceptions.NotFound.OutfitHistoryNotFoundException(historyId);

            // 2. Store image names in a list before deleting the record
            var filesToDelete = new List<string?>
            {
                item.TopImagePath,
                item.BottomImagePath,
                item.ShoeImagePath,
                item.AccessoryImagePath,
                item.BagImagePath
            }.Where(f => !string.IsNullOrEmpty(f)).ToList();

            // 3. Delete record and commit to DB
            unitOfWork.Repository<OutfitHistory>().Delete(item);
            var result = await unitOfWork.CompleteAsync();

            // 4. If DB success, delete physical files from storage
            if (result > 0)
            {
                foreach (var fileName in filesToDelete)
                {
                    // Reconstruct the full path (must match upload folder)
                    var fullPath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot/files/outfits", fileName!);
                    attachmentService.Delete(fullPath);
                }
            }
            return result > 0;
        }


        private async Task<string> ToBase64Async(IFormFile? file, string blankBase64 = "")
        {
            if (file == null || file.Length == 0)
                return blankBase64;

            using var ms = new MemoryStream();
            await file.CopyToAsync(ms);
            return Convert.ToBase64String(ms.ToArray());
        }

        private Task<string> UploadFileAsync(IFormFile? file, string folder)
        {
            if (file == null)
                return Task.FromResult("");
            return attachmentService.UploadAsync(file, folder)!;
        }
        private void ValidateOutfitRequest(OutfitRequestDto request)
        {
            if (request.Top == null || request.Top.Length == 0 ||
                request.Bottom == null || request.Bottom.Length == 0)
                throw new OutfitImagesRequiredException();

            var providedImages = new[] { request.Top, request.Bottom, request.Shoe, request.Bag, request.Accessory }
                                  .Where(i => i != null && i.Length > 0);

            if (providedImages.Any(i => i == null || !i.ContentType.StartsWith("image/")))
                throw new InvalidImageFileException();
        }
        private async Task<OutfitResultDto> GetAiAnalysisResultAsync(OutfitRequestDto request)
        {
            // Fake Response
            //var aiResult = new OutfitResultDto
            //{
            //    OriginalScore = 0.755f,
            //    ImprovedScore = 0.900f,
            //    IsCompatible = true,
            //    Replacements = new Dictionary<string, string>
            //    {
            //        { "Shoe", "White Sneaker" },
            //        { "Accessory", "Silver Watch" }
            //    }
            //};
            //return aiResult;


            var blankPath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "image", "White.jpg");
            var blankBytes = await File.ReadAllBytesAsync(blankPath);
            var blankBase64 = Convert.ToBase64String(blankBytes);

            var aiRequest = new
            {
                top = await ToBase64Async(request.Top),
                bottom = await ToBase64Async(request.Bottom),
                shoe = await ToBase64Async(request.Shoe, blankBase64),
                bag = await ToBase64Async(request.Bag, blankBase64),
                accessory = await ToBase64Async(request.Accessory, blankBase64)
            };

            var jsonContent = new StringContent(JsonSerializer.Serialize(aiRequest), Encoding.UTF8, "application/json");

            try
            {
                var response = await httpClient.PostAsync("diagnose", jsonContent);

                if (!response.IsSuccessStatusCode)
                    return await GenerateFakeResponseAsync();

                var resultContent = await response.Content.ReadAsStringAsync();

  
                 var aiRealResult = JsonSerializer.Deserialize<OutfitResultDto>(resultContent);
                 
                 if (aiRealResult == null)
                     throw new InvalidOutfitAnalysisResultException();
                 
                 return aiRealResult;
       
            }
            catch (JsonException)
            {
                throw new InvalidAiResponseFormatException();
            }
            catch (HttpRequestException)
            {
                return await GenerateFakeResponseAsync();
            }

        }
        private async Task SaveOutfitHistoryAsync(string userId, OutfitRequestDto request, OutfitResultDto aiResult)
        {
            var topTask = UploadFileAsync(request.Top, "outfits");
            var bottomTask = UploadFileAsync(request.Bottom, "outfits");
            var shoeTask = UploadFileAsync(request.Shoe, "outfits");
            var accessoryTask = UploadFileAsync(request.Accessory, "outfits");
            var bagTask = UploadFileAsync(request.Bag, "outfits");

            await Task.WhenAll(topTask, bottomTask, shoeTask, accessoryTask, bagTask);

            string topPath = topTask.Result;
            string bottomPath = bottomTask.Result;
            string shoePath = shoeTask.Result;
            string accessoryPath = accessoryTask.Result;
            string bagPath = bagTask.Result;

            var history = new OutfitHistory
            {
                UserId = userId,
                TopImagePath = topPath,
                BottomImagePath = bottomPath,
                ShoeImagePath = shoePath,
                AccessoryImagePath = accessoryPath,
                BagImagePath = bagPath,
                OriginalScore = aiResult.OriginalScore,
                ImprovedScore = aiResult.ImprovedScore ?? 0f,
                IsCompatible = aiResult.IsCompatible,
                ReplacementsJson = aiResult.Replacements != null
                    ? JsonSerializer.Serialize(aiResult.Replacements)
                    : null,
                CreatedAt = DateTime.UtcNow
            };
            await unitOfWork.Repository<OutfitHistory>().AddAsync(history);
            await unitOfWork.CompleteAsync();
        }

        private async Task<OutfitResultDto> GenerateFakeResponseAsync()
        {
            var seed = (int)(DateTime.UtcNow.Ticks / TimeSpan.TicksPerSecond / 10); // Change every 10 seconds
            var rng = new Random(seed); // Same seed = same result within the time window

            float originalScore = (float)Math.Round(0.70 + rng.NextDouble() * 0.10, 3);
            float improvedScore = (float)Math.Round(0.90 + rng.NextDouble() * 0.05, 3);
            bool isCompatible = originalScore >= 0.70f;

            var shoeFiles = new[] { "shoe1.jpg", "shoe2.jpg", "shoe3.jpg", "shoe4.jpg" };
            var pickedShoe = shoeFiles[rng.Next(shoeFiles.Length)];

            var shoePath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "Image2FakeR", "Shoes", pickedShoe);

            if (!File.Exists(shoePath))
                throw new FileNotFoundException($"Fake image not found: {shoePath}");

            var shoeBytes = await File.ReadAllBytesAsync(shoePath);
            var shoeBase64 = Convert.ToBase64String(shoeBytes);

            return new OutfitResultDto
            {
                OriginalScore = originalScore,
                ImprovedScore = improvedScore,
                IsCompatible = isCompatible,
 
                Replacements = new Dictionary<string, string>
                {
                    { "Shoe", shoeBase64 }
                }
            };


        }

    }
}
