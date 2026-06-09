// File: Models/JobPosting.cs
using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HuitWorks.WebAPI.Models
{
    [Table("jobPosting")]
    public class JobPosting
    {
        [Key]
        [Column("idJobPost")]
        [StringLength(64)]
        public string IdJobPost { get; set; } = null!;

        [Column("title")]
        [StringLength(255)] // Nên giảm xuống 100-150 nếu database definition là VARCHAR(100)
        public string? Title { get; set; }

        [Column("description", TypeName = "TEXT")]
        public string? Description { get; set; }

        [Column("requirements", TypeName = "TEXT")]
        public string? Requirements { get; set; }

        [Column("salary", TypeName = "DECIMAL(18,2)")] // Giữ nguyên, tốt
        public decimal? Salary { get; set; } // Cho phép nullable nếu salary có thể không có

        [Column("location")]
        [StringLength(255)]
        public string? Location { get; set; } // Địa chỉ đầy đủ dưới dạng text

        // Sửa đổi cho latitude và longitude
        [Column("latitude", TypeName = "DECIMAL(10,8)")] // Định nghĩa kiểu dữ liệu SQL chính xác
        public decimal? Latitude { get; set; } // Cho phép nullable, đổi tên thành PascalCase

        [Column("longitude", TypeName = "DECIMAL(11,8)")] // Định nghĩa kiểu dữ liệu SQL chính xác
        public decimal? Longitude { get; set; } // Cho phép nullable, đổi tên thành PascalCase

        [Column("workType")]
        [StringLength(50)]
        public string? WorkType { get; set; }

        [Column("experienceLevel")]
        [StringLength(50)]
        public string? ExperienceLevel { get; set; }

        [Column("idCompany")]
        [StringLength(64)]
        public string? IdCompany { get; set; } // Cho phép NULL để hỗ trợ cá nhân đăng tin

        [Column("idUser")]
        [StringLength(64)]
        public string? IdUser { get; set; } // Người đăng tin tuyển dụng (HR)

        [Column("applicationDeadline")] // Cho phép nullable nếu hạn chót có thể không bắt buộc
        public DateTime? ApplicationDeadline { get; set; }

        [Column("benefits", TypeName = "TEXT")]
        public string? Benefits { get; set; }

        [Required]
        [Column("createdAt")]
        public DateTime CreatedAt { get; set; }

        [Required]
        [Column("updatedAt")]
        public DateTime UpdatedAt { get; set; }

        [Column("postStatus")]
        [StringLength(20)]
        public string? PostStatus { get; set; }

        [Required]
        [Column("isFeatured")]
        public int IsFeatured { get; set; } // Hoặc bool IsFeatured { get; set; } nếu database hỗ trợ BIT/BOOLEAN

        // Các trường mới cho việc làm linh hoạt
        [Column("idCategory")]
        [StringLength(64)]
        public string? IdCategory { get; set; }

        [Column("jobCategory")]
        [StringLength(100)]
        public string? JobCategory { get; set; }

        [Column("urgencyLevel")]
        [StringLength(20)]
        public string? UrgencyLevel { get; set; } = "normal";

        [Column("workSchedule")]
        [StringLength(50)]
        public string? WorkSchedule { get; set; }

        [Column("minHoursPerWeek")]
        public int? MinHoursPerWeek { get; set; }

        [Column("maxHoursPerWeek")]
        public int? MaxHoursPerWeek { get; set; }

        [Column("workDaysPerWeek")]
        public int? WorkDaysPerWeek { get; set; }

        [Column("projectDuration")]
        [StringLength(100)]
        public string? ProjectDuration { get; set; }

        [Column("seasonalStartDate")]
        public DateTime? SeasonalStartDate { get; set; }

        [Column("seasonalEndDate")]
        public DateTime? SeasonalEndDate { get; set; }

        [Column("hourlyRate", TypeName = "DECIMAL(15,2)")]
        public decimal? HourlyRate { get; set; }

        [Column("dailyRate", TypeName = "DECIMAL(15,2)")]
        public decimal? DailyRate { get; set; }

        [Column("projectBudget", TypeName = "DECIMAL(15,2)")]
        public decimal? ProjectBudget { get; set; }

        [Column("isSeasonal")]
        public bool IsSeasonal { get; set; }

        [Column("isUrgent")]
        public bool IsUrgent { get; set; }

        // Navigation properties
        [ForeignKey(nameof(IdCompany))]
        public Company? Company { get; set; }

        [ForeignKey(nameof(IdUser))]
        public User? User { get; set; }

        [ForeignKey(nameof(IdCategory))]
        public JobCategory? Category { get; set; }

        public ICollection<JobWorkSchedule>? WorkSchedules { get; set; }
        public ICollection<JobSkill>? Skills { get; set; }
    }
}
