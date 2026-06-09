using System;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.SignalR;
using HuitWorks.WebAPI.Data;

namespace HuitWorks.WebAPI.Hubs
{
    public class NotificationHub : Hub
    {
        private readonly JobConnectDbContext _context;

        public NotificationHub(JobConnectDbContext context)
        {
            _context = context;
        }

        private string GetUserId()
        {
            // Thử lấy từ Context.User trước
            var userId = Context.User?.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
            
            // Nếu không có từ Context.User, thử lấy từ query string
            if (string.IsNullOrEmpty(userId))
            {
                userId = Context.GetHttpContext()?.Request.Query["userId"].FirstOrDefault() ?? string.Empty;
            }
            
            return userId;
        }

        public override async Task OnConnectedAsync()
        {
            var userId = GetUserId();
            if (!string.IsNullOrEmpty(userId))
            {
                // Add user to their personal group
                await Groups.AddToGroupAsync(Context.ConnectionId, $"user:{userId}");
                Console.WriteLine($"User {userId} connected to NotificationHub");
            }

            await base.OnConnectedAsync();
        }

        public override async Task OnDisconnectedAsync(Exception? exception)
        {
            var userId = GetUserId();
            if (!string.IsNullOrEmpty(userId))
            {
                Console.WriteLine($"User {userId} disconnected from NotificationHub");
            }
            await base.OnDisconnectedAsync(exception);
        }

        // Method để admin gọi để gửi notification đến user cụ thể
        public async Task SendNotificationToUser(string userId, object notification)
        {
            await Clients.Group($"user:{userId}").SendAsync("ReceiveNotification", notification);
        }
    }
}

