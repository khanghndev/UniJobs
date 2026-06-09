using System;
using System.ComponentModel.DataAnnotations;

namespace HuitWorks.WebAPI.DTOs
{
    public class CompanyHRRequestDto
    {
        public string IdRequest { get; set; } = null!;
        public string IdUser { get; set; } = null!;
        public string IdCompany { get; set; } = null!;
        public string Status { get; set; } = null!;
        public string? Message { get; set; }
        public DateTime RequestedAt { get; set; }
        public DateTime? RespondedAt { get; set; }
        public string? RespondedBy { get; set; }
        public UserDto? User { get; set; }
        public CompanyDto? Company { get; set; }
        public UserDto? Responder { get; set; }
    }

    public class CreateCompanyHRRequestDto
    {
        [Required(ErrorMessage = "IdUser là bắt buộc.")]
        [StringLength(64)]
        public string IdUser { get; set; } = null!;

        [Required(ErrorMessage = "IdCompany là bắt buộc.")]
        [StringLength(64)]
        public string IdCompany { get; set; } = null!;

        [StringLength(500)]
        public string? Message { get; set; }
    }

    public class UpdateCompanyHRRequestDto
    {
        // Status không bắt buộc vì nó sẽ được set tự động trong Approve/Reject methods
        [RegularExpression("^(Pending|Approved|Rejected)$", ErrorMessage = "Status chỉ nhận các giá trị: Pending, Approved, Rejected.")]
        public string? Status { get; set; }

        [StringLength(500)]
        public string? Message { get; set; }
    }
}

