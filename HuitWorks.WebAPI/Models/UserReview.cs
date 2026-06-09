using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HuitWorks.WebAPI.Models
{
    [Table("userReview")]
    public class UserReview
    {
        [Key]
        [Column("idReview")]
        [StringLength(64)]
        public string IdReview { get; set; } = null!;

        [Required]
        [Column("idUser")]
        [StringLength(64)]
        public string IdUser { get; set; } = null!; // User being reviewed

        [Required]
        [Column("idReviewer")]
        [StringLength(64)]
        public string IdReviewer { get; set; } = null!; // User who wrote the review

        [Required]
        [Column("rating")]
        public int Rating { get; set; } // 1-5

        [Column("comment", TypeName = "TEXT")]
        public string? Comment { get; set; }

        [Column("createdAt")]
        public DateTime CreatedAt { get; set; } = DateTime.Now;

        [Column("updatedAt")]
        public DateTime? UpdatedAt { get; set; }

        [ForeignKey(nameof(IdUser))]
        public User? User { get; set; }

        [ForeignKey(nameof(IdReviewer))]
        public User? Reviewer { get; set; }
    }
}

