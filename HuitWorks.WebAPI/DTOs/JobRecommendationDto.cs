using System.ComponentModel.DataAnnotations;

namespace HuitWorks.WebAPI.DTOs
{
    public class JobRecommendationDto
    {
        public string IdJobPost { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string? Requirements { get; set; } = string.Empty;
        public decimal? Salary { get; set; }
        public string Location { get; set; } = string.Empty;
        public decimal? Latitude { get; set; }
        public decimal? Longitude { get; set; }
        public string WorkType { get; set; } = string.Empty;
        public string ExperienceLevel { get; set; } = string.Empty;
        public string IdCompany { get; set; } = string.Empty;
        public DateTime? ApplicationDeadline { get; set; }
        public string? Benefits { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public int IsFeatured { get; set; }
        public string PostStatus { get; set; } = string.Empty;
        public CompanyDto? Company { get; set; }
        
        // Recommendation specific fields
        public double MatchScore { get; set; }
        public string MatchReason { get; set; } = string.Empty;
        public List<string> MatchedSkills { get; set; } = new List<string>();
        public double? DistanceKm { get; set; }
        
        // Explainable recommendation fields
        public JobRecommendationExplanationDto? Explanation { get; set; }
    }

    public class JobRecommendationRequestDto
    {
        [Required]
        public string UserId { get; set; } = string.Empty;
        public string? PreferredLocation { get; set; }
        public decimal? MaxDistanceKm { get; set; } = 50; // Default 50km radius
        public decimal? MinSalary { get; set; }
        public decimal? MaxSalary { get; set; }
        public string? PreferredWorkType { get; set; }
        public string? PreferredExperienceLevel { get; set; }
        public List<string>? PreferredSkills { get; set; }
        public int Limit { get; set; } = 10; // Default 10 recommendations
        
        // Advanced features
        public RecommendationWeightsDto? CustomWeights { get; set; }
        public bool EnableDiversity { get; set; } = true;
        public bool EnableFreshness { get; set; } = true;
        public double DiversityThreshold { get; set; } = 0.3;
    }

    public class PersonalizedHomepageDto
    {
        public List<JobRecommendationDto> RecommendedJobs { get; set; } = new List<JobRecommendationDto>();
        public List<JobPostingDto> FeaturedJobs { get; set; } = new List<JobPostingDto>();
        public List<CompanyDto> FeaturedCompanies { get; set; } = new List<CompanyDto>();
        public UserPreferenceDto? UserPreferences { get; set; }
        public List<string> TrendingSkills { get; set; } = new List<string>();
        public List<string> PopularLocations { get; set; } = new List<string>();
    }

    public class UserPreferenceDto
    {
        public string? PreferredLocation { get; set; }
        public List<string> Skills { get; set; } = new List<string>();
        public string? WorkPosition { get; set; }
        public int? ExperienceYears { get; set; }
        public decimal? ExpectedSalary { get; set; }
        public string? PreferredWorkType { get; set; }
    }

    public class SmartScheduleRecommendationRequestDto
    {
        [Required]
        public string UserId { get; set; } = string.Empty;
        public List<string>? PreferredScheduleTypes { get; set; }
        public List<string>? PreferredWorkingDays { get; set; }
        public double? PreferredMinHoursPerWeek { get; set; }
        public double? PreferredMaxHoursPerWeek { get; set; }
        public List<string>? PreferredAreas { get; set; }
        public List<string>? PreferredSkills { get; set; }
        public decimal? MaxDistanceKm { get; set; } = 30;
        public int ClusterCount { get; set; } = 3;
        public int TakePerCluster { get; set; } = 5;
        public string? AnchorLocation { get; set; }
        public bool IncludeFeaturedFirst { get; set; } = true;
    }

    public class SmartScheduleRecommendationResponseDto
    {
        public DateTime GeneratedAt { get; set; } = DateTime.UtcNow;
        public string Strategy { get; set; } = "schedule-skill-geo-hybrid";
        public List<SmartScheduleClusterDto> Clusters { get; set; } = new();
    }

    public class SmartScheduleClusterDto
    {
        public string ClusterId { get; set; } = string.Empty;
        public string Label { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public IReadOnlyList<double> Centroid { get; set; } = Array.Empty<double>();
        public List<SmartScheduleJobDto> Jobs { get; set; } = new();
    }

    public class SmartScheduleJobDto
    {
        public JobRecommendationDto Job { get; set; } = new();
        public double SkillScore { get; set; }
        public double ScheduleScore { get; set; }
        public double GeoScore { get; set; }
        public double FinalScore { get; set; }
        public double? DistanceKm { get; set; }
        public string? ScheduleSummary { get; set; }
    }
}
