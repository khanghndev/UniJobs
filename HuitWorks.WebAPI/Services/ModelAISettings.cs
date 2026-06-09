namespace HuitWorks.WebAPI.Services
{
    public class ModelAISettings
    {
        public const string SectionName = "ModelAI";

        public string BaseUrl { get; set; } = "http://localhost:5002";

        public int TimeoutSeconds { get; set; } = 180;
    }
}
