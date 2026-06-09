using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using HuitWorks.WebAPI.Data;
using HuitWorks.WebAPI.DTOs;

namespace HuitWorks.WebAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class JobCategoryController : ControllerBase
    {
        private readonly JobConnectDbContext _context;

        public JobCategoryController(JobConnectDbContext context)
        {
            _context = context;
        }

        /// <summary>
        /// Lấy danh sách tất cả các danh mục công việc đang hoạt động
        /// </summary>
        [HttpGet]
        public async Task<ActionResult<IEnumerable<JobCategoryDto>>> GetCategories()
        {
            var categories = await _context.JobCategories
                .Where(c => c.IsActive)
                .OrderBy(c => c.DisplayOrder)
                .ThenBy(c => c.CategoryName)
                .Select(c => new JobCategoryDto
                {
                    IdCategory = c.IdCategory,
                    CategoryName = c.CategoryName,
                    CategoryCode = c.CategoryCode,
                    Description = c.Description,
                    Icon = c.Icon,
                    IsActive = c.IsActive,
                    DisplayOrder = c.DisplayOrder
                })
                .ToListAsync();

            return Ok(categories);
        }

        /// <summary>
        /// Lấy danh sách tất cả các danh mục (kể cả không hoạt động) - dành cho admin
        /// </summary>
        [HttpGet("all")]
        public async Task<ActionResult<IEnumerable<JobCategoryDto>>> GetAllCategories()
        {
            var categories = await _context.JobCategories
                .OrderBy(c => c.DisplayOrder)
                .ThenBy(c => c.CategoryName)
                .Select(c => new JobCategoryDto
                {
                    IdCategory = c.IdCategory,
                    CategoryName = c.CategoryName,
                    CategoryCode = c.CategoryCode,
                    Description = c.Description,
                    Icon = c.Icon,
                    IsActive = c.IsActive,
                    DisplayOrder = c.DisplayOrder
                })
                .ToListAsync();

            return Ok(categories);
        }

        /// <summary>
        /// Lấy thông tin chi tiết của một danh mục theo ID
        /// </summary>
        [HttpGet("{id}")]
        public async Task<ActionResult<JobCategoryDto>> GetCategoryById(string id)
        {
            var category = await _context.JobCategories
                .Where(c => c.IdCategory == id)
                .Select(c => new JobCategoryDto
                {
                    IdCategory = c.IdCategory,
                    CategoryName = c.CategoryName,
                    CategoryCode = c.CategoryCode,
                    Description = c.Description,
                    Icon = c.Icon,
                    IsActive = c.IsActive,
                    DisplayOrder = c.DisplayOrder
                })
                .FirstOrDefaultAsync();

            if (category == null)
                return NotFound(new { message = "Không tìm thấy danh mục công việc." });

            return Ok(category);
        }

        /// <summary>
        /// Lấy danh mục theo mã code
        /// </summary>
        [HttpGet("code/{code}")]
        public async Task<ActionResult<JobCategoryDto>> GetCategoryByCode(string code)
        {
            var category = await _context.JobCategories
                .Where(c => c.CategoryCode == code && c.IsActive)
                .Select(c => new JobCategoryDto
                {
                    IdCategory = c.IdCategory,
                    CategoryName = c.CategoryName,
                    CategoryCode = c.CategoryCode,
                    Description = c.Description,
                    Icon = c.Icon,
                    IsActive = c.IsActive,
                    DisplayOrder = c.DisplayOrder
                })
                .FirstOrDefaultAsync();

            if (category == null)
                return NotFound(new { message = "Không tìm thấy danh mục công việc với mã code này." });

            return Ok(category);
        }
    }
}

