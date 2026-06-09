// File: Models/JobWorkSchedule.cs
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HuitWorks.WebAPI.Models
{
    [Table("jobWorkSchedules")]
    public class JobWorkSchedule
    {
        [Key]
        [Column("idSchedule")]
        [StringLength(64)]
        public string IdSchedule { get; set; } = null!;

        [Required]
        [Column("idJobPost")]
        [StringLength(64)]
        public string IdJobPost { get; set; } = null!;

        [Column("scheduleType")]
        [StringLength(50)]
        public string? ScheduleType { get; set; }

        [Column("startTime")]
        public TimeSpan? StartTime { get; set; }

        [Column("endTime")]
        public TimeSpan? EndTime { get; set; }

        [Column("workingDays")]
        [StringLength(50)]
        public string? WorkingDays { get; set; }

        [Column("hoursPerDay", TypeName = "DECIMAL(5,2)")]
        public decimal? HoursPerDay { get; set; }

        [Column("daysPerWeek")]
        public int? DaysPerWeek { get; set; }

        [Column("isFlexible")]
        public bool IsFlexible { get; set; }

        [Column("notes", TypeName = "TEXT")]
        public string? Notes { get; set; }

        [Column("createdAt")]
        public DateTime CreatedAt { get; set; }

        [Column("updatedAt")]
        public DateTime UpdatedAt { get; set; }

        [ForeignKey(nameof(IdJobPost))]
        public JobPosting? JobPosting { get; set; }
    }
}

