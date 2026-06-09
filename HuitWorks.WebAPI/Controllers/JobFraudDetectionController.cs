using HtmlAgilityPack;
using Microsoft.AspNetCore.Mvc;
using System.Text.RegularExpressions;

namespace HuitWorks.WebAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class JobFraudDetectionController : ControllerBase
    {
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ILogger<JobFraudDetectionController> _logger;
        private readonly IConfiguration _configuration;

        public JobFraudDetectionController(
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
        public async Task<ActionResult<JobFraudPredictionResponse>> PredictFraud([FromBody] JobFraudPredictionRequest request)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(request.Text))
                {
                    return BadRequest(new { message = "Text không được để trống" });
                }

                var ApiUrl = "https://shenyangwong-unijobs.hf.space/";
                
                var client = _httpClientFactory.CreateClient();
                var response = await client.PostAsJsonAsync($"{ApiUrl}/predict_spam_job", new { text = StripHtml(request.Text) });

                if (response.IsSuccessStatusCode)
                {
                    var result = await response.Content.ReadFromJsonAsync<JobFraudPredictionResponse>();
                    return Ok(result);
                }
                else
                {
                    _logger.LogError("Python API returned error: {StatusCode}", response.StatusCode);
                    return StatusCode(500, new { message = "Lỗi khi gọi dịch vụ phát hiện gian lận" });
                }
            }
            catch (HttpRequestException ex)
            {
                _logger.LogError(ex, "Không thể kết nối đến Python API");
                return StatusCode(503, new { message = "Dịch vụ phát hiện gian lận không khả dụng" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi phát hiện tin tuyển dụng giả mạo");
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

public class JobFraudPredictionRequest
    {
        public string Text { get; set; } = string.Empty;
    }

    public class JobFraudPredictionResponse
    {
        public double Fake_Probability { get; set; }
        public List<string> Found_Fraud_Keywords { get; set; }
        public List<string> Found_Legit_Keywords { get; set; }
        public string Prediction { get; set; }
    }
}

//< p >< em > AI Ethics & amp; Governance Specialist</em></p>
//mô tả công việc: < p >< strong style = "color: rgb(230, 0, 0);" > Nghiên cứu và tư vấn về các vấn đề đạo đức, quản trị trong ứng dụng AI.</strong></p>
//yêu cầu: < p > AI Ethics, Responsible AI, Data Privacy, AI Governance Frameworks</p>
//mức lương:< p > 5000000.00 </ p >
//địa điểm làm việc:< p > Quận Ba Đình, TP. Hà Nội</p>
//hình thức:< p > fulltime </ p >
//cấp bậc:< p > fresher </ p >
//đãi ngộ: < p > Lĩnh vực mới và quan trọng, Tác động xã hội</p>