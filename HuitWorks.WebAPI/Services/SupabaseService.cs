using System;
using System.Linq;
using System.Net.WebSockets;
using System.Threading;
using System.Threading.Tasks;
using HuitWorks.WebAPI.SupabaseModels;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Supabase;
using Supabase.Postgrest;
using SupabaseClient = Supabase.Client;

namespace HuitWorks.WebAPI.Services;

public interface ISupabaseService
{
    Task InitializeAsync(CancellationToken cancellationToken = default);
    Task<SupabaseModels.Message> InsertMessageAsync(string conversationId, string senderId, string content, CancellationToken cancellationToken = default);
    SupabaseClient Client { get; }
}

/// <summary>
/// Wraps Supabase.Client initialization so we only connect once and can reuse the PostgREST pipeline.
/// </summary>
public class SupabaseService : ISupabaseService, IAsyncDisposable
{
    private readonly SupabaseClient _client;
    private readonly ILogger<SupabaseService> _logger;
    private readonly SemaphoreSlim _initializationLock = new(1, 1);
    private bool _initialized;

    public SupabaseService(IConfiguration configuration, ILogger<SupabaseService> logger)
    {
        var supabaseUrl = configuration["Supabase:Url"];
        var serviceRoleKey = configuration["Supabase:ServiceRoleKey"];

        if (string.IsNullOrWhiteSpace(supabaseUrl) || string.IsNullOrWhiteSpace(serviceRoleKey))
        {
            throw new InvalidOperationException("Supabase:Url và Supabase:ServiceRoleKey cần được cấu hình trong appsettings.");
        }

        var options = new SupabaseOptions
        {
            AutoConnectRealtime = true,
            AutoRefreshToken = false
        };

        _client = new SupabaseClient(supabaseUrl, serviceRoleKey, options);
        _logger = logger;
    }

    public SupabaseClient Client => _client;

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        if (_initialized)
        {
            return;
        }

        await _initializationLock.WaitAsync(cancellationToken);
        try
        {
            if (_initialized)
            {
                return;
            }

            await _client.InitializeAsync().ConfigureAwait(false);
            _initialized = true;
        }
        finally
        {
            _initializationLock.Release();
        }
    }

    public async Task<SupabaseModels.Message> InsertMessageAsync(string conversationId, string senderId, string content, CancellationToken cancellationToken = default)
    {
        await InitializeAsync(cancellationToken);

        if (string.IsNullOrWhiteSpace(conversationId))
        {
            throw new ArgumentException("ConversationId không được để trống.", nameof(conversationId));
        }

        if (string.IsNullOrWhiteSpace(senderId))
        {
            throw new ArgumentException("SenderId không được để trống.", nameof(senderId));
        }

        if (string.IsNullOrWhiteSpace(content))
        {
            throw new ArgumentException("Content không được để trống.", nameof(content));
        }

        var message = new SupabaseModels.Message
        {
            ConversationId = conversationId,
            SenderId = senderId,
            Content = content
        };

        var response = await _client
            .From<SupabaseModels.Message>()
            .Insert(message, new QueryOptions { Returning = QueryOptions.ReturnType.Representation })
            .ConfigureAwait(false);

        return response.Models.First();
    }

    public async ValueTask DisposeAsync()
    {
        if (_client?.Realtime != null)
        {
            _client.Realtime.Disconnect(WebSocketCloseStatus.NormalClosure, "Service disposed");
        }

        _initializationLock.Dispose();
    }
}
