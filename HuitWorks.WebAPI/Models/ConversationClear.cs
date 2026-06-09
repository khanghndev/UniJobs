using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HuitWorks.WebAPI.Models
{
    [Table("conversationClears")]
    public class ConversationClear
    {
        [Column("idConversation")]
        [StringLength(64)]
        public string IdConversation { get; set; } = null!;

        [Column("idUser")]
        [StringLength(64)]
        public string IdUser { get; set; } = null!;

        [Column("clearedAt")]
        public DateTime ClearedAt { get; set; } = DateTime.Now;

        [ForeignKey(nameof(IdConversation))]
        public Conversation? Conversation { get; set; }

        [ForeignKey(nameof(IdUser))]
        public User? User { get; set; }
    }
}

