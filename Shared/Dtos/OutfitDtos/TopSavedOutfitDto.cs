using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Shared.Dtos.OutfitDtos
{
    public class TopSavedOutfitDto
    {
        public int OutfitId { get; set; }
        public string Title { get; set; }
        public string ImageUrl { get; set; }
        public int SavedCount { get; set; }
    }
}
