namespace HuitWorks.WebAPI.DTOs
{
    /// <summary>
    /// DTO cho recommendation settings với weights tùy chỉnh
    /// </summary>
    public class RecommendationSettingsDto
    {
        public string UserId { get; set; } = string.Empty;
        public RecommendationWeightsDto Weights { get; set; } = new();
        
        /// <summary>
        /// Enable diversity scoring
        /// </summary>
        public bool EnableDiversity { get; set; } = true;
        
        /// <summary>
        /// Enable freshness scoring (ưu tiên jobs mới)
        /// </summary>
        public bool EnableFreshness { get; set; } = true;
        
        /// <summary>
        /// Diversity threshold (0.0 - 1.0) - càng cao càng đa dạng
        /// </summary>
        public double DiversityThreshold { get; set; } = 0.3;
        
        /// <summary>
        /// Freshness weight (0.0 - 1.0) - trọng số cho jobs mới
        /// </summary>
        public double FreshnessWeight { get; set; } = 0.1;
    }
}

