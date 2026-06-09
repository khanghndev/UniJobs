using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace HuitWorks.WebAPI.DTOs
{
    public class ConversationDto
    {
        public string IdConversation { get; set; } = null!;
        public DateTime CreatedAt { get; set; }
        public List<string> Members { get; set; } = new();
    }

    public class CreateConversationDto
    {
        public List<string> MemberIds { get; set; } = new();
    }

    public class MessageDto
    {
        public string IdMessage { get; set; } = null!;
        public string IdConversation { get; set; } = null!;
        public string IdSender { get; set; } = null!;
        public string? Content { get; set; }
        public string MessageType { get; set; } = "text";
        public string? FileUrl { get; set; }
        public string? FileName { get; set; }
        public long? FileSize { get; set; }
        public DateTime SentAt { get; set; }
        public int IsRead { get; set; }
    }

    public class SendMessageRequestDto
    {
        public string IdConversation { get; set; } = null!;
        public string IdSender { get; set; } = null!;
        public string? Content { get; set; }
        public string MessageType { get; set; } = "text";
        public string? FileUrl { get; set; }
        public string? FileName { get; set; }
        public long? FileSize { get; set; }
    }

    public class SupabaseSendMessageDto
    {
        public string ConversationId { get; set; } = null!;
        public string SenderId { get; set; } = null!;
        public string Content { get; set; } = string.Empty;
    }

    public class SupabaseMessageDto
    {
        public Guid Id { get; set; }
        public string ConversationId { get; set; } = null!;
        public string SenderId { get; set; } = null!;
        public string Content { get; set; } = string.Empty;
        public DateTimeOffset SentAt { get; set; }
    }

    public class CompanyReviewDto
    {
        public string IdReview { get; set; } = null!;
        public string IdCompany { get; set; } = null!;
        public string IdUser { get; set; } = null!;
        public int Rating { get; set; }
        public string? Comment { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class CreateCompanyReviewDto
    {
        public string IdCompany { get; set; } = null!;
        public string IdUser { get; set; } = null!;
        public int Rating { get; set; }
        public string? Comment { get; set; }
    }

    public class UserReviewDto
    {
        public string IdReview { get; set; } = null!;
        public string IdUser { get; set; } = null!;
        public string IdReviewer { get; set; } = null!;
        public string? ReviewerName { get; set; }
        public string? ReviewerAvatar { get; set; }
        public int Rating { get; set; }
        public string? Comment { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }

    public class CreateUserReviewDto
    {
        [Required]
        public string IdUser { get; set; } = null!;
        
        [Required]
        [Range(1, 5)]
        public int Rating { get; set; }
        
        [MaxLength(2000)]
        public string? Comment { get; set; }
    }

    public class SupportTicketDto
    {
        public string IdTicket { get; set; } = null!;
        public string IdUser { get; set; } = null!;
        public string Subject { get; set; } = null!;
        public string Message { get; set; } = null!;
        public string Status { get; set; } = null!;
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    public class CreateSupportTicketDto
    {
        public string IdUser { get; set; } = null!;
        public string Subject { get; set; } = null!;
        public string Message { get; set; } = null!;
    }

    public class UpdateSupportTicketStatusDto
    {
        public string Status { get; set; } = null!; // open, in_progress, resolved, closed
    }
}

