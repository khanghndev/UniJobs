using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HuitWorks.WebAPI.Models
{
    [Table("companyHRRequest")]
    public class CompanyHRRequest
    {
        [Key]
        [Column("idRequest")]
        [StringLength(64)]
        public string IdRequest { get; set; } = Guid.NewGuid().ToString();

        [Required]
        [Column("idUser")]
        [StringLength(64)]
        public string IdUser { get; set; } = null!;

        [Required]
        [Column("idCompany")]
        [StringLength(64)]
        public string IdCompany { get; set; } = null!;

        [Column("status")]
        [StringLength(20)]
        public string Status { get; set; } = "Pending"; // Pending, Approved, Rejected

        [Column("message")]
        [StringLength(500)]
        public string? Message { get; set; }

        [Column("requestedAt")]
        public DateTime RequestedAt { get; set; } = DateTime.Now;

        [Column("respondedAt")]
        public DateTime? RespondedAt { get; set; }

        [Column("respondedBy")]
        [StringLength(64)]
        public string? RespondedBy { get; set; }

        // Navigation properties
        [ForeignKey(nameof(IdUser))]
        public User? User { get; set; }

        [ForeignKey(nameof(IdCompany))]
        public Company? Company { get; set; }

        [ForeignKey(nameof(RespondedBy))]
        public User? Responder { get; set; }
    }
}

