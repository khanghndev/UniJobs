using HuitWorks.WebAPI.DTOs;

namespace HuitWorks.WebAPI.Services
{
    public interface IJobRecommendationService
    {
        Task<List<JobRecommendationDto>> GetPersonalizedRecommendationsAsync(JobRecommendationRequestDto request);
        Task<PersonalizedHomepageDto> GetPersonalizedHomepageDataAsync(string userId);
        Task<List<string>> GetTrendingSkillsAsync(int limit = 10, string? industry = null);
        Task<List<string>> GetPopularLocationsAsync(int limit = 10, string? industry = null);
        Task<double> CalculateJobMatchScoreAsync(string userId, string jobId);
        Task<SmartScheduleRecommendationResponseDto> GetScheduleAwareRecommendationsAsync(SmartScheduleRecommendationRequestDto request);
        Task<PublicHomepageSummaryDto> GetPublicHomepageSummaryAsync();
        Task<PublicHomepageSummaryDto> GetPublicHomepageCountsAsync();
        Task<PersonalizedHomepageDto> GetPersonalizedHomepageLiteAsync(string userId, int jobTake = 100, int companyTake = 100);
        
        // Advanced features
        Task<bool> SubmitRecommendationFeedbackAsync(RecommendationFeedbackDto feedback);
        Task<JobComparisonResponseDto> CompareJobsAsync(JobComparisonDto request);
        Task<List<RecommendationHistoryDto>> GetRecommendationHistoryAsync(string userId, int limit = 50);
        Task<RecommendationStatsDto> GetRecommendationStatsAsync(string userId);
        Task<JobRecommendationDto?> GetRecommendedJobDetailsAsync(string userId, string jobId);
    }
}
