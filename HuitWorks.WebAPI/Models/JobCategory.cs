// File: Models/JobCategory.cs
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HuitWorks.WebAPI.Models
{
    [Table("jobCategories")]
    public class JobCategory
    {
        [Key]
        [Column("idCategory")]
        [StringLength(64)]
        public string IdCategory { get; set; } = null!;

        [Column("categoryName")]
        [StringLength(100)]
        public string? CategoryName { get; set; }

        [Column("categoryCode")]
        [StringLength(50)]
        public string? CategoryCode { get; set; }

        [Column("description", TypeName = "TEXT")]
        public string? Description { get; set; }

        [Column("icon")]
        [StringLength(255)]
        public string? Icon { get; set; }

        [Column("isActive")]
        public bool IsActive { get; set; } = true;

        [Column("displayOrder")]
        public int DisplayOrder { get; set; }

        [Column("createdAt")]
        public DateTime CreatedAt { get; set; }

        [Column("updatedAt")]
        public DateTime UpdatedAt { get; set; }

        // Navigation property
        public ICollection<JobPosting>? JobPostings { get; set; }
    }
}

