using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HuitWorks.WebAPI.Models
{
    [Table("recruiterInfo")]
    public class RecruiterInfo
    {
        [Key]
        [Column("idUser")]
        public required string IdUser { get; set; }

        [Column("title")]
        public required string? Title { get; set; }

        [Column("idCompany")]
        public string? IdCompany { get; set; }

        [Column("department")]
        public string? Department { get; set; }

        [Column("description")]
        public string? Description { get; set; }

        [Column("status")]
        [StringLength(20)]
        public string Status { get; set; } = "Approved"; // Pending, Approved, Rejected

        [Column("isOwner")]
        public bool IsOwner { get; set; } = false; // Người tạo công ty đầu tiên
    }
}
