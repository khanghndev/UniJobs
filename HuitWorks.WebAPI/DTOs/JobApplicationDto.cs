using HuitWorks.WebAPI.Models;
using System;
using System.ComponentModel.DataAnnotations;

namespace HuitWorks.WebAPI.DTOs
{
    public class JobApplicationDto
    {
        public string IdJobPost { get; set; } = null!;
        public string IdUser { get; set; } = null!;
        public string? CvFileUrl { get; set; }
        public string? CoverLetter { get; set; }
        public string ApplicationStatus { get; set; } = null!;
        public DateTime SubmittedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        
        // Các trường mới cho ứng viên ứng tuyển công việc linh hoạt
        public decimal? ProposedRate { get; set; }
        public int? AvailableHoursPerWeek { get; set; }
        public string? AvailableDays { get; set; }
        
        public JobPosting? JobPosting { get; set; } = null;
    }

    public class CreateJobApplicationDto
    {
        // Không cho client cung cấp IdJobApp, SubmittedAt, UpdatedAt
        [Required(ErrorMessage = "IdJobPost là bắt buộc.")]
        public string IdJobPost { get; set; } = null!;

        [Required(ErrorMessage = "IdUser là bắt buộc.")]
        public string IdUser { get; set; } = null!;

        public string? CvFileUrl { get; set; }

        public string? CoverLetter { get; set; }

        [Required(ErrorMessage = "ApplicationStatus là bắt buộc.")]
        public string ApplicationStatus { get; set; } = null!;

        // Các trường mới cho ứng viên ứng tuyển công việc linh hoạt
        [Range(0, double.MaxValue, ErrorMessage = "Mức lương đề xuất phải >= 0.")]
        public decimal? ProposedRate { get; set; }

        [Range(0, 168, ErrorMessage = "Số giờ/tuần phải từ 0 đến 168.")]
        public int? AvailableHoursPerWeek { get; set; }

        [StringLength(100)]
        public string? AvailableDays { get; set; }
    }

    public class UpdateJobApplicationDto
    {
        public string? CvFileUrl { get; set; }

        public string? CoverLetter { get; set; }

        [Required(ErrorMessage = "ApplicationStatus là bắt buộc.")]
        public string ApplicationStatus { get; set; } = null!;

        // Các trường mới cho ứng viên ứng tuyển công việc linh hoạt
        [Range(0, double.MaxValue)]
        public decimal? ProposedRate { get; set; }

        [Range(0, 168)]
        public int? AvailableHoursPerWeek { get; set; }

        [StringLength(100)]
        public string? AvailableDays { get; set; }
    }
}
