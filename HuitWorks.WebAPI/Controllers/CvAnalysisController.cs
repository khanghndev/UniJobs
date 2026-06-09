using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using HuitWorks.WebAPI.DTOs;
using HuitWorks.WebAPI.Services;
using System.Security.Claims;

namespace HuitWorks.WebAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class CvAnalysisController : ControllerBase
    {
        private readonly PdfTextExtractionService _pdfExtractionService;
        private readonly CvAnalysisService _cvAnalysisService;
        private readonly ILogger<CvAnalysisController> _logger;

        public CvAnalysisController(
            PdfTextExtractionService pdfExtractionService,
            CvAnalysisService cvAnalysisService,
            ILogger<CvAnalysisController> logger)
        {
            _pdfExtractionService = pdfExtractionService;
            _cvAnalysisService = cvAnalysisService;
            _logger = logger;
        }

        private string GetCurrentUserId()
        {
            return User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                   ?? User.FindFirst("sub")?.Value
                   ?? "";
        }

        /// <summary>
        /// Extract text từ PDF URL hoặc Base64
        /// POST: api/cvanalysis/extract-text
        /// </summary>
        [HttpPost("extract-text")]
        public async Task<ActionResult<ExtractPdfTextResponseDto>> ExtractTextFromPdf([FromBody] ExtractPdfTextRequestDto request)
        {
            try
            {
                string extractedText;
                int pageCount = 0;

                if (!string.IsNullOrEmpty(request.PdfUrl))
                {
                    // Extract từ URL
                    extractedText = await _pdfExtractionService.ExtractTextFromPdfUrlAsync(request.PdfUrl);
                }
                else if (!string.IsNullOrEmpty(request.PdfBase64))
                {
                    // Extract từ Base64
                    var pdfBytes = Convert.FromBase64String(request.PdfBase64);
                    extractedText = await _pdfExtractionService.ExtractTextFromPdfBytesAsync(pdfBytes);
                    pageCount = _pdfExtractionService.CountPdfPages(pdfBytes);
                }
                else
                {
                    return BadRequest(new { message = "Cần cung cấp PdfUrl hoặc PdfBase64" });
                }

                return Ok(new ExtractPdfTextResponseDto
                {
                    ExtractedText = extractedText,
                    PageCount = pageCount,
                    Success = true
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi extract text từ PDF");
                return Ok(new ExtractPdfTextResponseDto
                {
                    Success = false,
                    ErrorMessage = ex.Message
                });
            }
        }

        /// <summary>
        /// Phân tích CV và gợi ý công việc
        /// POST: api/cvanalysis/analyze
        /// </summary>
        [HttpPost("analyze")]
        public async Task<ActionResult<CvAnalysisResponseDto>> AnalyzeCV([FromBody] CvAnalysisRequestDto request)
        {
            try
            {
                // Nếu không có UserId, lấy từ JWT token
                if (string.IsNullOrEmpty(request.UserId))
                {
                    request.UserId = GetCurrentUserId();
                }

                if (string.IsNullOrEmpty(request.UserId))
                {
                    return Unauthorized(new { message = "Không tìm thấy thông tin user" });
                }

                // Nếu có CvUrl nhưng chưa có CvText, extract text trước
                if (!string.IsNullOrEmpty(request.CvUrl) && string.IsNullOrEmpty(request.CvText))
                {
                    try
                    {
                        var extractedText = await _pdfExtractionService.ExtractTextFromPdfUrlAsync(request.CvUrl);
                        request.CvText = extractedText;
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Lỗi khi extract text từ CV URL");
                        return Ok(new CvAnalysisResponseDto
                        {
                            Success = false,
                            ErrorMessage = $"Không thể đọc được text từ CV: {ex.Message}"
                        });
                    }
                }

                // Phân tích CV
                var result = await _cvAnalysisService.AnalyzeCVAsync(request);

                if (!result.Success)
                {
                    return Ok(result); // Trả về result với Success = false
                }

                return Ok(result);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi phân tích CV");
                return Ok(new CvAnalysisResponseDto
                {
                    Success = false,
                    ErrorMessage = ex.Message
                });
            }
        }
    }

    /// <summary>
    /// DTO cho request extract text từ PDF
    /// </summary>
    public class ExtractPdfTextRequestDto
    {
        public string? PdfUrl { get; set; }
        public string? PdfBase64 { get; set; }
    }
}

