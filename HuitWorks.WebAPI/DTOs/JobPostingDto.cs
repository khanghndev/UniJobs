// DTOs/JobPostingDto.cs
using System;
using System.ComponentModel.DataAnnotations;

namespace HuitWorks.WebAPI.DTOs
{
    public class JobPostingDto
    {
        public string IdJobPost { get; set; } = null!;
        public string Title { get; set; } = null!;
        public string Description { get; set; } = null!;
        public string? Requirements { get; set; } // Cho phép null
        public decimal? Salary { get; set; }
        public string Location { get; set; } = null!;
        public decimal? Latitude { get; set; }   // Thêm Latitude
        public decimal? Longitude { get; set; }  // Thêm Longitude
        public string WorkType { get; set; } = null!;
        public string ExperienceLevel { get; set; } = null!;
        public string? IdCompany { get; set; } // Cho phép NULL để hỗ trợ cá nhân đăng tin
        public string? IdUser { get; set; } // Người đăng tin tuyển dụng (HR)
        public DateTime? ApplicationDeadline { get; set; }
        public string? Benefits { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        public int IsFeatured { get; set; }
        public string PostStatus { get; set; } = null!;
        public CompanyDto? Company { get; set; } // Thêm Company DTO nếu muốn trả về thông tin công ty
        public UserDto? User { get; set; } // Thông tin người đăng tin
        
        // Các trường mới cho việc làm linh hoạt
        public string? IdCategory { get; set; }
        public string? JobCategory { get; set; }
        public string UrgencyLevel { get; set; } = "normal";
        public string? WorkSchedule { get; set; }
        public int? MinHoursPerWeek { get; set; }
        public int? MaxHoursPerWeek { get; set; }
        public int? WorkDaysPerWeek { get; set; }
        public string? ProjectDuration { get; set; }
        public DateTime? SeasonalStartDate { get; set; }
        public DateTime? SeasonalEndDate { get; set; }
        public decimal? HourlyRate { get; set; }
        public decimal? DailyRate { get; set; }
        public decimal? ProjectBudget { get; set; }
        public bool IsSeasonal { get; set; }
        public bool IsUrgent { get; set; }
        
        public JobCategoryDto? Category { get; set; }
        public List<JobWorkScheduleDto>? WorkSchedules { get; set; }
        public List<JobSkillDto>? Skills { get; set; }
    }

    public class CreateJobPostingDto
    {
        [Required(ErrorMessage = "Title là bắt buộc.")]
        [StringLength(100, ErrorMessage = "Tiêu đề không được vượt quá 100 ký tự.")] // Giới hạn độ dài
        public string Title { get; set; } = null!;

        [Required(ErrorMessage = "Description là bắt buộc.")]
        public string Description { get; set; } = null!;

        public string? Requirements { get; set; }

        [Range(0, double.MaxValue, ErrorMessage = "Salary phải >= 0.")]
        public decimal? Salary { get; set; }

        [Required(ErrorMessage = "Location là bắt buộc.")]
        [StringLength(255, ErrorMessage = "Địa điểm không được vượt quá 255 ký tự.")]
        public string Location { get; set; } = null!;

        public decimal? Latitude { get; set; }
        public decimal? Longitude { get; set; }

        [Required(ErrorMessage = "WorkType là bắt buộc.")]
        [StringLength(50)]
        public string WorkType { get; set; } = null!;

        [Required(ErrorMessage = "ExperienceLevel là bắt buộc.")]
        [StringLength(50)]
        public string ExperienceLevel { get; set; } = null!;

        [StringLength(64)] // Không bắt buộc nữa vì có thể là cá nhân
        public string? IdCompany { get; set; }

        [StringLength(64)]
        public string? IdUser { get; set; } // Người đăng tin tuyển dụng (HR)

        public DateTime? ApplicationDeadline { get; set; }

        public string? Benefits { get; set; }

        // Các trường mới cho việc làm linh hoạt
        [StringLength(64)]
        public string? IdCategory { get; set; }

        [StringLength(100)]
        public string? JobCategory { get; set; }

        [RegularExpression("^(normal|urgent|asap)$")]
        public string UrgencyLevel { get; set; } = "normal";

        [StringLength(50)]
        public string? WorkSchedule { get; set; }

        [Range(0, 168, ErrorMessage = "Số giờ/tuần phải từ 0 đến 168.")]
        public int? MinHoursPerWeek { get; set; }

        [Range(0, 168, ErrorMessage = "Số giờ/tuần phải từ 0 đến 168.")]
        public int? MaxHoursPerWeek { get; set; }

        [Range(1, 7, ErrorMessage = "Số ngày/tuần phải từ 1 đến 7.")]
        public int? WorkDaysPerWeek { get; set; }

        [StringLength(100)]
        public string? ProjectDuration { get; set; }

        public DateTime? SeasonalStartDate { get; set; }
        public DateTime? SeasonalEndDate { get; set; }

        [Range(0, double.MaxValue, ErrorMessage = "Mức lương theo giờ phải >= 0.")]
        public decimal? HourlyRate { get; set; }

        [Range(0, double.MaxValue, ErrorMessage = "Mức lương theo ngày phải >= 0.")]
        public decimal? DailyRate { get; set; }

        [Range(0, double.MaxValue, ErrorMessage = "Ngân sách dự án phải >= 0.")]
        public decimal? ProjectBudget { get; set; }

        public bool IsSeasonal { get; set; }
        public bool IsUrgent { get; set; }

