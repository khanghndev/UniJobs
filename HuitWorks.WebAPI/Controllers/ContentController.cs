using HuitWorks.WebAPI.Data;
using HuitWorks.WebAPI.DTOs;
using HuitWorks.WebAPI.Models;
using HuitWorks.WebAPI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HuitWorks.WebAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class ContentController : ControllerBase
    {
        private readonly JobConnectDbContext _context;
        
        public ContentController(JobConnectDbContext context)
        {
            _context = context;
        }

        [HttpGet]
        public async Task<ActionResult<IEnumerable<ContentDto>>> GetAll()
        {
            var list = await _context.Contents
                .OrderByDescending(x => x.CreatedDate)
                .Select(c => new ContentDto
                {
                    Id = c.Id,
                    Title = c.Title,
                    Body = c.Body,
                    Summary = c.Summary,
                    ImageUrl = c.ImageUrl,
                    Url = c.Url,
                    ContentType = c.ContentType,
                    IsPublished = c.IsPublished,
                    IsFeatured = c.IsFeatured,
                    CreatedDate = c.CreatedDate,
                    UpdatedDate = c.UpdatedDate,
                    CreatedBy = c.CreatedBy
                })
                .ToListAsync();

            return Ok(list);
        }

        [HttpGet("{id}")]
        public async Task<ActionResult<ContentDto>> GetById(int id)
        {
            var dto = await _context.Contents
                .Where(c => c.Id == id)
                .Select(c => new ContentDto
                {
                    Id = c.Id,
                    Title = c.Title,
                    Body = c.Body,
                    Summary = c.Summary,
                    ImageUrl = c.ImageUrl,
                    Url = c.Url,
                    ContentType = c.ContentType,
                    IsPublished = c.IsPublished,
                    IsFeatured = c.IsFeatured,
                    CreatedDate = c.CreatedDate,
                    UpdatedDate = c.UpdatedDate,
                    CreatedBy = c.CreatedBy
                })
                .FirstOrDefaultAsync();

            return dto == null ? NotFound() : Ok(dto);
        }

        [HttpPost]
        public async Task<ActionResult<ContentDto>> Create([FromBody] CreateContentDto dto)
        {

            var entity = new Content
            {
                Title = dto.Title,
                Body = dto.Body,
                Summary = dto.Summary,
                ImageUrl = dto.ImageUrl,
                Url = dto.Url,
                ContentType = dto.ContentType,
                IsPublished = dto.IsPublished,
                IsFeatured = dto.IsFeatured,
                CreatedDate = DateTime.Now,
                CreatedBy = "Admin"
            };

            _context.Contents.Add(entity);
            await _context.SaveChangesAsync();

            var result = new ContentDto
            {
                Id = entity.Id,
                Title = entity.Title,
                Body = entity.Body,
                Summary = entity.Summary,
                ImageUrl = entity.ImageUrl,
                Url = entity.Url,
                ContentType = entity.ContentType,
                IsPublished = entity.IsPublished,
                IsFeatured = entity.IsFeatured,
                CreatedDate = entity.CreatedDate,
                UpdatedDate = entity.UpdatedDate,
                CreatedBy = entity.CreatedBy
            };

            return CreatedAtAction(nameof(GetById), new { id = entity.Id }, result);
        }

        [HttpPut("{id}")]
        public async Task<ActionResult<ContentDto>> Update(int id, [FromBody] UpdateContentDto dto)
        {

            var entity = await _context.Contents.FindAsync(id);
            if (entity == null)
                return NotFound();

            entity.Title = dto.Title;
            entity.Body = dto.Body;
            entity.Summary = dto.Summary;
            entity.ImageUrl = dto.ImageUrl;
            entity.Url = dto.Url;
            entity.ContentType = dto.ContentType;
            entity.IsPublished = dto.IsPublished;
            entity.IsFeatured = dto.IsFeatured;
            entity.UpdatedDate = DateTime.Now;

            _context.Contents.Update(entity);
            await _context.SaveChangesAsync();

            var result = new ContentDto
            {
                Id = entity.Id,
                Title = entity.Title,
                Body = entity.Body,
                Summary = entity.Summary,
                ImageUrl = entity.ImageUrl,
                Url = entity.Url,
                ContentType = entity.ContentType,
                IsPublished = entity.IsPublished,
                IsFeatured = entity.IsFeatured,
                CreatedDate = entity.CreatedDate,
                UpdatedDate = entity.UpdatedDate,
                CreatedBy = entity.CreatedBy
            };

            return Ok(result);
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(int id)
        {
            var entity = await _context.Contents.FindAsync(id);
            if (entity == null) return NotFound();

            _context.Contents.Remove(entity);
            await _context.SaveChangesAsync();
            return NoContent();
        }
    }
}

