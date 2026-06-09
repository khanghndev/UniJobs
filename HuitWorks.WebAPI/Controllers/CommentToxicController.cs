using HtmlAgilityPack;
using Microsoft.AspNetCore.Mvc;
using Org.BouncyCastle.Asn1.Ocsp;
using System.Net;
using System.Text.RegularExpressions;

namespace HuitWorks.WebAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class CommentToxicController : ControllerBase
    {
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ILogger<JobFraudDetectionController> _logger;
        private readonly IConfiguration _configuration;

        public CommentToxicController(
            IHttpClientFactory httpClientFactory,
            ILogger<JobFraudDetectionController> logger,
            IConfiguration configuration)
        {
            _httpClientFactory = httpClientFactory;
            _logger = logger;
            _configuration = configuration;
        }

        /// <summary>
        /// Phát hiện tin tuyển dụng giả mạo sử dụng PhoBERT model
        /// POST: api/jobfrauddetection/predict
        /// </summary>
        [HttpPost("predict")]
        public async Task<ActionResult<JobFraudPredictionResponse>> PredictFraud([FromBody] CommentToxicPredictionRequest request)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(request.Text))
                {
                    return BadRequest(new { message = "Text không được để trống" });
                }
                //https://shenyangwong-unijobs.hf.space/predict_toxic_comment?text=dmm
                var ApiUrl = "https://shenyangwong-unijobs.hf.space/";
                
                var client = _httpClientFactory.CreateClient();
                var response = await client.PostAsJsonAsync($"{ApiUrl}/predict_toxic_comment", new { text = StripHtml(request.Text) });

                if (response.IsSuccessStatusCode)
                {
                    var result = await response.Content.ReadFromJsonAsync<CommentToxicPredictionResponse>();
                    return Ok(result);
                }
                else
                {
                    _logger.LogError("Python API returned error: {StatusCode}", response.StatusCode);
                    return StatusCode(500, new { message = "Lỗi khi gọi dịch vụ phát hiện bình luận tiêu cực" });
                }
            }
            catch (HttpRequestException ex)
            {
                _logger.LogError(ex, "Không thể kết nối đến Python API");
                return StatusCode(503, new { message = "Dịch vụ phát hiện bình luận tiêu cực không khả dụng" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi phát hiện bình luận tiêu cực");
                return StatusCode(500, new { message = ex.Message });
            }
        }

    public static string StripHtml(string html)
{
    if (string.IsNullOrWhiteSpace(html))
        return string.Empty;

    var doc = new HtmlDocument();
    doc.LoadHtml(html);

    foreach (var node in doc.DocumentNode.SelectNodes("//style|//script") ?? new HtmlNodeCollection(null))
    {
        node.Remove();
    }
    string text = doc.DocumentNode.InnerText;
    text = text.Replace("&amp;", "&");
    text = Regex.Replace(text, @"\s+", " ").Trim();

    return text;
}

}

public class CommentToxicPredictionRequest
    {
        public string Text { get; set; } = string.Empty;
    }

    public class CommentToxicPredictionResponse
    {
        public double confidence { get; set; }
        public string predicted_label { get; set; }
    }
}