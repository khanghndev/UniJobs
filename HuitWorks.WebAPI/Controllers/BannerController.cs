using HuitWorks.WebAPI.Data;
using HuitWorks.WebAPI.DTOs;
using HuitWorks.WebAPI.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HuitWorks.WebAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class BannerController : ControllerBase
    {
        private readonly JobConnectDbContext _context;
        public BannerController(JobConnectDbContext context) => _context = context;

        [HttpGet]
        public async Task<ActionResult<IEnumerable<BannerDto>>> GetAll()
        {
            var list = await _context.Banners
                .OrderBy(x => x.CreatedDate)
                .Select(b => new BannerDto
                {
                    Id = b.Id,
                    Title = b.Title,
                    Description = b.Description,
                    ImageUrl = b.ImageUrl,
                    IsActive = b.IsActive,
                    IsDefault = b.IsDefault,
                    StartDate = b.StartDate,
                    EndDate = b.EndDate,
                    CreatedDate = b.CreatedDate,
                    UpdatedDate = b.UpdatedDate
                })
                .ToListAsync();

            return Ok(list);
        }

        [HttpGet("{id}")]
        public async Task<ActionResult<BannerDto>> GetById(int id)
        {
            var dto = await _context.Banners
                .Where(b => b.Id == id)
                .Select(b => new BannerDto
                {
                    Id = b.Id,
                    Title = b.Title,
                    Description = b.Description,
                    ImageUrl = b.ImageUrl,
                    IsActive = b.IsActive,
                    IsDefault = b.IsDefault,
                    StartDate = b.StartDate,
                    EndDate = b.EndDate,
                    CreatedDate = b.CreatedDate,
                    UpdatedDate = b.UpdatedDate
                })
                .FirstOrDefaultAsync();

            return dto == null ? NotFound() : Ok(dto);
        }

        [HttpPost]
        public async Task<IActionResult> Create([FromBody] CreateBannerDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var entity = new Banner
            {
                Title = dto.Title,
                Description = dto.Description,
                ImageUrl = dto.ImageUrl,
                IsActive = dto.IsActive,
                IsDefault = dto.IsDefault,
                StartDate = dto.StartDate,
                EndDate = dto.EndDate,
                CreatedDate = DateTime.Now
            };

            _context.Banners.Add(entity);
            await _context.SaveChangesAsync();

            return CreatedAtAction(nameof(GetById), new { id = entity.Id }, entity);
        }

        [HttpPut("{id}")]
        public async Task<IActionResult> Update(int id, [FromBody] UpdateBannerDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var entity = await _context.Banners.FindAsync(id);
            if (entity == null)
                return NotFound();

            entity.Title = dto.Title;
            entity.Description = dto.Description;
            entity.ImageUrl = dto.ImageUrl;
            entity.IsActive = dto.IsActive;
            entity.IsDefault = dto.IsDefault;
            entity.StartDate = dto.StartDate;
            entity.EndDate = dto.EndDate;
            entity.UpdatedDate = DateTime.Now;

            _context.Banners.Update(entity);
            await _context.SaveChangesAsync();

            return NoContent();
        }

        [HttpPost("{id}/toggle-status")]
        public async Task<IActionResult> ToggleStatus(int id)
        {
            var entity = await _context.Banners.FindAsync(id);
            if (entity == null)
                return NotFound();

            entity.IsActive = !entity.IsActive;
            entity.UpdatedDate = DateTime.Now;

            _context.Banners.Update(entity);
            await _context.SaveChangesAsync();

            return Ok(new { success = true, isActive = entity.IsActive });
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(int id)
        {
            var entity = await _context.Banners.FindAsync(id);
            if (entity == null) return NotFound();

            _context.Banners.Remove(entity);
            await _context.SaveChangesAsync();
            return NoContent();
        }
    }
}

