using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using HuitWorks.WebAPI.Data;
using HuitWorks.WebAPI.Models;
using HuitWorks.WebAPI.DTOs;

namespace HuitWorks.WebAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class ReportController : ControllerBase
    {
        private static readonly HashSet<string> AllowedTargetTypes = new(StringComparer.OrdinalIgnoreCase)
        {
            "post", "job", "user", "comment", "company", "group"
        };

        private static readonly HashSet<string> AllowedStatuses = new(StringComparer.OrdinalIgnoreCase)
        {
            "pending", "reviewing", "resolved", "rejected", "banned"
        };

        private static readonly HashSet<string> AllowedSeverities = new(StringComparer.OrdinalIgnoreCase)
        {
            "low", "medium", "high", "critical"
        };

        private readonly JobConnectDbContext _context;

        public ReportController(JobConnectDbContext context)
        {
            _context = context;
        }

        // GET: api/Report
        [HttpGet]
        public async Task<ActionResult<IEnumerable<ReportDto>>> GetAllReports()
        {
            var reports = await _context.Reports
                .AsNoTracking()
                .Select(ReportProjection)
                .ToListAsync();

            return Ok(reports);
        }

        // GET: api/Report/{id}
        [HttpGet("{id}")]
        public async Task<ActionResult<ReportDto>> GetReportById(string id)
        {
            var report = await _context.Reports
                .AsNoTracking()
                .Where(r => r.ReportId == id)
                .Select(ReportProjection)
                .FirstOrDefaultAsync();

            if (report == null)
                return NotFound(new { message = "Report not found." });

            return Ok(report);
        }

        // POST: api/Report
        [HttpPost]
        public async Task<ActionResult<ReportDto>> CreateReport([FromBody] CreateReportDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var userExists = await _context.Users.AnyAsync(u => u.IdUser == dto.UserId);
            if (!userExists)
                return BadRequest(new { message = "User does not exist." });

            var typeExists = await _context.ReportTypes.AnyAsync(rt => rt.ReportTypeId == dto.ReportTypeId);
            if (!typeExists)
                return BadRequest(new { message = "ReportType does not exist." });

            var normalizedTargetType = Normalize(dto.TargetType);
            if (!AllowedTargetTypes.Contains(normalizedTargetType))
                return BadRequest(new { message = "TargetType is invalid." });

            var normalizedStatus = Normalize(dto.Status);
            if (!AllowedStatuses.Contains(normalizedStatus))
                return BadRequest(new { message = "Status is invalid." });

            if (normalizedStatus != "pending" && normalizedStatus != "reviewing")
            {
                return BadRequest(new { message = "Report can only be created in pending/reviewing state." });
            }

            var normalizedSeverity = dto.Severity != null ? Normalize(dto.Severity) : "low";
            if (normalizedSeverity != null && !AllowedSeverities.Contains(normalizedSeverity))
                return BadRequest(new { message = "Severity is invalid." });

            if (string.IsNullOrWhiteSpace(dto.TargetId))
                return BadRequest(new { message = "TargetId is required." });

            if (string.IsNullOrWhiteSpace(dto.EvidenceUrl))
                return BadRequest(new { message = "EvidenceUrl is required." });

            var entity = new Report
            {
                ReportId = Guid.NewGuid().ToString(),
                UserId = dto.UserId,
                ReportTypeId = dto.ReportTypeId,
                TargetType = normalizedTargetType,
                TargetId = dto.TargetId.Trim(),
                Title = dto.Title,
                Content = dto.Content,
                Status = normalizedStatus,
                Severity = normalizedSeverity,
                EvidenceUrl = dto.EvidenceUrl.Trim(),
                CreatedAt = DateTime.Now,
                UpdatedAt = DateTime.Now
            };

            _context.Reports.Add(entity);
            await _context.SaveChangesAsync();

            var rt = await _context.ReportTypes.FindAsync(entity.ReportTypeId)!;

            return CreatedAtAction(nameof(GetReportById), new { id = entity.ReportId }, MapToDto(entity, rt));
        }

        // PUT: api/Report/{id}
        [HttpPut("{id}")]
        public async Task<IActionResult> UpdateReport(string id, [FromBody] UpdateReportDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var entity = await _context.Reports.FindAsync(id);
            if (entity == null)
                return NotFound(new { message = "Report not found." });

            var typeExists = await _context.ReportTypes.AnyAsync(rt => rt.ReportTypeId == dto.ReportTypeId);
            if (!typeExists)
                return BadRequest(new { message = "ReportType does not exist." });

            var normalizedStatus = Normalize(dto.Status);
            if (!AllowedStatuses.Contains(normalizedStatus))
            {
                return BadRequest(new { message = "Status is invalid." });
            }

            var normalizedSeverity = dto.Severity != null ? Normalize(dto.Severity) : entity.Severity;
            if (normalizedSeverity != null && !AllowedSeverities.Contains(normalizedSeverity))
            {
                return BadRequest(new { message = "Severity is invalid." });
            }

            var nextHandledBy = dto.HandledBy ?? entity.HandledBy;
            var nextHandledAt = dto.HandledAt ?? entity.HandledAt;
            var nextAdminNote = dto.AdminNote ?? entity.AdminNote;

            if (RequiresHandlingDetails(normalizedStatus))
            {
                if (string.IsNullOrWhiteSpace(nextHandledBy) || nextHandledAt == null || string.IsNullOrWhiteSpace(nextAdminNote))
                {
                    return BadRequest(new { message = "HandledBy, HandledAt và AdminNote là bắt buộc khi báo cáo không còn ở trạng thái pending/reviewing." });
                }
            }

            if (!string.IsNullOrWhiteSpace(dto.EvidenceUrl))
            {
                entity.EvidenceUrl = dto.EvidenceUrl!;
            }

            if (string.IsNullOrWhiteSpace(entity.EvidenceUrl))
            {
                return BadRequest(new { message = "EvidenceUrl không được để trống." });
            }

            entity.ReportTypeId = dto.ReportTypeId;
            entity.Status = normalizedStatus;
            entity.Severity = normalizedSeverity ?? entity.Severity;
            entity.Title = dto.Title ?? entity.Title;
            entity.Content = dto.Content ?? entity.Content;
            entity.HandledBy = nextHandledBy;
            entity.HandledAt = nextHandledAt;
            entity.AdminNote = nextAdminNote;
            entity.UpdatedAt = DateTime.Now;

            _context.Reports.Update(entity);
            await _context.SaveChangesAsync();

            return NoContent();
        }

        // DELETE: api/Report/{id}
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteReport(string id)
        {
            var entity = await _context.Reports.FindAsync(id);
            if (entity == null)
                return NotFound(new { message = "Report not found." });

            _context.Reports.Remove(entity);
            await _context.SaveChangesAsync();
            return NoContent();
        }
        private static readonly Expression<Func<Report, ReportDto>> ReportProjection = report => new ReportDto
        {
            ReportId = EF.Property<string?>(report, nameof(Report.ReportId)) ?? string.Empty,
            UserId = EF.Property<string?>(report, nameof(Report.UserId)) ?? string.Empty,
            TargetType = EF.Property<string?>(report, nameof(Report.TargetType)) ?? string.Empty,
            TargetId = EF.Property<string?>(report, nameof(Report.TargetId)) ?? string.Empty,
            ReportTypeId = report.ReportTypeId,
            Title = report.Title,
            Content = report.Content,
            Status = EF.Property<string?>(report, nameof(Report.Status)) ?? string.Empty,
            Severity = report.Severity,
            EvidenceUrl = EF.Property<string?>(report, nameof(Report.EvidenceUrl)) ?? string.Empty,
            HandledBy = report.HandledBy,
            HandledAt = report.HandledAt,
            AdminNote = report.AdminNote,
            CreatedAt = report.CreatedAt,
            UpdatedAt = report.UpdatedAt,
            ReportType = report.ReportType == null
                ? null
                : new ReportTypeDto
                {
                    ReportTypeId = report.ReportType.ReportTypeId,
                    Name = EF.Property<string?>(report.ReportType, nameof(ReportType.Name)) ?? string.Empty,
                    Description = report.ReportType.Description,
                    CreatedDate = report.ReportType.CreatedDate
                }
        };

        private static ReportDto MapToDto(Report report, ReportType? reportType = null)
        {
            var rt = reportType ?? report.ReportType;
            return new ReportDto
            {
                ReportId = report.ReportId,
                UserId = report.UserId,
                TargetType = report.TargetType,
                TargetId = report.TargetId,
                ReportTypeId = report.ReportTypeId,
                Title = report.Title,
                Content = report.Content,
                Status = report.Status,
                Severity = report.Severity,
                EvidenceUrl = report.EvidenceUrl,
                HandledBy = report.HandledBy,
                HandledAt = report.HandledAt,
                AdminNote = report.AdminNote,
                CreatedAt = report.CreatedAt,
                UpdatedAt = report.UpdatedAt,
                ReportType = rt != null
                    ? new ReportTypeDto
                    {
                        ReportTypeId = rt.ReportTypeId,
                        Name = rt.Name,
                        Description = rt.Description,
                        CreatedDate = rt.CreatedDate
                    }
                    : null
            };
        }

        private static string Normalize(string value) => value?.Trim().ToLowerInvariant() ?? string.Empty;

        private static bool RequiresHandlingDetails(string status) =>
            status is "resolved" or "rejected" or "banned";
    }
}
