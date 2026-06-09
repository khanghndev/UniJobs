using System;
using System.ComponentModel.DataAnnotations;

namespace HuitWorks.WebAPI.DTOs
{
    public class ReportDto
    {
        public string ReportId { get; set; } = null!;
        public string UserId { get; set; } = null!;
        public string TargetType { get; set; } = null!;
        public string TargetId { get; set; } = null!;
        public int ReportTypeId { get; set; }
        public string? Title { get; set; }
        public string? Content { get; set; }
        public string Status { get; set; } = null!;
        public string? Severity { get; set; }
        public string EvidenceUrl { get; set; } = null!;
        public string? HandledBy { get; set; }
        public DateTime? HandledAt { get; set; }
        public string? AdminNote { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }

        public ReportTypeDto? ReportType { get; set; }
    }

    public class CreateReportDto
    {
        [Required(ErrorMessage = "UserId is required.")]
        [StringLength(64, ErrorMessage = "UserId cannot exceed 64 characters.")]
        public string UserId { get; set; } = null!;

        [Required(ErrorMessage = "ReportTypeId is required.")]
        public int ReportTypeId { get; set; }

        [Required(ErrorMessage = "TargetType is required.")]
        [RegularExpression("post|job|user|comment|company|group", ErrorMessage = "TargetType is invalid.")]
        public string TargetType { get; set; } = null!;

        [Required(ErrorMessage = "TargetId is required.")]
        [StringLength(64, ErrorMessage = "TargetId cannot exceed 64 characters.")]
        public string TargetId { get; set; } = null!;

        [Required(ErrorMessage = "EvidenceUrl is required.")]
        public string EvidenceUrl { get; set; } = null!;

        [StringLength(255, ErrorMessage = "Title cannot exceed 255 characters.")]
        public string? Title { get; set; }

        public string? Content { get; set; }

        [Required(ErrorMessage = "Status is required.")]
        [RegularExpression("pending|reviewing|resolved|rejected|banned", ErrorMessage = "Status is invalid.")]
        public string Status { get; set; } = "pending";

        [RegularExpression("low|medium|high|critical", ErrorMessage = "Severity is invalid.")]
        public string? Severity { get; set; } = "low";
    }

    public class UpdateReportDto
    {
        [Required(ErrorMessage = "ReportTypeId is required.")]
        public int ReportTypeId { get; set; }

        [Required(ErrorMessage = "Status is required.")]
        [RegularExpression("pending|reviewing|resolved|rejected|banned", ErrorMessage = "Status is invalid.")]
        public string Status { get; set; } = null!;

        [RegularExpression("low|medium|high|critical", ErrorMessage = "Severity is invalid.")]
        public string? Severity { get; set; }

        [StringLength(255, ErrorMessage = "Title cannot exceed 255 characters.")]
        public string? Title { get; set; }

        public string? Content { get; set; }

        public string? EvidenceUrl { get; set; }

        [StringLength(64)]
        public string? HandledBy { get; set; }

        public DateTime? HandledAt { get; set; }

        public string? AdminNote { get; set; }
    }
}
