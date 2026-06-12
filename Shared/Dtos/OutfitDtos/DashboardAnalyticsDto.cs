using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Shared.Dtos.OutfitDtos
{
    public class DashboardAnalyticsDto
    {
        public int TotalUsers { get; set; }
        public int ActiveUsersLast24Hours { get; set; }

        public int TotalAnalyzeOperations { get; set; }
        public int AnalyzeCountLast24Hours { get; set; }
        public int AnalyzeCountLast7Days { get; set; }

        public double AverageInitialScore { get; set; }
        public double AverageFinalScore { get; set; }
        public double HighestInitialScore { get; set; }
        public double LowestInitialScore { get; set; }
        public double AverageImprovementRate { get; set; }

        public int SuccessfulRecommendationsCount { get; set; }
        public int TotalSavedOutfits { get; set; }
        public double SaveRate { get; set; }

        public List<TopSavedOutfitDto> Top3SavedOutfits { get; set; } = new();
    }
}
