using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace HuitWorks.WebAPI.Services
{
    public class ModelAIService : IModelAIService
    {
        private readonly HttpClient _httpClient;
        private readonly ModelAISettings _settings;
        private readonly ILogger<ModelAIService> _logger;

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
        };

        public ModelAIService(
            HttpClient httpClient,
            IOptions<ModelAISettings> settings,
            ILogger<ModelAIService> logger)
        {
            _httpClient = httpClient;
            _settings = settings.Value;
            _logger = logger;
            _httpClient.Timeout = TimeSpan.FromSeconds(Math.Max(30, _settings.TimeoutSeconds));
        }

        public Task<string> GetHealthAsync(CancellationToken cancellationToken = default)
            => GetAsync("/health", cancellationToken);

        public Task<string> RecommendSkillsAsync(object payload, CancellationToken cancellationToken = default)
            => PostAsync("/cv/recommend", payload, cancellationToken);

        public Task<string> MatchCvAsync(object payload, CancellationToken cancellationToken = default)
            => PostAsync("/cv/match", payload, cancellationToken);

        public Task<string> MatchJobAsync(object payload, CancellationToken cancellationToken = default)
            => PostAsync("/job/match", payload, cancellationToken);

        public Task<string> AddJobAsync(object payload, CancellationToken cancellationToken = default)
            => PostAsync("/job/add", payload, cancellationToken);

        public Task<string> AddCvAsync(object payload, CancellationToken cancellationToken = default)
            => PostAsync("/cv/add", payload, cancellationToken);

        private async Task<string> GetAsync(string path, CancellationToken cancellationToken)
        {
            var url = BuildUrl(path);
            try
            {
                var response = await _httpClient.GetAsync(url, cancellationToken);
                return await ReadResponseAsync(response);
            }
            catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "Model AI request timed out: GET {Path}", path);
                return SerializeError("Model AI request timed out", 408);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Model AI request failed: GET {Path}", path);
                return SerializeError(ex.Message, 503);
            }
        }

        private async Task<string> PostAsync(string path, object payload, CancellationToken cancellationToken)
        {
            var url = BuildUrl(path);
            var json = JsonSerializer.Serialize(payload, JsonOptions);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            try
            {
                var response = await _httpClient.PostAsync(url, content, cancellationToken);
                return await ReadResponseAsync(response);
            }
            catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "Model AI request timed out: POST {Path}", path);
                return SerializeError("Model AI request timed out", 408);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Model AI request failed: POST {Path}", path);
                return SerializeError(ex.Message, 503);
            }
        }

        private string BuildUrl(string path)
        {
            var baseUrl = _settings.BaseUrl.TrimEnd('/');
            return $"{baseUrl}{path}";
        }

        private static async Task<string> ReadResponseAsync(HttpResponseMessage response)
        {
            var body = await response.Content.ReadAsStringAsync();
            if (!response.IsSuccessStatusCode)
            {
                return JsonSerializer.Serialize(new
                {
                    error = "External API error",
                    status = (int)response.StatusCode,
                    detail = body
                });
            }

            return SanitizeJson(body);
        }

        private static string SanitizeJson(string body)
            => body.Replace(":NaN", ":null").Replace(": nan", ": null");

        private static string SerializeError(string message, int status)
            => JsonSerializer.Serialize(new { error = message, status });
    }
}
