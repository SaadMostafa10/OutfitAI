using Shared.Dtos.OutfitDtos;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Services.Abstractions.Dashboard
{
    public interface IDashboardService
    {
        Task<DashboardAnalyticsDto> GetDashboardAnalyticsAsync();
    }
}
