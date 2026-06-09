using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using HuitWorks.WebAPI.Data;
using HuitWorks.WebAPI.Models;
using HuitWorks.WebAPI.DTOs;
using System;
using Microsoft.AspNetCore.SignalR;
using HuitWorks.WebAPI.Hubs;
using HuitWorks.WebAPI.Services;

namespace HuitWorks.WebAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class MessagesController : ControllerBase
    {
        private readonly JobConnectDbContext _context;
        private readonly IHubContext<ChatHub> _hub;
        private readonly ISupabaseService _supabaseService;
        private readonly IMessageEncryptionService _encryptionService;
        public MessagesController(JobConnectDbContext context, IHubContext<ChatHub> hub, ISupabaseService supabaseService, IMessageEncryptionService encryptionService)
        {
            _context = context;
            _hub = hub;
            _supabaseService = supabaseService;
            _encryptionService = encryptionService;
        }

        [HttpPost]
        public async Task<ActionResult<MessageDto>> Send([FromBody] SendMessageRequestDto input)
        {
            var encryptedContent = _encryptionService.Encrypt(input.Content);

            var msg = new Message
            {
                IdMessage = Guid.NewGuid().ToString("N"),
                IdConversation = input.IdConversation,
                IdSender = input.IdSender,
                Content = encryptedContent,
                MessageType = input.MessageType,
                FileUrl = input.FileUrl,
                FileName = input.FileName,
                FileSize = input.FileSize,
                SentAt = DateTime.Now,
                IsRead = 0
            };
            _context.Messages.Add(msg);
            await _context.SaveChangesAsync();

            // Broadcast tin nhắn mới tới group hội thoại
            var decryptedContent = _encryptionService.Decrypt(msg.Content);

            await _hub.Clients.Group($"conv:{msg.IdConversation}").SendAsync("ReceiveMessage", new
            {
                idMessage = msg.IdMessage,
                idConversation = msg.IdConversation,
                idSender = msg.IdSender,
                content = decryptedContent,
                messageType = msg.MessageType,
                fileUrl = msg.FileUrl,
                fileName = msg.FileName,
                fileSize = msg.FileSize,
                sentAt = msg.SentAt,
                isRead = msg.IsRead
            });

            // Gửi cập nhật badge unread cho các thành viên khác
            var members = await _context.ConversationMembers
                .Where(cm => cm.IdConversation == msg.IdConversation && cm.IdUser != msg.IdSender)
                .Select(cm => cm.IdUser)
                .ToListAsync();
            foreach (var memberId in members)
            {
                var convIds = await _context.ConversationMembers
                    .Where(cm => cm.IdUser == memberId)
                    .Select(cm => cm.IdConversation)
                    .ToListAsync();
                var unreadCount = await _context.Messages
                    .Where(m => convIds.Contains(m.IdConversation) && m.IsRead == 0 && m.IdSender != memberId)
                    .CountAsync();
                await _hub.Clients.Group($"user:{memberId}").SendAsync("UnreadCountUpdated", new { userId = memberId, count = unreadCount });
            }
            return Ok(new MessageDto
            {
                IdMessage = msg.IdMessage,
                IdConversation = msg.IdConversation,
                IdSender = msg.IdSender,
                Content = decryptedContent,
                MessageType = msg.MessageType,
                FileUrl = msg.FileUrl,
                FileName = msg.FileName,
                FileSize = msg.FileSize,
                SentAt = msg.SentAt,
                IsRead = msg.IsRead
            });
        }

        /// <summary>
        /// Sends a message to Supabase/Postgres so that Supabase Realtime can fan it out to JS/Flutter clients.
        /// </summary>
        [HttpPost("send")]
        public async Task<ActionResult<SupabaseMessageDto>> SendViaSupabase([FromBody] SupabaseSendMessageDto request, CancellationToken cancellationToken)
        {
            if (request == null)
            {
                return BadRequest("Request body is required.");
            }

            if (string.IsNullOrWhiteSpace(request.ConversationId) || string.IsNullOrWhiteSpace(request.SenderId) || string.IsNullOrWhiteSpace(request.Content))
            {
                return BadRequest("conversationId, senderId và content là bắt buộc.");
            }

            var saved = await _supabaseService.InsertMessageAsync(request.ConversationId, request.SenderId, request.Content, cancellationToken);

            return Ok(new SupabaseMessageDto
            {
                Id = saved.Id ?? Guid.Empty,
                ConversationId = saved.ConversationId,
                SenderId = saved.SenderId,
                Content = saved.Content,
                SentAt = saved.SentAt ?? DateTimeOffset.Now
            });
        }

        [HttpGet("by-conversation/{conversationId}")]
        public async Task<ActionResult<IEnumerable<MessageDto>>> ByConversation(string conversationId, [FromQuery] int limit = 50, [FromQuery] int offset = 0, [FromQuery] string? requesterId = null)
        {
            var query = _context.Messages
                .Where(m => m.IdConversation == conversationId);

            if (!string.IsNullOrWhiteSpace(requesterId))
            {
                var clearedAt = await _context.ConversationClears
                    .Where(cc => cc.IdConversation == conversationId && cc.IdUser == requesterId)
                    .Select(cc => (DateTime?)cc.ClearedAt)
                    .FirstOrDefaultAsync();

                if (clearedAt.HasValue)
                {
                    query = query.Where(m => m.SentAt > clearedAt.Value);
                }
            }

            var entities = await query
                .OrderByDescending(m => m.SentAt)
                .Skip(offset)
                .Take(limit)
                .ToListAsync();

            var dtoList = entities
                .Select(m => new MessageDto
                {
                    IdMessage = m.IdMessage,
                    IdConversation = m.IdConversation,
                    IdSender = m.IdSender,
                    Content = _encryptionService.Decrypt(m.Content),
                    MessageType = m.MessageType,
                    FileUrl = m.FileUrl,
                    FileName = m.FileName,
                    FileSize = m.FileSize,
                    SentAt = m.SentAt,
                    IsRead = m.IsRead
                })
                .ToList();
            dtoList.Reverse();
            return Ok(dtoList);
        }

        [HttpPost("mark-read/{conversationId}")]
        public async Task<IActionResult> MarkRead(string conversationId, [FromQuery] string readerId)
        {
            var unread = await _context.Messages
                .Where(m => m.IdConversation == conversationId && m.IsRead == 0 && m.IdSender != readerId)
                .ToListAsync();
            foreach (var m in unread) m.IsRead = 1;
            await _context.SaveChangesAsync();

            // Broadcast cập nhật đã đọc tới group hội thoại
            await _hub.Clients.Group($"conv:{conversationId}").SendAsync("MessagesMarkedRead", new { conversationId, readerId });

            // Cập nhật badge cho reader
            var convIds = await _context.ConversationMembers
                .Where(cm => cm.IdUser == readerId)
                .Select(cm => cm.IdConversation)
                .ToListAsync();
            var unreadCount = await _context.Messages
                .Where(m => convIds.Contains(m.IdConversation) && m.IsRead == 0 && m.IdSender != readerId)
                .CountAsync();
            await _hub.Clients.Group($"user:{readerId}").SendAsync("UnreadCountUpdated", new { userId = readerId, count = unreadCount });
            return NoContent();
        }

        [HttpGet("unread-count/{userId}")]
        public async Task<ActionResult<int>> UnreadCount(string userId)
        {
            // Tất cả tin nhắn chưa đọc trong các hội thoại mà user là member
            var convIds = await _context.ConversationMembers
                .Where(cm => cm.IdUser == userId)
                .Select(cm => cm.IdConversation)
                .ToListAsync();

            var count = await _context.Messages
                .Where(m => convIds.Contains(m.IdConversation) && m.IsRead == 0 && m.IdSender != userId)
                .CountAsync();
            return Ok(count);
        }

        [HttpDelete("{messageId}")]
        public async Task<IActionResult> DeleteMessage(string messageId, [FromQuery] string userId)
        {
            if (string.IsNullOrWhiteSpace(userId))
            {
                return BadRequest("userId là bắt buộc.");
            }

            var message = await _context.Messages.FirstOrDefaultAsync(m => m.IdMessage == messageId);
            if (message == null)
            {
                return NotFound();
            }

            if (!string.Equals(message.IdSender, userId, StringComparison.OrdinalIgnoreCase))
            {
                return Forbid();
            }

            _context.Messages.Remove(message);
            await _context.SaveChangesAsync();

            await _hub.Clients.Group($"conv:{message.IdConversation}")
                .SendAsync("MessageDeleted", new { conversationId = message.IdConversation, messageId = message.IdMessage });

            var members = await _context.ConversationMembers
                .Where(cm => cm.IdConversation == message.IdConversation && cm.IdUser != userId)
                .Select(cm => cm.IdUser)
                .ToListAsync();

            foreach (var memberId in members)
            {
                var convIds = await _context.ConversationMembers
                    .Where(cm => cm.IdUser == memberId)
                    .Select(cm => cm.IdConversation)
                    .ToListAsync();
                var unreadCount = await _context.Messages
                    .Where(m => convIds.Contains(m.IdConversation) && m.IsRead == 0 && m.IdSender != memberId)
                    .CountAsync();
                await _hub.Clients.Group($"user:{memberId}")
                    .SendAsync("UnreadCountUpdated", new { userId = memberId, count = unreadCount });
            }

            return NoContent();
        }

        [HttpPost("clear-conversation/{conversationId}")]
        public async Task<IActionResult> ClearConversation(string conversationId, [FromBody] ClearConversationRequestDto request)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.UserId))
            {
                return BadRequest("userId là bắt buộc.");
            }

            var isMember = await _context.ConversationMembers
                .AnyAsync(cm => cm.IdConversation == conversationId && cm.IdUser == request.UserId);
            if (!isMember)
            {
                return Forbid();
            }

            var existing = await _context.ConversationClears.FindAsync(conversationId, request.UserId);
            var now = DateTime.Now;
            if (existing == null)
            {
                existing = new ConversationClear
                {
                    IdConversation = conversationId,
                    IdUser = request.UserId,
                    ClearedAt = now
                };
                _context.ConversationClears.Add(existing);
            }
            else
            {
                existing.ClearedAt = now;
            }

            await _context.SaveChangesAsync();

            await _hub.Clients.Group($"user:{request.UserId}")
                .SendAsync("ConversationCleared", new { conversationId, userId = request.UserId, clearedAt = now });

            return NoContent();
        }
    }
}
