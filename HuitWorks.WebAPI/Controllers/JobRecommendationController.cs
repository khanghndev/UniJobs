using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using HuitWorks.WebAPI.DTOs;
using HuitWorks.WebAPI.Services;
using System.Security.Claims;
using System.IdentityModel.Tokens.Jwt;

namespace HuitWorks.WebAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class JobRecommendationController : ControllerBase
    {
        private readonly IJobRecommendationService _recommendationService;
        private readonly ILogger<JobRecommendationController> _logger;

        public JobRecommendationController(
            IJobRecommendationService recommendationService,
            ILogger<JobRecommendationController> logger)
        {
            _recommendationService = recommendationService;
            _logger = logger;
        }

        private string GetCurrentUserId()
        {
            return User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                   ?? User.FindFirst("sub")?.Value
                   ?? "";
        }

        private string ResolveUserId(string? explicitUserId)
        {
            if (!string.IsNullOrWhiteSpace(explicitUserId))
            {
                return explicitUserId;
            }

            var userId = GetCurrentUserId();
            if (!string.IsNullOrWhiteSpace(userId))
            {
                return userId;
            }

            var headerUserId = GetUserIdFromAuthorizationHeader();
            if (!string.IsNullOrWhiteSpace(headerUserId))
            {
                return headerUserId;
            }

            return string.Empty;
        }

        private string? GetUserIdFromAuthorizationHeader()
        {
            if (!Request.Headers.TryGetValue("Authorization", out var authHeader))
            {
                return null;
            }

            var token = authHeader.ToString().Trim();
            if (token.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            {
                token = token[7..].Trim();
            }

            if (string.IsNullOrWhiteSpace(token))
            {
                return null;
            }

            try
            {
                var handler = new JwtSecurityTokenHandler();
                var jwt = handler.ReadJwtToken(token);
                return jwt.Claims.FirstOrDefault(c => c.Type == ClaimTypes.NameIdentifier)?.Value
                       ?? jwt.Claims.FirstOrDefault(c => c.Type == "sub")?.Value;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Không thể đọc JWT từ Authorization header.");
                return null;
            }
        }

        /// <summary>
        /// Lấy danh sách công việc được gợi ý cá nhân hóa cho user
        /// </summary>
        [HttpGet("personalized")]
        public async Task<ActionResult<List<JobRecommendationDto>>> GetPersonalizedRecommendations(
            [FromQuery] string? idUser = null,
            [FromQuery] string? preferredLocation = null,
            [FromQuery] decimal? maxDistanceKm = 50,
            [FromQuery] decimal? minSalary = null,
            [FromQuery] decimal? maxSalary = null,
            [FromQuery] string? preferredWorkType = null,
            [FromQuery] string? preferredExperienceLevel = null,
            [FromQuery] string? preferredSkills = null,
            [FromQuery] int limit = 10)
        {
            try
            {
                var userId = ResolveUserId(idUser);
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized(new { message = "User not authenticated" });
                }

                var request = new JobRecommendationRequestDto
                {
                    UserId = userId,
                    PreferredLocation = preferredLocation,
                    MaxDistanceKm = maxDistanceKm,
                    MinSalary = minSalary,
                    MaxSalary = maxSalary,
                    PreferredWorkType = preferredWorkType,
                    PreferredExperienceLevel = preferredExperienceLevel,
                    PreferredSkills = !string.IsNullOrEmpty(preferredSkills) 
                        ? preferredSkills.Split(',', StringSplitOptions.RemoveEmptyEntries)
                            .Select(s => s.Trim()).ToList() 
                        : null,
                    Limit = Math.Min(limit, 50) // Max 50 recommendations
                };

                var recommendations = await _recommendationService.GetPersonalizedRecommendationsAsync(request);
                
                _logger.LogInformation("Retrieved {Count} personalized recommendations for user {UserId}", 
                    recommendations.Count, userId);

                return Ok(recommendations);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting personalized recommendations");
                return StatusCode(500, new { message = "Internal server error" });
            }
        }

        /// <summary>
        /// Lấy dữ liệu trang chủ cá nhân hóa (cho user đã đăng nhập)
        /// </summary>
        [HttpGet("homepage")]
        public async Task<ActionResult<PersonalizedHomepageDto>> GetPersonalizedHomepage([FromQuery] string? idUser = null)
        {
            try
            {
                var userId = ResolveUserId(idUser);
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized(new { message = "User not authenticated" });
                }

                var homepageData = await _recommendationService.GetPersonalizedHomepageDataAsync(userId);
                
                _logger.LogInformation("Retrieved personalized homepage data for user {UserId}", userId);

                return Ok(homepageData);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting personalized homepage data");
                return StatusCode(500, new { message = "Internal server error" });
            }
        }

        /// <summary>
        /// Lightweight personalized homepage:
        /// - không tính match score
        /// - chỉ lấy N job + N công ty đầu tiên theo CreatedAt
        /// </summary>
        [HttpGet("homepage/lite")]
        public async Task<ActionResult<PersonalizedHomepageDto>> GetPersonalizedHomepageLite([FromQuery] string? idUser = null)
        {
            try
            {
                var userId = ResolveUserId(idUser);
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized(new { message = "User not authenticated" });
                }

                var homepageData = await _recommendationService
                    .GetPersonalizedHomepageLiteAsync(userId, jobTake: 100, companyTake: 100);

                return Ok(homepageData);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting personalized homepage lite data");
                return StatusCode(500, new { message = "Internal server error" });
            }
        }

        /// <summary>
        /// Lấy danh sách kỹ năng đang trending
        /// </summary>
        [HttpGet("trending-skills")]
        [AllowAnonymous]
        public async Task<ActionResult<List<string>>> GetTrendingSkills([FromQuery] int limit = 10, [FromQuery] string? industry = null)
        {
            try
            {
                var skills = await _recommendationService.GetTrendingSkillsAsync(Math.Min(limit, 50), industry);
                return Ok(skills);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting trending skills");
                return StatusCode(500, new { message = "Internal server error" });
            }
        }

        /// <summary>
        /// Lấy danh sách địa điểm phổ biến
        /// </summary>
        [HttpGet("popular-locations")]
        [AllowAnonymous]
        public async Task<ActionResult<List<string>>> GetPopularLocations([FromQuery] int limit = 10, [FromQuery] string? industry = null)
        {
            try
            {
                var locations = await _recommendationService.GetPopularLocationsAsync(Math.Min(limit, 50), industry);
                return Ok(locations);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting popular locations");
                return StatusCode(500, new { message = "Internal server error" });
            }
        }

        /// <summary>
        /// Tính điểm phù hợp giữa user và một công việc cụ thể
        /// </summary>
        [HttpGet("match-score/{jobId}")]
        public async Task<ActionResult<object>> GetJobMatchScore(string jobId, [FromQuery] string? idUser = null)
        {
            try
            {
                var userId = ResolveUserId(idUser);
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized(new { message = "User not authenticated" });
                }

                var matchScore = await _recommendationService.CalculateJobMatchScoreAsync(userId, jobId);
                
                return Ok(new 
                { 
                    JobId = jobId,
                    UserId = userId,
                    MatchScore = matchScore,
                    MatchPercentage = Math.Round(matchScore * 100, 1)
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error calculating match score for job {JobId}", jobId);
                return StatusCode(500, new { message = "Internal server error" });
            }
        }

        /// <summary>
        /// Lấy dữ liệu trang chủ cho user chưa đăng nhập (public data)
        /// </summary>
        [HttpGet("homepage/public")]
        [AllowAnonymous]
        public async Task<ActionResult<object>> GetPublicHomepageData()
        {
            try
            {
                var summary = await _recommendationService.GetPublicHomepageSummaryAsync();
                return Ok(summary);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting public homepage data");
                return StatusCode(500, new { message = "Internal server error" });
            }
        }

        /// <summary>
        /// Lấy dữ liệu thống kê trang chủ (lightweight):
        /// chỉ tính số lượng, không tính TrendingSkills/PopularLocations để giảm thời gian phản hồi.
        /// </summary>
        [HttpGet("homepage/public/counts")]
        [AllowAnonymous]
        public async Task<ActionResult<object>> GetPublicHomepageCounts()
        {
            try
            {
                var summary = await _recommendationService.GetPublicHomepageCountsAsync();
                return Ok(summary);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting public homepage counts");
                return StatusCode(500, new { message = "Internal server error" });
            }
        }

        /// <summary>
        /// Gợi ý công việc dựa trên lịch rảnh, kỹ năng và khu vực (sử dụng phân cụm nâng cao)
        /// </summary>
        [HttpPost("smart-schedule")]
        [Authorize]
        public async Task<ActionResult<SmartScheduleRecommendationResponseDto>> GetScheduleAwareRecommendations([FromBody] SmartScheduleRecommendationRequestDto request)
        {
            try
            {
                var userId = GetCurrentUserId();
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized(new { message = "User not authenticated" });
                }

                if (request == null)
                {
                    return BadRequest(new { message = "Request body is required" });
                }

                request.UserId = userId;
                var result = await _recommendationService.GetScheduleAwareRecommendationsAsync(request);

                _logger.LogInformation("Generated schedule-aware recommendations for user {UserId} with {ClusterCount} clusters",
                    userId, result.Clusters.Count);

                return Ok(result);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error building schedule-aware recommendations");
                return StatusCode(500, new { message = "Internal server error" });
            }
        }

        /// <summary>
        /// Submit feedback về một recommendation (like/dislike/interested/etc.)
        /// </summary>
        [HttpPost("feedback")]
        [Authorize]
        public async Task<ActionResult> SubmitFeedback([FromBody] RecommendationFeedbackDto feedback)
        {
            try
            {
                var userId = GetCurrentUserId();
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized(new { message = "User not authenticated" });
                }

                feedback.UserId = userId;

                var result = await _recommendationService.SubmitRecommendationFeedbackAsync(feedback);
                
                if (result)
                {
                    _logger.LogInformation("User {UserId} submitted feedback {FeedbackType} for job {JobId}", 
                        userId, feedback.FeedbackType, feedback.JobId);
                    return Ok(new { success = true, message = "Feedback submitted successfully" });
                }

                return BadRequest(new { message = "Failed to submit feedback" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error submitting recommendation feedback");
                return StatusCode(500, new { message = "Internal server error" });
            }
        }

        /// <summary>
        /// So sánh nhiều jobs với nhau
        /// </summary>
        [HttpPost("compare")]
        public async Task<ActionResult<JobComparisonResponseDto>> CompareJobs([FromBody] JobComparisonDto request)
        {
            try
            {
                var userId = ResolveUserId(request.UserId);
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized(new { message = "User not authenticated" });
                }

                if (request.JobIds == null || !request.JobIds.Any())
                {
                    return BadRequest(new { message = "At least one job ID is required" });
                }

                if (request.JobIds.Count > 10)
                {
                    return BadRequest(new { message = "Maximum 10 jobs can be compared at once" });
                }

                request.UserId = userId;
                var result = await _recommendationService.CompareJobsAsync(request);

                return Ok(result);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error comparing jobs");
                return StatusCode(500, new { message = "Internal server error" });
            }
        }

        /// <summary>
        /// Lấy lịch sử recommendations của user
        /// </summary>
        [HttpGet("history")]
        [Authorize]
        public async Task<ActionResult<List<RecommendationHistoryDto>>> GetRecommendationHistory(
            [FromQuery] string? idUser = null,
            [FromQuery] int limit = 50)
        {
            try
            {
                var userId = ResolveUserId(idUser);
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized(new { message = "User not authenticated" });
                }

                var history = await _recommendationService.GetRecommendationHistoryAsync(userId, Math.Min(limit, 100));
                
                _logger.LogInformation("Retrieved {Count} recommendation history items for user {UserId}", 
                    history.Count, userId);

                return Ok(history);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting recommendation history");
                return StatusCode(500, new { message = "Internal server error" });
            }
        }

        /// <summary>
        /// Lấy thống kê recommendations của user
        /// </summary>
        [HttpGet("stats")]
        [Authorize]
        public async Task<ActionResult<RecommendationStatsDto>> GetRecommendationStats([FromQuery] string? idUser = null)
        {
            try
            {
                var userId = ResolveUserId(idUser);
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized(new { message = "User not authenticated" });
                }

                var stats = await _recommendationService.GetRecommendationStatsAsync(userId);
                
                _logger.LogInformation("Retrieved recommendation stats for user {UserId}", userId);

                return Ok(stats);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting recommendation stats");
                return StatusCode(500, new { message = "Internal server error" });
            }
        }

        /// <summary>
        /// Lấy chi tiết một job được recommend với explanation đầy đủ
        /// </summary>
        [HttpGet("details/{jobId}")]
        [Authorize]
        public async Task<ActionResult<JobRecommendationDto>> GetRecommendedJobDetails(
            string jobId,
            [FromQuery] string? idUser = null)
        {
            try
            {
                var userId = ResolveUserId(idUser);
                if (string.IsNullOrEmpty(userId))
                {
                    return Unauthorized(new { message = "User not authenticated" });
                }

                var jobDetails = await _recommendationService.GetRecommendedJobDetailsAsync(userId, jobId);
                
                if (jobDetails == null)
                {
                    return NotFound(new { message = "Job not found or not recommended for this user" });
                }

                return Ok(jobDetails);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting recommended job details for job {JobId}", jobId);
                return StatusCode(500, new { message = "Internal server error" });
            }
        }
    }
}
