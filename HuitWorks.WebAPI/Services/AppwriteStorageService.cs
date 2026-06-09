using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;

namespace HuitWorks.WebAPI.Services
{
    public interface IAppwriteStorageService
    {
        bool IsConfigured { get; }
        Task<string> UploadCvAsync(byte[] content, string fileName, CancellationToken cancellationToken = default);
    }

    public class AppwriteStorageService : IAppwriteStorageService
    {
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ILogger<AppwriteStorageService> _logger;
        private readonly string? _endpoint;
        private readonly string? _projectId;
        private readonly string? _apiKey;
        private readonly string? _resumeBucketId;

        public bool IsConfigured =>
            !string.IsNullOrWhiteSpace(_endpoint) &&
            !string.IsNullOrWhiteSpace(_projectId) &&
            !string.IsNullOrWhiteSpace(_apiKey) &&
            !string.IsNullOrWhiteSpace(_resumeBucketId);

        public AppwriteStorageService(
            IConfiguration configuration,
            ILogger<AppwriteStorageService> logger,
            IHttpClientFactory httpClientFactory)
        {
            _logger = logger;
            _httpClientFactory = httpClientFactory;

            var section = configuration.GetSection("Appwrite");
            _endpoint = section["ApiEndpoint"]?.TrimEnd('/');
            _projectId = section["ProjectId"];
            _apiKey = section["ApiKey"];
            _resumeBucketId = section.GetSection("Buckets")["Resumes"]
                ?? section.GetSection("Buckets")["STORAGE_RESUMES"];
        }

        public async Task<string> UploadCvAsync(byte[] content, string fileName, CancellationToken cancellationToken = default)
        {
            if (!IsConfigured)
            {
                throw new InvalidOperationException("Appwrite storage is not fully configured.");
            }

            if (content == null || content.Length == 0)
            {
                throw new ArgumentException("PDF content is empty", nameof(content));
            }

            var safeName = NormalizeFileName(string.IsNullOrWhiteSpace(fileName)
                ? "cv"
                : Path.GetFileNameWithoutExtension(fileName));
            var finalName = $"{safeName}_{DateTime.UtcNow:yyyyMMdd_HHmmss}.pdf";
            var fileId = Guid.NewGuid().ToString("N")[..16];

            var client = _httpClientFactory.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(30);
            client.DefaultRequestHeaders.Add("X-Appwrite-Project", _projectId);
            client.DefaultRequestHeaders.Add("X-Appwrite-Key", _apiKey);

            using var request = new HttpRequestMessage(HttpMethod.Post, $"{_endpoint}/storage/buckets/{_resumeBucketId}/files");
            var form = new MultipartFormDataContent();
            form.Add(new StringContent(fileId), "fileId");
            var stream = new MemoryStream(content);
            var fileContent = new StreamContent(stream);
            fileContent.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
            form.Add(fileContent, "file", finalName);
            request.Content = form;

            var response = await client.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                var body = await response.Content.ReadAsStringAsync(cancellationToken);
                _logger.LogError("Appwrite upload failed ({Status}): {Body}", response.StatusCode, body);
                throw new InvalidOperationException($"Appwrite upload failed: {(int)response.StatusCode} {response.StatusCode}");
            }

            return $"{_endpoint}/storage/buckets/{_resumeBucketId}/files/{fileId}/download?project={_projectId}&key={_apiKey}";
        }

        private static string NormalizeFileName(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return "cv";
            }

            var normalized = value.Normalize(NormalizationForm.FormD);
            var builder = new StringBuilder(normalized.Length);

            foreach (var ch in normalized)
            {
                var category = CharUnicodeInfo.GetUnicodeCategory(ch);
                if (category != UnicodeCategory.NonSpacingMark)
                {
                    builder.Append(ch);
                }
            }

            var sanitized = builder.ToString().Normalize(NormalizationForm.FormC);
            builder.Clear();

            foreach (var ch in sanitized)
            {
                if (char.IsLetterOrDigit(ch))
                {
                    builder.Append(char.ToLowerInvariant(ch));
                }
                else if (ch is '-' or '_')
                {
                    builder.Append(ch);
                }
                else if (char.IsWhiteSpace(ch))
                {
                    builder.Append('-');
                }
            }

            var result = builder.ToString().Trim('-', '_');
            if (string.IsNullOrWhiteSpace(result))
            {
                return "cv";
            }

            return result.Length > 60 ? result[..60] : result;
        }
    }
}
