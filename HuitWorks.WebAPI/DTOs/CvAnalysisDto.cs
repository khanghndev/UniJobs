using System.ComponentModel.DataAnnotations;

namespace HuitWorks.WebAPI.DTOs
{
    /// <summary>
    /// DTO cho request phân tích CV
    /// </summary>
    public class CvAnalysisRequestDto
    {
        [Required]
        public string UserId { get; set; } = string.Empty;
        
        /// <summary>
        /// URL của CV (nếu phân tích CV đã lưu)
        /// </summary>
        public string? CvUrl { get; set; }
        
        /// <summary>
        /// Text content của CV (nếu đã extract text)
        /// </summary>
        public string? CvText { get; set; }
    }

    /// <summary>
    /// DTO cho response extract text từ PDF
    /// </summary>
    public class ExtractPdfTextResponseDto
    {
        public string ExtractedText { get; set; } = string.Empty;
        public int PageCount { get; set; }
        public bool Success { get; set; }
        public string? ErrorMessage { get; set; }
    }

    /// <summary>
    /// DTO cho response phân tích CV
    /// </summary>
    public class CvAnalysisResponseDto
    {
        public string CvText { get; set; } = string.Empty;
        public string? Strengths { get; set; }
        public string? Weaknesses { get; set; }
        public string? OverallAssessment { get; set; }
        public List<string> SuggestedSkills { get; set; } = new List<string>();
        public List<JobRecommendationDto> RecommendedJobs { get; set; } = new List<JobRecommendationDto>();
        public bool Success { get; set; }
        public string? ErrorMessage { get; set; }
    }
}

