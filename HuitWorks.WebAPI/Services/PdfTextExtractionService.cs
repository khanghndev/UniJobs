using System.Text;
using System.Text.RegularExpressions;

namespace HuitWorks.WebAPI.Services
{
    /// <summary>
    /// Service để extract text từ PDF
    /// Lưu ý: Cần cài đặt package iText7 hoặc PdfPig để extract text chính xác
    /// Tạm thời sử dụng cách đơn giản để extract text cơ bản
    /// </summary>
    public class PdfTextExtractionService
    {
        private readonly ILogger<PdfTextExtractionService> _logger;
        private readonly HttpClient _httpClient;

        public PdfTextExtractionService(
            ILogger<PdfTextExtractionService> logger,
            HttpClient httpClient)
        {
            _logger = logger;
            _httpClient = httpClient;
        }

        /// <summary>
        /// Extract text từ PDF file bytes
        /// </summary>
        public async Task<string> ExtractTextFromPdfBytesAsync(byte[] pdfBytes)
        {
            try
            {
                // TODO: Sử dụng iText7 hoặc PdfPig để extract text chính xác
                // Tạm thời sử dụng cách đơn giản
                
                // Convert bytes sang string để tìm text
                var text = Encoding.UTF8.GetString(pdfBytes);
                
                // Extract text từ PDF content
                // PDF format có thể chứa text trong các stream objects
                var extractedText = ExtractTextFromPdfContent(text);
                
                if (string.IsNullOrWhiteSpace(extractedText))
                {
                    throw new Exception("Không thể đọc được text từ PDF. File có thể là file ảnh hoặc PDF được bảo vệ.");
                }
                
                return extractedText;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi extract text từ PDF");
                throw;
            }
        }

        /// <summary>
        /// Extract text từ PDF URL
        /// </summary>
        public async Task<string> ExtractTextFromPdfUrlAsync(string pdfUrl)
        {
            try
            {
                var response = await _httpClient.GetAsync(pdfUrl);
                response.EnsureSuccessStatusCode();
                
                var pdfBytes = await response.Content.ReadAsByteArrayAsync();
                return await ExtractTextFromPdfBytesAsync(pdfBytes);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi download và extract text từ PDF URL: {Url}", pdfUrl);
                throw;
            }
        }

        /// <summary>
        /// Extract text từ PDF content (cách đơn giản)
        /// </summary>
        private string ExtractTextFromPdfContent(string pdfContent)
        {
            var extractedText = new StringBuilder();
            
            // Tìm các text objects trong PDF
            // PDF text thường nằm trong BT (Begin Text) và ET (End Text) blocks
            var textPattern = @"BT\s*(.*?)\s*ET";
            var matches = Regex.Matches(pdfContent, textPattern, RegexOptions.Singleline | RegexOptions.IgnoreCase);
            
            foreach (Match match in matches)
            {
                var textBlock = match.Groups[1].Value;
                
                // Extract text từ Tj, TJ operators
                var tjPattern = @"\((.*?)\)\s*Tj|\[(.*?)\]\s*TJ";
                var tjMatches = Regex.Matches(textBlock, tjPattern);
                
                foreach (Match tjMatch in tjMatches)
                {
                    var text = tjMatch.Groups[1].Value;
                    if (string.IsNullOrEmpty(text))
                        text = tjMatch.Groups[2].Value;
                    
                    if (!string.IsNullOrEmpty(text))
                    {
                        // Decode PDF text encoding
                        text = DecodePdfText(text);
                        extractedText.Append(text).Append(" ");
                    }
                }
            }
            
            // Nếu không tìm thấy text bằng cách trên, thử tìm text trực tiếp
            if (extractedText.Length == 0)
            {
                // Tìm các chuỗi text có thể đọc được
                var readableTextPattern = @"[a-zA-ZÀ-ỹ0-9\s\.\,\;\:\!\?\(\)\[\]\{\}\-\+\=\*\/\@\#\$\%\&\*]{3,}";
                var readableMatches = Regex.Matches(pdfContent, readableTextPattern);
                
                foreach (Match match in readableMatches)
                {
                    var text = match.Value.Trim();
                    if (text.Length > 3 && !text.Contains("obj") && !text.Contains("endobj"))
                    {
                        extractedText.Append(text).Append(" ");
                    }
                }
            }
            
            return extractedText.ToString().Trim();
        }

        /// <summary>
        /// Decode PDF text encoding
        /// </summary>
        private string DecodePdfText(string text)
        {
            // Xử lý các escape sequences trong PDF
            text = text.Replace("\\n", "\n")
                      .Replace("\\r", "\r")
                      .Replace("\\t", "\t")
                      .Replace("\\(", "(")
                      .Replace("\\)", ")")
                      .Replace("\\\\", "\\");
            
            return text;
        }

        /// <summary>
        /// Đếm số trang trong PDF
        /// </summary>
        public int CountPdfPages(byte[] pdfBytes)
        {
            try
            {
                var text = Encoding.UTF8.GetString(pdfBytes);
                // Tìm số lượng /Type /Page trong PDF
                var pageMatches = Regex.Matches(text, @"/Type\s*/Page\b");
                return pageMatches.Count;
            }
            catch
            {
                return 0;
            }
        }
    }
}

