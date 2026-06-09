using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HuitWorks.WebAPI.Models
{
    [Table("Contents")]
    public class Content
    {
        [Key]
        [Column("id")]
        public int Id { get; set; }

        [Required]
        [Column("title")]
        [StringLength(255)]
        public required string Title { get; set; }

        [Required]
        [Column("body")]
        public required string Body { get; set; }

        [Column("summary")]
        [StringLength(500)]
        public string? Summary { get; set; }

        [Column("imageUrl")]
        [StringLength(500)]
        public string? ImageUrl { get; set; }

        [Column("url")]
        [StringLength(500)]
        public string? Url { get; set; }

        [Column("contentType")]
        [StringLength(100)]
        public string? ContentType { get; set; }

        [Required]
        [Column("isPublished")]
        public bool IsPublished { get; set; } = false;

        [Required]
        [Column("isFeatured")]
        public bool IsFeatured { get; set; } = false;

        [Required]
        [Column("createdDate")]
        public DateTime CreatedDate { get; set; } = DateTime.Now;

        [Column("updatedDate")]
        public DateTime? UpdatedDate { get; set; }

        [Column("createdBy")]
        [StringLength(100)]
        public string? CreatedBy { get; set; }
    }
}

