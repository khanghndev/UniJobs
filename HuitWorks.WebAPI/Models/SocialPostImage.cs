using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HuitWorks.WebAPI.Models
{
    [Table("socialPostImage")]
    public class SocialPostImage
    {
        [Key]
        [Column("idImage")]
        [StringLength(64)]
        public string IdImage { get; set; } = null!;

        [Required]
        [Column("idPost")]
        [StringLength(64)]
        public string IdPost { get; set; } = null!;

        [Required]
        [Column("imageUrl")]
        public string ImageUrl { get; set; } = null!;

        [Column("displayOrder")]
        public int DisplayOrder { get; set; } = 0;

        [Column("createdAt")]
        public DateTime CreatedAt { get; set; } = DateTime.Now;

        [ForeignKey(nameof(IdPost))]
        public SocialPost? Post { get; set; }
    }
}

