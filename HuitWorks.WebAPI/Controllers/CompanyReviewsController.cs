using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using HuitWorks.WebAPI.Data;
using HuitWorks.WebAPI.Models;
using HuitWorks.WebAPI.DTOs;
using System;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;

namespace HuitWorks.WebAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class CompanyReviewsController : ControllerBase
    {
        private readonly JobConnectDbContext _context;
        public CompanyReviewsController(JobConnectDbContext context)
        {
            _context = context;
        }

        [HttpGet("by-company/{companyId}")]
        public async Task<ActionResult<IEnumerable<CompanyReviewDto>>> ByCompany(string companyId)
        {
            var list = await _context.CompanyReviews
                .Where(r => r.IdCompany == companyId)
                .OrderByDescending(r => r.CreatedAt)
                .Select(r => new CompanyReviewDto
                {
                    IdReview = r.IdReview,
                    IdCompany = r.IdCompany,
                    IdUser = r.IdUser,
                    Rating = r.Rating,
                    Comment = r.Comment,
                    CreatedAt = r.CreatedAt
                })
                .ToListAsync();
            return Ok(list);
        }

        /// <summary>
        /// Kiểm tra xem ứng viên có đủ điều kiện để đánh giá công ty không
        /// </summary>
        [Authorize]
        [HttpGet("can-review/{companyId}")]
        public async Task<ActionResult<object>> CanReview(string companyId)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId))
                return Unauthorized(new { message = "Chưa đăng nhập" });

            // Kiểm tra đã đánh giá chưa
            var existingReview = await _context.CompanyReviews
                .FirstOrDefaultAsync(r => r.IdCompany == companyId && r.IdUser == userId);
            
            if (existingReview != null)
            {
                return Ok(new 
                { 
                    canReview = false, 
                    reason = "Bạn đã đánh giá công ty này rồi",
                    existingReviewId = existingReview.IdReview
                });
            }

            // Kiểm tra có application với status interview, accepted, hoặc hired
            // Lấy tất cả applications của user cho công ty này để debug
            var allApplications = await _context.JobApplications
                .Include(ja => ja.JobPosting)
                .Where(ja => ja.IdUser == userId 
                    && ja.JobPosting != null 
                    && ja.JobPosting.IdCompany == companyId)
                .ToListAsync();

            // Kiểm tra với Trim() và ToLower() để tránh vấn đề khoảng trắng
            var hasQualifiedApplication = allApplications.Any(ja => 
            {
                var status = ja.ApplicationStatus?.Trim().ToLower() ?? "";
                return status == "interview" 
                    || status == "accepted" 
                    || status == "hired"
                    || status == "shortlisted";
            });

            if (!hasQualifiedApplication)
            {
                // Trả về thông tin debug để kiểm tra
                var statuses = allApplications.Select(ja => ja.ApplicationStatus).ToList();
                return Ok(new 
                { 
                    canReview = false, 
                    reason = "Bạn chỉ có thể đánh giá công ty sau khi đã được mời phỏng vấn hoặc phỏng vấn thành công",
                    debug = new { 
                        hasApplications = allApplications.Any(),
                        applicationCount = allApplications.Count,
                        statuses = statuses
                    }
                });
            }

            return Ok(new { canReview = true });
        }

        [Authorize]
        [HttpPost]
        public async Task<ActionResult<CompanyReviewDto>> Create([FromBody] CreateCompanyReviewDto input)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId))
                return Unauthorized(new { message = "Chưa đăng nhập" });

            // Validate rating
            if (input.Rating < 1 || input.Rating > 5) 
                return BadRequest(new { message = "Đánh giá phải từ 1 đến 5 sao" });

            // Kiểm tra userId từ token phải khớp với userId trong request
            if (input.IdUser != userId)
                return Forbid("Bạn chỉ có thể đánh giá bằng tài khoản của chính mình");

            // Kiểm tra đã đánh giá chưa (tránh spam)
            var existingReview = await _context.CompanyReviews
                .FirstOrDefaultAsync(r => r.IdCompany == input.IdCompany && r.IdUser == userId);
            
            if (existingReview != null)
            {
                return Conflict(new { message = "Bạn đã đánh giá công ty này rồi. Mỗi ứng viên chỉ được đánh giá một lần cho mỗi công ty." });
            }

            // Kiểm tra ứng viên có application với status interview, accepted, hoặc hired cho công ty này
            // Lấy tất cả applications của user cho công ty này
            var allApplications = await _context.JobApplications
                .Include(ja => ja.JobPosting)
                .Where(ja => ja.IdUser == userId 
                    && ja.JobPosting != null 
                    && ja.JobPosting.IdCompany == input.IdCompany)
                .ToListAsync();

            // Kiểm tra với Trim() và ToLower() để tránh vấn đề khoảng trắng
            var hasQualifiedApplication = allApplications.Any(ja => 
            {
                var status = ja.ApplicationStatus?.Trim().ToLower() ?? "";
                return status == "interview" 
                    || status == "accepted" 
                    || status == "hired"
                    || status == "shortlisted";
            });

            if (!hasQualifiedApplication)
            {
                return BadRequest(new 
                { 
                    message = "Bạn chỉ có thể đánh giá công ty sau khi đã được mời phỏng vấn hoặc phỏng vấn thành công. Vui lòng đợi nhà tuyển dụng phản hồi đơn ứng tuyển của bạn." 
                });
            }

            // Tạo review
            var entity = new CompanyReview
            {
                IdReview = Guid.NewGuid().ToString("N"),
                IdCompany = input.IdCompany,
                IdUser = userId,
                Rating = input.Rating,
                Comment = input.Comment,
                CreatedAt = DateTime.Now
            };
            _context.CompanyReviews.Add(entity);
            await _context.SaveChangesAsync();
            
            return Ok(new CompanyReviewDto
            {
                IdReview = entity.IdReview,
                IdCompany = entity.IdCompany,
                IdUser = entity.IdUser,
                Rating = entity.Rating,
                Comment = entity.Comment,
                CreatedAt = entity.CreatedAt
            });
        }

        [Authorize]
        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(string id)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId))
                return Unauthorized(new { message = "Chưa đăng nhập" });

            var entity = await _context.CompanyReviews.FindAsync(id);
            if (entity == null) 
                return NotFound(new { message = "Không tìm thấy đánh giá" });

            // Chỉ cho phép xóa đánh giá của chính mình
            if (entity.IdUser != userId)
                return Forbid("Bạn chỉ có thể xóa đánh giá của chính mình");

            _context.CompanyReviews.Remove(entity);
            await _context.SaveChangesAsync();
            return NoContent();
        }
    }
}


