namespace HuitWorks.WebAPI.Services
{
    public interface IModelAIService
    {
        Task<string> GetHealthAsync(CancellationToken cancellationToken = default);
        Task<string> RecommendSkillsAsync(object payload, CancellationToken cancellationToken = default);
        Task<string> MatchCvAsync(object payload, CancellationToken cancellationToken = default);
        Task<string> MatchJobAsync(object payload, CancellationToken cancellationToken = default);
        Task<string> AddJobAsync(object payload, CancellationToken cancellationToken = default);
        Task<string> AddCvAsync(object payload, CancellationToken cancellationToken = default);
    }
}
