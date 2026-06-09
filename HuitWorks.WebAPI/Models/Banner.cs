using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HuitWorks.WebAPI.Models
{
    [Table("Banners")]
    public class Banner
    {
        [Key]
        [Column("id")]
        public int Id { get; set; }

        [Required]
        [Column("title")]
        [StringLength(255)]
        public required string Title { get; set; }

        [Column("description")]
        [StringLength(500)]
        public string? Description { get; set; }

        [Column("imageUrl")]
        [StringLength(500)]
        public string? ImageUrl { get; set; }

        [Required]
        [Column("isActive")]
        public bool IsActive { get; set; } = true;

        [Required]
        [Column("isDefault")]
        public bool IsDefault { get; set; } = false;

        [Column("startDate")]
        public DateTime? StartDate { get; set; }

        [Column("endDate")]
        public DateTime? EndDate { get; set; }

        [Required]
        [Column("createdDate")]
        public DateTime CreatedDate { get; set; } = DateTime.Now;

        [Column("updatedDate")]
        public DateTime? UpdatedDate { get; set; }
    }
}

