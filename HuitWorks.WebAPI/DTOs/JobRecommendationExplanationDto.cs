namespace HuitWorks.WebAPI.DTOs
{
    /// <summary>
    /// DTO chứa thông tin giải thích chi tiết về độ phù hợp của công việc
    /// </summary>
    public class JobRecommendationExplanationDto
    {
        /// <summary>
        /// Tổng điểm phù hợp (0.0 - 1.0)
        /// </summary>
        public double OverallMatchScore { get; set; }

        /// <summary>
        /// Tổng phần trăm phù hợp (0 - 100)
        /// </summary>
        public double OverallMatchPercentage => Math.Round(OverallMatchScore * 100, 1);

        /// <summary>
        /// Giải thích về kỹ năng
        /// </summary>
        public SkillMatchExplanationDto SkillMatch { get; set; } = new();

        /// <summary>
        /// Giải thích về mức lương
        /// </summary>
        public SalaryFitExplanationDto SalaryFit { get; set; } = new();

        /// <summary>
        /// Giải thích về khoảng cách
        /// </summary>
        public DistanceProximityExplanationDto DistanceProximity { get; set; } = new();

        /// <summary>
        /// Giải thích về lịch làm việc
        /// </summary>
        public ScheduleCompatibilityExplanationDto ScheduleCompatibility { get; set; } = new();

        /// <summary>
        /// Giải thích về kinh nghiệm
        /// </summary>
        public ExperienceSuitabilityExplanationDto ExperienceSuitability { get; set; } = new();

        /// <summary>
        /// Danh sách các câu giải thích ngắn gọn, dễ hiểu
        /// </summary>
        public List<string> HumanReadableExplanations { get; set; } = new();

        /// <summary>
        /// Câu giải thích tổng hợp chính
        /// </summary>
        public string SummaryExplanation { get; set; } = string.Empty;
    }

    /// <summary>
    /// Giải thích về độ phù hợp kỹ năng
    /// </summary>
    public class SkillMatchExplanationDto
    {
        /// <summary>
        /// Điểm phù hợp kỹ năng (0.0 - 1.0)
        /// </summary>
        public double Score { get; set; }

        /// <summary>
        /// Phần trăm kỹ năng khớp (0 - 100)
        /// </summary>
        public double MatchPercentage => Math.Round(Score * 100, 1);

        /// <summary>
        /// Số kỹ năng khớp
        /// </summary>
        public int MatchedSkillsCount { get; set; }

        /// <summary>
        /// Tổng số kỹ năng yêu cầu
        /// </summary>
        public int TotalRequiredSkills { get; set; }

        /// <summary>
        /// Danh sách kỹ năng khớp
        /// </summary>
        public List<string> MatchedSkills { get; set; } = new();

        /// <summary>
        /// Danh sách kỹ năng còn thiếu
        /// </summary>
        public List<string> MissingSkills { get; set; } = new();

        /// <summary>
        /// Câu giải thích dễ hiểu
        /// </summary>
        public string Explanation { get; set; } = string.Empty;
    }

    /// <summary>
    /// Giải thích về độ phù hợp mức lương
    /// </summary>
    public class SalaryFitExplanationDto
    {
        /// <summary>
        /// Điểm phù hợp lương (0.0 - 1.0)
        /// </summary>
        public double Score { get; set; }

        /// <summary>
        /// Mức lương công việc
        /// </summary>
        public decimal? JobSalary { get; set; }

        /// <summary>
        /// Mức lương mong đợi của ứng viên
        /// </summary>
        public decimal? ExpectedSalary { get; set; }

        /// <summary>
        /// Phần trăm so với lương mong đợi (nếu có)
        /// </summary>
        public double? SalaryPercentage { get; set; }

        /// <summary>
        /// Câu giải thích dễ hiểu
        /// </summary>
        public string Explanation { get; set; } = string.Empty;

        /// <summary>
        /// Trạng thái: "above", "within", "below", "unknown"
        /// </summary>
        public string Status { get; set; } = "unknown";
    }

    /// <summary>
    /// Giải thích về khoảng cách địa lý
    /// </summary>
    public class DistanceProximityExplanationDto
    {
        /// <summary>
        /// Điểm phù hợp khoảng cách (0.0 - 1.0)
        /// </summary>
        public double Score { get; set; }

        /// <summary>
        /// Khoảng cách tính bằng km
        /// </summary>
        public double? DistanceKm { get; set; }

        /// <summary>
        /// Địa chỉ ứng viên
        /// </summary>
        public string? UserLocation { get; set; }

        /// <summary>
        /// Địa chỉ công việc
        /// </summary>
        public string? JobLocation { get; set; }

        /// <summary>
        /// Câu giải thích dễ hiểu
        /// </summary>
        public string Explanation { get; set; } = string.Empty;

        /// <summary>
        /// Mức độ gần: "very_close", "close", "moderate", "far", "unknown"
        /// </summary>
        public string ProximityLevel { get; set; } = "unknown";
    }

    /// <summary>
    /// Giải thích về độ tương thích lịch làm việc
    /// </summary>
    public class ScheduleCompatibilityExplanationDto
    {
        /// <summary>
        /// Điểm phù hợp lịch làm việc (0.0 - 1.0)
        /// </summary>
        public double Score { get; set; }

        /// <summary>
        /// Loại công việc (Full-time, Part-time, etc.)
        /// </summary>
        public string? WorkType { get; set; }

        /// <summary>
        /// Lịch làm việc
        /// </summary>
        public string? WorkSchedule { get; set; }

        /// <summary>
        /// Số giờ làm việc mỗi tuần
        /// </summary>
        public double? HoursPerWeek { get; set; }

        /// <summary>
        /// Số giờ mong đợi của ứng viên
        /// </summary>
        public double? PreferredHoursPerWeek { get; set; }

        /// <summary>
        /// Có linh hoạt không
        /// </summary>
        public bool IsFlexible { get; set; }

        /// <summary>
        /// Câu giải thích dễ hiểu
        /// </summary>
        public string Explanation { get; set; } = string.Empty;

        /// <summary>
        /// Mức độ tương thích: "perfect", "good", "moderate", "poor", "unknown"
        /// </summary>
        public string CompatibilityLevel { get; set; } = "unknown";
    }

    /// <summary>
    /// Giải thích về độ phù hợp kinh nghiệm
    /// </summary>
    public class ExperienceSuitabilityExplanationDto
    {
        /// <summary>
        /// Điểm phù hợp kinh nghiệm (0.0 - 1.0)
        /// </summary>
        public double Score { get; set; }

        /// <summary>
        /// Số năm kinh nghiệm của ứng viên
        /// </summary>
        public int? CandidateExperienceYears { get; set; }

        /// <summary>
        /// Mức độ kinh nghiệm yêu cầu
        /// </summary>
        public string? RequiredExperienceLevel { get; set; }

        /// <summary>
        /// Câu giải thích dễ hiểu
        /// </summary>
        public string Explanation { get; set; } = string.Empty;

        /// <summary>
        /// Mức độ phù hợp: "perfect", "suitable", "acceptable", "challenging", "unknown"
        /// </summary>
        public string SuitabilityLevel { get; set; } = "unknown";
    }
}

