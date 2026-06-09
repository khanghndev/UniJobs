using System.Text.Json.Serialization;

namespace HuitWorks.WebAPI.DTOs
{
    public class CvUrlRequestDto
    {
        [JsonPropertyName("url")]
        public string Url { get; set; } = string.Empty;

        [JsonPropertyName("top_k_jobs")]
        public int? TopKJobs { get; set; }
    }

    public class CvRecommendRequestDto : CvUrlRequestDto
    {
        [JsonPropertyName("top_k_skills")]
        public int? TopKSkills { get; set; }

        [JsonPropertyName("threshold")]
        public double? Threshold { get; set; }
    }

    public class CvTextRequestDto
    {
        [JsonPropertyName("text")]
        public string Text { get; set; } = string.Empty;

        [JsonPropertyName("top_k_jobs")]
        public int? TopKJobs { get; set; }
    }

    public class JobAddRequestDto
    {
        [JsonPropertyName("job_title")]
        public string JobTitle { get; set; } = string.Empty;

        [JsonPropertyName("job_industry")]
        public string JobIndustry { get; set; } = string.Empty;

        [JsonPropertyName("job_level")]
        public string JobLevel { get; set; } = string.Empty;

        [JsonPropertyName("job_location")]
        public string JobLocation { get; set; } = string.Empty;

        [JsonPropertyName("job_skills")]
        public string JobSkills { get; set; } = string.Empty;

        [JsonPropertyName("job_knowledge")]
        public string JobKnowledge { get; set; } = string.Empty;

        [JsonPropertyName("job_language")]
        public string JobLanguage { get; set; } = string.Empty;

        [JsonPropertyName("job_id")]
        public string JobId { get; set; } = string.Empty;

        [JsonPropertyName("job_text")]
        public string JobText { get; set; } = string.Empty;
    }

    public class CvAddRequestDto
    {
        [JsonPropertyName("cv_apply_job")]
        public string CvApplyJob { get; set; } = string.Empty;

        [JsonPropertyName("cv_industry")]
        public string CvIndustry { get; set; } = string.Empty;

        [JsonPropertyName("cv_level")]
        public string CvLevel { get; set; } = string.Empty;

        [JsonPropertyName("cv_location")]
        public string CvLocation { get; set; } = string.Empty;

        [JsonPropertyName("cv_skills")]
        public string CvSkills { get; set; } = string.Empty;

        [JsonPropertyName("cv_knowledge")]
        public string CvKnowledge { get; set; } = string.Empty;

        [JsonPropertyName("cv_languages")]
        public string CvLanguages { get; set; } = string.Empty;

        [JsonPropertyName("cv_id")]
        public string CvId { get; set; } = string.Empty;

        [JsonPropertyName("cv_text")]
        public string CvText { get; set; } = string.Empty;
    }
}
