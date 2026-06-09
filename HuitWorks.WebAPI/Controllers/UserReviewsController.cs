using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using HuitWorks.WebAPI.Data;
using HuitWorks.WebAPI.DTOs;
using HuitWorks.WebAPI.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HuitWorks.WebAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class UserReviewsController : ControllerBase
    {
        private readonly JobConnectDbContext _context;

        public UserReviewsController(JobConnectDbContext context)
        {
            _context = context;
        }

        [AllowAnonymous]
        [HttpGet("by-user/{userId}")]
        public async Task<ActionResult<IEnumerable<UserReviewDto>>> GetByUser(string userId)
        {
            var reviews = await _context.UserReviews
                .Where(r => r.IdUser == userId)
                .OrderByDescending(r => r.CreatedAt)
                .Select(r => new UserReviewDto
                {
                    IdReview = r.IdReview,
                    IdUser = r.IdUser,
                    IdReviewer = r.IdReviewer,
                    Rating = r.Rating,
                    Comment = r.Comment,
                    CreatedAt = r.CreatedAt,
                    UpdatedAt = r.UpdatedAt
                })
                .ToListAsync();

            // Load reviewer names and avatars
            var reviewerIds = reviews.Select(r => r.IdReviewer).Distinct().ToList();
            var reviewers = await _context.Users
                .Where(u => reviewerIds.Contains(u.IdUser))
                .Select(u => new { u.IdUser, u.UserName, u.AvatarUrl })
                .ToListAsync();

            var reviewerDict = reviewers.ToDictionary(r => r.IdUser);

            foreach (var review in reviews)
            {
                if (reviewerDict.TryGetValue(review.IdReviewer, out var reviewer))
                {
                    review.ReviewerName = reviewer.UserName;
                    review.ReviewerAvatar = reviewer.AvatarUrl;
                }
            }

            return Ok(reviews);
        }

        [AllowAnonymous]
        [HttpGet("stats/{userId}")]
        public async Task<ActionResult<object>> GetStats(string userId)
        {
            var reviews = await _context.UserReviews
                .Where(r => r.IdUser == userId)
                .ToListAsync();

            if (reviews.Count == 0)
            {
                return Ok(new
                {
                    averageRating = 0.0,
                    totalReviews = 0,
                    ratingDistribution = new { one = 0, two = 0, three = 0, four = 0, five = 0 }
                });
            }

            var averageRating = reviews.Average(r => r.Rating);
            var ratingDistribution = new
            {
                one = reviews.Count(r => r.Rating == 1),
                two = reviews.Count(r => r.Rating == 2),
                three = reviews.Count(r => r.Rating == 3),
                four = reviews.Count(r => r.Rating == 4),
                five = reviews.Count(r => r.Rating == 5)
            };

            return Ok(new
            {
                averageRating = Math.Round(averageRating, 1),
                totalReviews = reviews.Count,
                ratingDistribution
            });
        }

        [Authorize]
        [HttpPost]
        public async Task<ActionResult<UserReviewDto>> Create([FromBody] CreateUserReviewDto input)
        {
            if (input.Rating < 1 || input.Rating > 5)
            {
                return BadRequest(new { message = "Rating phải từ 1 đến 5" });
            }

            var reviewerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(reviewerId))
            {
                return Unauthorized(new { message = "Bạn cần đăng nhập để đánh giá" });
            }

            // Không cho phép đánh giá chính mình
            if (reviewerId == input.IdUser)
            {
                return BadRequest(new { message = "Bạn không thể đánh giá chính mình" });
            }

            // Kiểm tra xem đã đánh giá chưa
            var existingReview = await _context.UserReviews
                .FirstOrDefaultAsync(r => r.IdUser == input.IdUser && r.IdReviewer == reviewerId);

            if (existingReview != null)
            {
                // Update existing review
                existingReview.Rating = input.Rating;
                existingReview.Comment = input.Comment;
                existingReview.UpdatedAt = DateTime.Now;
                await _context.SaveChangesAsync();

                var reviewer = await _context.Users
                    .Where(u => u.IdUser == reviewerId)
                    .Select(u => new { u.UserName, u.AvatarUrl })
                    .FirstOrDefaultAsync();

                return Ok(new UserReviewDto
                {
                    IdReview = existingReview.IdReview,
                    IdUser = existingReview.IdUser,
                    IdReviewer = existingReview.IdReviewer,
                    ReviewerName = reviewer?.UserName,
                    ReviewerAvatar = reviewer?.AvatarUrl,
                    Rating = existingReview.Rating,
                    Comment = existingReview.Comment,
                    CreatedAt = existingReview.CreatedAt,
                    UpdatedAt = existingReview.UpdatedAt
                });
            }

            // Create new review
            var entity = new UserReview
            {
                IdReview = Guid.NewGuid().ToString("N"),
                IdUser = input.IdUser,
                IdReviewer = reviewerId,
                Rating = input.Rating,
                Comment = input.Comment,
                CreatedAt = DateTime.Now
            };

            _context.UserReviews.Add(entity);
            await _context.SaveChangesAsync();

            var newReviewer = await _context.Users
                .Where(u => u.IdUser == reviewerId)
                .Select(u => new { u.UserName, u.AvatarUrl })
                .FirstOrDefaultAsync();

            return Ok(new UserReviewDto
            {
                IdReview = entity.IdReview,
                IdUser = entity.IdUser,
                IdReviewer = entity.IdReviewer,
                ReviewerName = newReviewer?.UserName,
                ReviewerAvatar = newReviewer?.AvatarUrl,
                Rating = entity.Rating,
                Comment = entity.Comment,
                CreatedAt = entity.CreatedAt,
                UpdatedAt = entity.UpdatedAt
            });
        }

        [Authorize]
        [HttpPut("{id}")]
        public async Task<ActionResult<UserReviewDto>> Update(string id, [FromBody] CreateUserReviewDto input)
        {
            if (input.Rating < 1 || input.Rating > 5)
            {
                return BadRequest(new { message = "Rating phải từ 1 đến 5" });
            }

            var reviewerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(reviewerId))
            {
                return Unauthorized(new { message = "Bạn cần đăng nhập để cập nhật đánh giá" });
            }

            var review = await _context.UserReviews.FindAsync(id);
            if (review == null)
            {
                return NotFound(new { message = "Đánh giá không tồn tại" });
            }

            // Chỉ cho phép cập nhật review của chính mình
            if (review.IdReviewer != reviewerId)
            {
                return Forbid();
            }

            review.Rating = input.Rating;
            review.Comment = input.Comment;
            review.UpdatedAt = DateTime.Now;
            await _context.SaveChangesAsync();

            var reviewer = await _context.Users
                .Where(u => u.IdUser == reviewerId)
                .Select(u => new { u.UserName, u.AvatarUrl })
                .FirstOrDefaultAsync();

            return Ok(new UserReviewDto
            {
                IdReview = review.IdReview,
                IdUser = review.IdUser,
                IdReviewer = review.IdReviewer,
                ReviewerName = reviewer?.UserName,
                ReviewerAvatar = reviewer?.AvatarUrl,
                Rating = review.Rating,
                Comment = review.Comment,
                CreatedAt = review.CreatedAt,
                UpdatedAt = review.UpdatedAt
            });
        }

        [Authorize]
        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(string id)
        {
            var reviewerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(reviewerId))
            {
                return Unauthorized();
            }

            var entity = await _context.UserReviews.FindAsync(id);
            if (entity == null)
            {
                return NotFound();
            }

            // Chỉ cho phép xóa review của chính mình
            if (entity.IdReviewer != reviewerId)
            {
                return Forbid();
            }

            _context.UserReviews.Remove(entity);
            await _context.SaveChangesAsync();
            return NoContent();
        }
    }
}

