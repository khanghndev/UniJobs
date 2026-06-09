using System.ComponentModel.DataAnnotations;

namespace HuitWorks.WebAPI.DTOs
{
    /// <summary>
    /// DTO cho feedback của user về recommendations
    /// </summary>
    public class RecommendationFeedbackDto
    {
        [Required]
        public string UserId { get; set; } = string.Empty;

        [Required]
        public string JobId { get; set; } = string.Empty;

        /// <summary>
        /// Loại feedback: "like", "dislike", "interested", "not_interested", "applied"
        /// </summary>
        [Required]
        public string FeedbackType { get; set; } = string.Empty;

        /// <summary>
        /// Lý do (optional)
        /// </summary>
        public string? Reason { get; set; }

        /// <summary>
        /// Rating từ 1-5 (optional)
        /// </summary>
        public int? Rating { get; set; }
    }

    /// <summary>
    /// DTO cho recommendation weights customization
    /// </summary>
    public class RecommendationWeightsDto
    {
        /// <summary>
        /// Weight cho skill matching (0.0 - 1.0)
        /// </summary>
        public double SkillWeight { get; set; } = 0.35;

        /// <summary>
        /// Weight cho salary fit (0.0 - 1.0)
        /// </summary>
        public double SalaryWeight { get; set; } = 0.15;

        /// <summary>
        /// Weight cho distance (0.0 - 1.0)
        /// </summary>
        public double DistanceWeight { get; set; } = 0.20;

        /// <summary>
        /// Weight cho schedule compatibility (0.0 - 1.0)
        /// </summary>
        public double ScheduleWeight { get; set; } = 0.20;

        /// <summary>
        /// Weight cho experience suitability (0.0 - 1.0)
        /// </summary>
        public double ExperienceWeight { get; set; } = 0.10;
    }

    /// <summary>
    /// DTO cho recommendation comparison
    /// </summary>
    public class JobComparisonDto
    {
        public List<string> JobIds { get; set; } = new();
        public string? UserId { get; set; }
    }

    /// <summary>
    /// Response cho recommendation comparison
    /// </summary>
    public class JobComparisonResponseDto
    {
        public List<ComparedJobDto> Jobs { get; set; } = new();
        public ComparisonSummaryDto Summary { get; set; } = new();
    }

    /// <summary>
    /// DTO cho một job trong comparison
    /// </summary>
    public class ComparedJobDto
    {
        public JobRecommendationDto Job { get; set; } = new();
        public JobRecommendationExplanationDto? Explanation { get; set; }
        public Dictionary<string, double> Scores { get; set; } = new();
        public double OverallScore { get; set; }
        public int Rank { get; set; }
    }

    /// <summary>
    /// Summary của comparison
    /// </summary>
    public class ComparisonSummaryDto
    {
        public string BestMatchJobId { get; set; } = string.Empty;
        public string BestSalaryJobId { get; set; } = string.Empty;
        public string ClosestJobId { get; set; } = string.Empty;
        public List<string> Recommendations { get; set; } = new();
    }

    /// <summary>
    /// DTO cho recommendation history
    /// </summary>
    public class RecommendationHistoryDto
    {
        public string Id { get; set; } = string.Empty;
        public string UserId { get; set; } = string.Empty;
        public string JobId { get; set; } = string.Empty;
        public DateTime RecommendedAt { get; set; }
        public double MatchScore { get; set; }
        public string? FeedbackType { get; set; }
        public DateTime? FeedbackAt { get; set; }
        public JobRecommendationDto? JobDetails { get; set; }
    }

    /// <summary>
    /// DTO cho recommendation statistics
    /// </summary>
    public class RecommendationStatsDto
    {
        public int TotalRecommendations { get; set; }
        public int ViewedCount { get; set; }
        public int LikedCount { get; set; }
        public int DislikedCount { get; set; }
        public int AppliedCount { get; set; }
        public double AverageMatchScore { get; set; }
        public Dictionary<string, int> TopSkills { get; set; } = new();
        public Dictionary<string, int> TopLocations { get; set; } = new();
        public List<RecommendationTrendDto> Trends { get; set; } = new();
    }

    /// <summary>
    /// DTO cho recommendation trends
    /// </summary>
    public class RecommendationTrendDto
    {
        public DateTime Date { get; set; }
        public int RecommendationCount { get; set; }
        public int ViewCount { get; set; }
        public int LikeCount { get; set; }
        public double AverageScore { get; set; }
    }
}

