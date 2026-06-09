using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HuitWorks.WebAPI.Models
{
    [Table("report")]
    public class Report
    {
        [Key]
        [Column("ReportId")]
        [StringLength(64)]
        public string ReportId { get; set; } = null!;

        [Required]
        [Column("UserId")]
        [StringLength(64)]
        public string UserId { get; set; } = null!;

        [Required]
        [Column("TargetType")]
        [StringLength(20)]
        public string TargetType { get; set; } = null!;

        [Required]
        [Column("TargetId")]
        [StringLength(64)]
        public string TargetId { get; set; } = null!;

        [Required]
        [Column("ReportTypeId")]
        public int ReportTypeId { get; set; }

        [Column("Title")]
        [StringLength(255)]
        public string? Title { get; set; }

        [Column("Content")]
        public string? Content { get; set; }

        [Required]
        [Column("Status")]
        [StringLength(20)]
        public string Status { get; set; } = "pending";

        [Column("Severity")]
        [StringLength(20)]
        public string? Severity { get; set; } = "low";

        [Required]
        [Column("EvidenceUrl")]
        public string EvidenceUrl { get; set; } = null!;

        [Column("HandledBy")]
        [StringLength(64)]
        public string? HandledBy { get; set; }

        [Column("HandledAt")]
        public DateTime? HandledAt { get; set; }

        [Column("AdminNote")]
        public string? AdminNote { get; set; }

        [Column("CreatedAt")]
        public DateTime CreatedAt { get; set; } = DateTime.Now;

        [Column("UpdatedAt")]
        public DateTime UpdatedAt { get; set; } = DateTime.Now;

        [ForeignKey(nameof(UserId))]
        public User? User { get; set; }

        [ForeignKey(nameof(ReportTypeId))]
        public ReportType? ReportType { get; set; }
    }
}
