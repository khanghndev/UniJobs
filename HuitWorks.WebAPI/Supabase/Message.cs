using System;
using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;

namespace HuitWorks.WebAPI.SupabaseModels;

/// <summary>
/// Represents a row in the Supabase/Postgres `messages` table.
/// </summary>
[Table("messages")]
public class Message : BaseModel
{
    [PrimaryKey("id", shouldInsert: false)]
    public Guid? Id { get; set; }

    [Column("conversation_id")]
    public string ConversationId { get; set; } = string.Empty;

    [Column("sender_id")]
    public string SenderId { get; set; } = string.Empty;

    [Column("content")]
    public string Content { get; set; } = string.Empty;

    [Column("sent_at")]
    public DateTimeOffset? SentAt { get; set; }
}
