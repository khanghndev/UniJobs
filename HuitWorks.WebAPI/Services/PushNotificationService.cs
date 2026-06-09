using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using HuitWorks.WebAPI.Data;
using HuitWorks.WebAPI.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HuitWorks.WebAPI.Services;

/// <summary>
/// Push notification orchestrator: persist to MySQL and mirror into Supabase Realtime
/// so Web/Flutter clients (Supabase subscribers) receive updates instantly.
/// </summary>
public class PushNotificationService : IPushNotificationService
{
    private static readonly HashSet<string> AllowedTypes = new(StringComparer.Ordinal)
    {
        "Cập nhật ứng tuyển",
        "Phỏng vấn",
        "Việc làm mới",
        "Ứng tuyển"
    };

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly JobConnectDbContext _context;
    private readonly ILogger<PushNotificationService> _logger;
    private readonly HttpClient _httpClient;
    private readonly string _edgeFunctionUrl;
    private readonly string _serviceRoleKey;

    public PushNotificationService(JobConnectDbContext context, IConfiguration configuration, ILogger<PushNotificationService> logger)
    {
        _context = context;
        _logger = logger;
        _httpClient = new HttpClient();

        _edgeFunctionUrl = configuration["Supabase:NotificationRealtimeFunctionUrl"]
            ?? throw new InvalidOperationException("Supabase:NotificationRealtimeFunctionUrl must be configured.");

        _serviceRoleKey = configuration["Supabase:ServiceRoleKey"]
            ?? throw new InvalidOperationException("Supabase:ServiceRoleKey must be configured.");
    }

    public async Task<bool> SendPushNotificationToUserAsync(string userId, string title, string body, Dictionary<string, string>? data = null)
    {
        try
        {
            var notification = await EnsureNotificationAsync(userId, title, data);
            var payload = BuildRealtimePayload(notification, body);
            return await DispatchToSupabaseAsync(payload);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send push notification to user {UserId}", userId);
            return false;
        }
    }

    public async Task<bool> SendPushNotificationToMultipleUsersAsync(List<string> userIds, string title, string body, Dictionary<string, string>? data = null)
    {
        if (userIds == null || userIds.Count == 0)
        {
            _logger.LogWarning("SendPushNotificationToMultipleUsersAsync invoked with empty userIds");
            return false;
        }

        var distinctUserIds = userIds.Distinct(StringComparer.Ordinal).ToList();
        var allSuccess = true;

        foreach (var userId in distinctUserIds)
        {
            var clonedData = data != null ? new Dictionary<string, string>(data, StringComparer.Ordinal) : null;
            var result = await SendPushNotificationToUserAsync(userId, title, body, clonedData);
            if (!result)
            {
                allSuccess = false;
            }
        }

        return allSuccess;
    }

    private async Task<Notification> EnsureNotificationAsync(string userId, string title, Dictionary<string, string>? data)
    {
        Notification? notification = null;
        if (TryGetNotificationId(data, out var notificationId))
        {
            notification = await _context.Notifications.FirstOrDefaultAsync(n => n.IdNotification == notificationId);
        }

        if (notification == null)
        {
            notification = new Notification
            {
                IdNotification = Guid.NewGuid().ToString(),
                IdUser = userId,
                Title = title,
                Type = ResolveNotificationType(data, null),
                DateTime = DateTime.Now,
                Status = "Đã gửi",
                ActionUrl = ResolveActionUrl(data, null),
                CreatedAt = DateTime.Now,
                IsRead = 0
            };

            _context.Notifications.Add(notification);
        }
        else
        {
            notification.Title = title;
            notification.Type = ResolveNotificationType(data, notification.Type);
            notification.ActionUrl = ResolveActionUrl(data, notification.ActionUrl);
            notification.DateTime = DateTime.Now;
            notification.Status = "Đã gửi";
            notification.IsRead = 0;
        }

        await _context.SaveChangesAsync();
        return notification;
    }

    private NotificationRealtimePayload BuildRealtimePayload(Notification notification, string body)
    {
        var normalizedBody = string.IsNullOrWhiteSpace(body) ? notification.Title : body;

        return new NotificationRealtimePayload(
            notification.IdNotification,
            notification.IdUser,
            notification.Title,
            normalizedBody,
            string.IsNullOrWhiteSpace(notification.Type) ? "general" : notification.Type
        );
    }

    private async Task<bool> DispatchToSupabaseAsync(NotificationRealtimePayload payload)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, _edgeFunctionUrl)
        {
            Content = new StringContent(JsonSerializer.Serialize(payload, SerializerOptions), Encoding.UTF8, "application/json")
        };

        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _serviceRoleKey);
        request.Headers.Add("apikey", _serviceRoleKey);

        var response = await _httpClient.SendAsync(request);
        if (response.IsSuccessStatusCode)
        {
            _logger.LogInformation("Mirrored notification {NotificationId} to Supabase realtime", payload.NotificationId);
            return true;
        }

        var errorBody = await response.Content.ReadAsStringAsync();
        _logger.LogError("Failed to mirror notification {NotificationId}. StatusCode: {StatusCode}. Response: {Response}",
            payload.NotificationId, response.StatusCode, errorBody);
        return false;
    }

    private static bool TryGetNotificationId(Dictionary<string, string>? data, out string? notificationId)
    {
        notificationId = null;
        if (data == null)
        {
            return false;
        }

        if (data.TryGetValue("notificationId", out var value) && !string.IsNullOrWhiteSpace(value))
        {
            notificationId = value;
            return true;
        }

        return false;
    }

    private static string ResolveNotificationType(Dictionary<string, string>? data, string? currentType)
    {
        if (data != null && data.TryGetValue("type", out var requestedType) && !string.IsNullOrWhiteSpace(requestedType))
        {
            if (AllowedTypes.Contains(requestedType))
            {
                return requestedType;
            }
        }

        if (!string.IsNullOrWhiteSpace(currentType))
        {
            return currentType;
        }

        return "Việc làm mới";
    }

    private static string? ResolveActionUrl(Dictionary<string, string>? data, string? currentActionUrl)
    {
        if (data != null && data.TryGetValue("actionUrl", out var actionUrl))
        {
            return string.IsNullOrWhiteSpace(actionUrl) ? null : actionUrl;
        }

        return currentActionUrl;
    }

    private sealed record NotificationRealtimePayload(
        [property: JsonPropertyName("notification_id")] string NotificationId,
        [property: JsonPropertyName("user_id")] string UserId,
        [property: JsonPropertyName("title")] string Title,
        [property: JsonPropertyName("body")] string Body,
        [property: JsonPropertyName("type")] string Type
    );
}
