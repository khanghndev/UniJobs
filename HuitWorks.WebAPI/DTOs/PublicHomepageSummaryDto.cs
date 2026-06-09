using System.Collections.Generic;

namespace HuitWorks.WebAPI.DTOs
{
    public class PublicHomepageSummaryDto
    {
        public List<string> TrendingSkills { get; set; } = new();
        public List<string> PopularLocations { get; set; } = new();
        public string Message { get; set; } = "Đăng nhập để xem gợi ý công việc cá nhân hóa";
        public int TotalJobs { get; set; }
        public int TotalCompanies { get; set; }
        public int TotalCandidates { get; set; }
        public double AverageRating { get; set; }
    }
}
