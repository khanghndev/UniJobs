using System.ComponentModel.DataAnnotations;

namespace HuitWorks.WebAPI.DTOs
{
    public class ClearConversationRequestDto
    {
        [Required]
        [StringLength(64)]
        public string UserId { get; set; } = null!;
    }
}

