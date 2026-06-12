using Domain.Models.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Persistance.Identity;
using Services.Abstractions.Dashboard;
using Shared.Dtos.OutfitDtos;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Persistance.Dashboard
{
    public class DashboardService : IDashboardService
    {
        private readonly UserManager<AppUser> _userManager;
        private readonly OutfitIdentityDbContext _context;

        public DashboardService(UserManager<AppUser> userManager, OutfitIdentityDbContext context)
        {
            _userManager = userManager;
            _context = context;
        }

        public async Task<DashboardAnalyticsDto> GetDashboardAnalyticsAsync()
        {
            var now = DateTime.UtcNow;
            var last24Hours = now.AddDays(-1);
            var last7Days = now.AddDays(-7);

            // 1. Total registered users
            var totalUsers = await _userManager.Users.CountAsync();

            // 2. Active users in the last 24 hours
            var activeUsers = await _context.OutfitHistories
                .Where(h => h.CreatedAt >= last24Hours)
                .Select(h => h.UserId)
                .Distinct()
                .CountAsync();

            // 3. Total analyze operations
            var totalAnalyzes = await _context.OutfitHistories.CountAsync();

            // 4. Analyzes in the last 24 hours
            var analyzes24h = await _context.OutfitHistories.CountAsync(h => h.CreatedAt >= last24Hours);

            // 5. Analyzes in the last 7 days
            var analyzes7d = await _context.OutfitHistories.CountAsync(h => h.CreatedAt >= last7Days);

            // 6. Average score BEFORE AI improvement
            var avgInitialScore = await _context.OutfitHistories
                .Where(h => h.OriginalScore > 0)
                .AverageAsync(h => (double?)h.OriginalScore) ?? 0.0;
            avgInitialScore = avgInitialScore * 100;

            // 7. Average score AFTER AI improvement
            var avgFinalScore = await _context.OutfitHistories
                .Where(h => h.OriginalScore > 0)
                .AverageAsync(h => (double?)(h.ImprovedScore ?? h.OriginalScore)) ?? 0.0;
            avgFinalScore = avgFinalScore * 100;

            // 8. Lowest initial score entered by a user
            var lowestInitialScore = await _context.OutfitHistories
                .Where(h => h.OriginalScore > 0)
                .MinAsync(h => (double?)h.OriginalScore) ?? 0.0;
            lowestInitialScore = lowestInitialScore * 100;

            // 9. Highest initial score entered by a user
            var highestInitialScore = await _context.OutfitHistories
                .Where(h => h.OriginalScore > 0)
                .MaxAsync(h => (double?)h.OriginalScore) ?? 0.0;
            highestInitialScore = highestInitialScore * 100;

            // 10. Average improvement rate
            var avgImprovement = await _context.OutfitHistories
                .Where(h => h.OriginalScore > 0 && h.ImprovedScore.HasValue)
                .AverageAsync(h => (double?)(h.ImprovedScore.Value - h.OriginalScore)) ?? 0.0;
            avgImprovement = avgImprovement * 100;

            // 11. Successful recommendations count
            var successfulCount = await _context.OutfitHistories
                .CountAsync(h => h.IsCompatible);

            // 12. Total saved outfits
            var totalSaved = await _context.UserSavedOutfits.CountAsync();

            // 13. Save rate percentage
            double saveRate = totalAnalyzes > 0 ? ((double)totalSaved / totalAnalyzes) * 100 : 0.0;

            // 14. Top 3 saved outfits
            var top3 = await _context.UserSavedOutfits
                .GroupBy(s => s.OutfitId)
                .Select(g => new TopSavedOutfitDto
                {
                    OutfitId = g.Key,
                    Title = g.FirstOrDefault().Outfit.Title,
                    ImageUrl = g.FirstOrDefault().Outfit.Images.FirstOrDefault() ?? string.Empty,
                    SavedCount = g.Count()
                })
                .OrderByDescending(x => x.SavedCount)
                .Take(3)
                .ToListAsync();

            return new DashboardAnalyticsDto
            {
                TotalUsers = totalUsers,
                ActiveUsersLast24Hours = activeUsers,
                TotalAnalyzeOperations = totalAnalyzes,
                AnalyzeCountLast24Hours = analyzes24h,
                AnalyzeCountLast7Days = analyzes7d,
                AverageInitialScore = Math.Round(avgInitialScore, 2),
                AverageFinalScore = Math.Round(avgFinalScore, 2),
                HighestInitialScore = Math.Round(highestInitialScore, 2),
                LowestInitialScore = Math.Round(lowestInitialScore, 2),
                AverageImprovementRate = Math.Round(avgImprovement, 2),
                SuccessfulRecommendationsCount = successfulCount,
                TotalSavedOutfits = totalSaved,
                SaveRate = Math.Round(saveRate, 2),
                Top3SavedOutfits = top3
            };
        }
    }
}
