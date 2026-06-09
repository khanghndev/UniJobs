using HuitWorks.WebAPI.Data;
using HuitWorks.WebAPI.DTOs;
using Microsoft.EntityFrameworkCore;

namespace HuitWorks.WebAPI.Services
{
    /// <summary>
    /// Service để phân tích CV và gợi ý công việc
    /// </summary>
    public class CvAnalysisService
    {
        private readonly JobConnectDbContext _context;
        private readonly IJobRecommendationService _jobRecommendationService;
        private readonly ILogger<CvAnalysisService> _logger;

        public CvAnalysisService(
            JobConnectDbContext context,
            IJobRecommendationService jobRecommendationService,
            ILogger<CvAnalysisService> logger)
        {
            _context = context;
            _jobRecommendationService = jobRecommendationService;
            _logger = logger;
        }

        /// <summary>
        /// Phân tích CV và gợi ý công việc
        /// </summary>
        public async Task<CvAnalysisResponseDto> AnalyzeCVAsync(CvAnalysisRequestDto request)
        {
            try
            {
                string cvText = string.Empty;

                // Lấy CV text
                if (!string.IsNullOrEmpty(request.CvText))
                {
                    cvText = request.CvText;
                }
                else
                {
                    // Nếu không có CvText, controller đã extract từ CvUrl trước khi gọi service này
                    throw new ArgumentException("Cần cung cấp CvText. Controller cần extract text từ CvUrl trước.");
                }

                if (string.IsNullOrWhiteSpace(cvText))
                {
                    throw new ArgumentException("CV text không được để trống");
                }

                // Extract skills từ CV text
                var extractedSkills = ExtractSkillsFromText(cvText);

                // Phân tích CV content
                var analysis = AnalyzeCVContent(cvText, extractedSkills);

                // Lấy gợi ý công việc dựa trên skills
                var recommendationRequest = new JobRecommendationRequestDto
                {
                    UserId = request.UserId,
                    PreferredSkills = extractedSkills,
                    Limit = 10
                };

                var recommendedJobs = await _jobRecommendationService.GetPersonalizedRecommendationsAsync(recommendationRequest);

                // Tạo suggested skills từ recommended jobs
                var suggestedSkills = GetSuggestedSkillsFromJobs(recommendedJobs, extractedSkills);

                return new CvAnalysisResponseDto
                {
                    CvText = cvText,
                    Strengths = analysis.Strengths,
                    Weaknesses = analysis.Weaknesses,
                    OverallAssessment = analysis.OverallAssessment,
                    SuggestedSkills = suggestedSkills,
                    RecommendedJobs = recommendedJobs,
                    Success = true
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi phân tích CV cho user {UserId}", request.UserId);
                return new CvAnalysisResponseDto
                {
                    Success = false,
                    ErrorMessage = ex.Message
                };
            }
        }

        /// <summary>
        /// Extract skills từ CV text
        /// </summary>
        private List<string> ExtractSkillsFromText(string cvText)
        {
            var commonSkills = new List<string>
            {
                "Flutter", "Dart", "React", "React Native", "JavaScript", "TypeScript",
                "Swift", "Kotlin", "Java", "Python", "C#", "C++", "PHP", "Node.js",
                "Angular", "Vue.js", "HTML", "CSS", "SQL", "MongoDB", "PostgreSQL",
                "Firebase", "AWS", "Docker", "Kubernetes", "Git", "REST API", "GraphQL",
                "UI/UX", "Figma", "Adobe XD", "Agile", "Scrum", "DevOps", "CI/CD",
                "Express.js", "Next.js", "Vue", "Svelte", "Redux", "MobX",
                "MySQL", "Redis", "Elasticsearch", "RabbitMQ", "Kafka",
                "TensorFlow", "PyTorch", "Machine Learning", "Deep Learning",
                "Microservices", "Serverless", "Lambda", "Azure", "GCP"
            };

            var extractedSkills = new List<string>();
            var lowerText = cvText.ToLower();

            foreach (var skill in commonSkills)
            {
                if (lowerText.Contains(skill.ToLower()))
                {
                    extractedSkills.Add(skill);
                }
            }

            return extractedSkills;
        }

        /// <summary>
        /// Phân tích nội dung CV
        /// </summary>
        private (string Strengths, string Weaknesses, string OverallAssessment) AnalyzeCVContent(
            string cvText, 
            List<string> extractedSkills)
        {
            var lowerText = cvText.ToLower();
            var strengths = new List<string>();
            var weaknesses = new List<string>();

            // Phân tích strengths
            if (extractedSkills.Count >= 5)
            {
                strengths.Add($"Có {extractedSkills.Count} kỹ năng kỹ thuật được xác định: {string.Join(", ", extractedSkills.Take(5))}");
            }
            else if (extractedSkills.Count > 0)
            {
                strengths.Add($"Có {extractedSkills.Count} kỹ năng kỹ thuật: {string.Join(", ", extractedSkills)}");
            }

            if (lowerText.Contains("kinh nghiệm") || lowerText.Contains("experience"))
            {
                strengths.Add("Có kinh nghiệm làm việc thực tế");
            }

            if (lowerText.Contains("dự án") || lowerText.Contains("project"))
            {
                strengths.Add("Có tham gia các dự án thực tế");
            }

            if (lowerText.Contains("bằng cấp") || lowerText.Contains("education") || lowerText.Contains("đại học"))
            {
                strengths.Add("Có trình độ học vấn");
            }

            // Phân tích weaknesses
            if (extractedSkills.Count < 3)
            {
                weaknesses.Add("Cần bổ sung thêm kỹ năng kỹ thuật");
            }

            if (!lowerText.Contains("kinh nghiệm") && !lowerText.Contains("experience"))
            {
                weaknesses.Add("Thiếu thông tin về kinh nghiệm làm việc");
            }

            if (!lowerText.Contains("dự án") && !lowerText.Contains("project"))
            {
                weaknesses.Add("Thiếu thông tin về các dự án đã tham gia");
            }

            // Overall assessment
            string overallAssessment;
            if (extractedSkills.Count >= 5)
            {
                overallAssessment = "CV của bạn thể hiện nền tảng kỹ thuật vững chắc với nhiều kỹ năng phù hợp. Bạn có cơ hội tốt để ứng tuyển vào các vị trí phù hợp.";
            }
            else if (extractedSkills.Count >= 3)
            {
                overallAssessment = "CV của bạn có những điểm mạnh về kỹ năng kỹ thuật. Để mở rộng cơ hội, bạn có thể cân nhắc phát triển thêm các kỹ năng liên quan.";
            }
            else
            {
                overallAssessment = "CV của bạn cần bổ sung thêm thông tin về kỹ năng và kinh nghiệm để tăng cơ hội được tuyển dụng.";
            }

            return (
                Strengths: strengths.Count > 0 ? string.Join("\n• ", strengths) : "Đang phân tích...",
                Weaknesses: weaknesses.Count > 0 ? string.Join("\n• ", weaknesses) : "Không có điểm cần cải thiện đáng kể.",
                OverallAssessment: overallAssessment
            );
        }

        /// <summary>
        /// Lấy suggested skills từ recommended jobs
        /// </summary>
        private List<string> GetSuggestedSkillsFromJobs(
            List<JobRecommendationDto> recommendedJobs, 
            List<string> existingSkills)
        {
            var suggestedSkills = new List<string>();
            var skillFrequency = new Dictionary<string, int>();

            foreach (var job in recommendedJobs.Take(10))
            {
                if (!string.IsNullOrEmpty(job.Requirements))
                {
                    var reqLower = job.Requirements.ToLower();
                    var commonSkills = new[] { "Flutter", "React", "Node.js", "Python", "AWS", "Docker", "Kubernetes", "MongoDB", "PostgreSQL" };

                    foreach (var skill in commonSkills)
                    {
                        if (reqLower.Contains(skill.ToLower()) && 
                            !existingSkills.Contains(skill) &&
                            !suggestedSkills.Contains(skill))
                        {
                            if (!skillFrequency.ContainsKey(skill))
                                skillFrequency[skill] = 0;
                            skillFrequency[skill]++;
                        }
                    }
                }
            }

            // Sắp xếp theo tần suất xuất hiện
            var sortedSkills = skillFrequency
                .OrderByDescending(kvp => kvp.Value)
                .Select(kvp => kvp.Key)
                .Take(5)
                .ToList();

            return sortedSkills;
        }
    }
}