        public List<string>? Skills { get; set; }
    }

    public class UpdateJobPostingDto
    {
        [StringLength(100, ErrorMessage = "Tiêu đề không được vượt quá 100 ký tự.")]
        public string? Title { get; set; }

        public string? Description { get; set; }
        public string? Requirements { get; set; }

        [Range(0, double.MaxValue, ErrorMessage = "Salary phải >= 0.")]
        public decimal? Salary { get; set; }

        [StringLength(255, ErrorMessage = "Địa điểm không được vượt quá 255 ký tự.")]
        public string? Location { get; set; } // Địa chỉ đầy đủ dạng text

        public decimal? Latitude { get; set; }
        public decimal? Longitude { get; set; }

        [StringLength(50)]
        public string? WorkType { get; set; }

        [StringLength(50, ErrorMessage = "Trình độ kinh nghiệm không được vượt quá 50 ký tự.")]
        public string? ExperienceLevel { get; set; }

        [StringLength(64, ErrorMessage = "IdCompany không được vượt quá 64 ký tự.")]
        public string? IdCompany { get; set; }

        public DateTime? ApplicationDeadline { get; set; }
        public string? Benefits { get; set; }

        [RegularExpression("^(open|closed|waiting|editing)$", ErrorMessage = "PostStatus chỉ nhận các giá trị: open, closed, waiting, editing.")]
        public string? PostStatus { get; set; }

        // Các trường mới cho việc làm linh hoạt
        [StringLength(64)]
        public string? IdCategory { get; set; }

        [StringLength(100)]
        public string? JobCategory { get; set; }

        [RegularExpression("^(normal|urgent|asap)$")]
        public string? UrgencyLevel { get; set; }

        [StringLength(50)]
        public string? WorkSchedule { get; set; }

        [Range(0, 168)]
        public int? MinHoursPerWeek { get; set; }

        [Range(0, 168)]
        public int? MaxHoursPerWeek { get; set; }

        [Range(1, 7)]
        public int? WorkDaysPerWeek { get; set; }

        [StringLength(100)]
        public string? ProjectDuration { get; set; }

        public DateTime? SeasonalStartDate { get; set; }
        public DateTime? SeasonalEndDate { get; set; }

        [Range(0, double.MaxValue)]
        public decimal? HourlyRate { get; set; }

        [Range(0, double.MaxValue)]
        public decimal? DailyRate { get; set; }

        [Range(0, double.MaxValue)]
        public decimal? ProjectBudget { get; set; }

        public bool? IsSeasonal { get; set; }
        public bool? IsUrgent { get; set; }

        public List<string>? Skills { get; set; }
    }

    // DTOs for spatial queries
    public class NearbyJobsRequestDto
    {
        [Required(ErrorMessage = "Latitude là bắt buộc.")]
        [Range(-90, 90, ErrorMessage = "Latitude phải nằm trong khoảng -90 đến 90.")]
        public decimal Latitude { get; set; }

        [Required(ErrorMessage = "Longitude là bắt buộc.")]
        [Range(-180, 180, ErrorMessage = "Longitude phải nằm trong khoảng -180 đến 180.")]
        public decimal Longitude { get; set; }

        [Required(ErrorMessage = "Radius là bắt buộc.")]
        [Range(0.1, 100, ErrorMessage = "Radius phải nằm trong khoảng 0.1 đến 100 km.")]
        public decimal RadiusKm { get; set; } = 10; // Default 10km radius

        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 20;
    }

    public class AreaJobsRequestDto
    {
        [Required(ErrorMessage = "Polygon coordinates are required.")]
        [MinLength(3, ErrorMessage = "Polygon phải có ít nhất 3 điểm.")]
        public List<PointDto> Polygon { get; set; } = new();
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 20;
    }

    public class PointDto
    {
        [Required(ErrorMessage = "Latitude là bắt buộc.")]
        [Range(-90, 90, ErrorMessage = "Latitude phải nằm trong khoảng -90 đến 90.")]
        public decimal Latitude { get; set; }

        [Required(ErrorMessage = "Longitude là bắt buộc.")]
        [Range(-180, 180, ErrorMessage = "Longitude phải nằm trong khoảng -180 đến 180.")]
        public decimal Longitude { get; set; }
    }

    public class JobPostingWithDistanceDto : JobPostingDto
    {
        public decimal? DistanceKm { get; set; }
    }

    // DTOs cho các bảng mới
    public class JobCategoryDto
    {
        public string IdCategory { get; set; } = null!;
        public string CategoryName { get; set; } = null!;
        public string CategoryCode { get; set; } = null!;
        public string? Description { get; set; }
        public string? Icon { get; set; }
        public bool IsActive { get; set; }
        public int DisplayOrder { get; set; }
    }

    public class JobWorkScheduleDto
    {
        public string IdSchedule { get; set; } = null!;
        public string IdJobPost { get; set; } = null!;
        public string ScheduleType { get; set; } = null!;
        public TimeSpan? StartTime { get; set; }
        public TimeSpan? EndTime { get; set; }
        public string? WorkingDays { get; set; }
        public decimal? HoursPerDay { get; set; }
        public int? DaysPerWeek { get; set; }
        public bool IsFlexible { get; set; }
        public string? Notes { get; set; }
    }

    public class JobSkillDto
    {
        public string IdJobPost { get; set; } = null!;
        public string SkillName { get; set; } = null!;
        public string SkillLevel { get; set; } = "basic";
        public bool IsRequired { get; set; }
    }
}
