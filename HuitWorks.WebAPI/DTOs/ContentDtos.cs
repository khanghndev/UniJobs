using System.ComponentModel.DataAnnotations;

namespace HuitWorks.WebAPI.DTOs
{
    public class ContentDto
    {
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Body { get; set; } = string.Empty;
        public string? Summary { get; set; }
        public string? ImageUrl { get; set; }
        public string? Url { get; set; }
        public string? ContentType { get; set; }
        public bool IsPublished { get; set; }
        public bool IsFeatured { get; set; }
        public DateTime CreatedDate { get; set; }
        public DateTime? UpdatedDate { get; set; }
        public string? CreatedBy { get; set; }
    }

    public class CreateContentDto
    {
        [Required]
        [StringLength(255)]
        public required string Title { get; set; }

        [Required]
        public required string Body { get; set; }

        [StringLength(500)]
        public string? Summary { get; set; }

        [StringLength(500)]
        public string? ImageUrl { get; set; }

        [StringLength(500)]
        public string? Url { get; set; }

        [StringLength(100)]
        public string? ContentType { get; set; }

        public bool IsPublished { get; set; } = false;
        public bool IsFeatured { get; set; } = false;
    }

    public class UpdateContentDto : CreateContentDto { }
}

