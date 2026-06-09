// File: Models/JobSkill.cs
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HuitWorks.WebAPI.Models
{
    [Table("jobSkills")]
    public class JobSkill
    {
        [Key]
        [Column("idJobPost")]
        [StringLength(64)]
        public string IdJobPost { get; set; } = null!;

        [Key]
        [Column("skillName")]
        [StringLength(100)]
        public string SkillName { get; set; } = null!;

        [Column("skillLevel")]
        [StringLength(50)]
        public string SkillLevel { get; set; } = "basic";

        [Column("isRequired")]
        public bool IsRequired { get; set; } = true;

        [ForeignKey(nameof(IdJobPost))]
        public JobPosting? JobPosting { get; set; }
    }
}

