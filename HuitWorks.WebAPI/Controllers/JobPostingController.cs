using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using HuitWorks.WebAPI.Data;
using HuitWorks.WebAPI.DTOs;
using HuitWorks.WebAPI.Models;
using HuitWorks.WebAPI.Services;
using Microsoft.Extensions.Logging;

namespace HuitWorks.WebAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class JobPostingController : ControllerBase
    {
        private const int DefaultPageSize = 20;
        private const int MaxPageSize = 100;

        private readonly JobConnectDbContext _context;
        private readonly IGeocodingService _geocodingService;
        private readonly ISpatialQueryService _spatialQueryService;
        private readonly ILogger<JobPostingController> _logger;

        public JobPostingController(
            JobConnectDbContext context,
            IGeocodingService geocodingService,
            ISpatialQueryService spatialQueryService,
            ILogger<JobPostingController> logger)
        {
            _context = context;
            _geocodingService = geocodingService;
            _spatialQueryService = spatialQueryService;
            _logger = logger;
        }

        private string? GetCurrentUserId()
            => User.FindFirst(ClaimTypes.NameIdentifier)?.Value
               ?? User.FindFirst("sub")?.Value;

        // ---------------------------------------------------------------------
        // GET: api/jobposting  (còn hạn, open|waiting)
        // ---------------------------------------------------------------------
        [HttpGet]
        public async Task<ActionResult<PagedResponseDto<JobPostingDto>>> GetAll(
            [FromQuery] string? category = null,
            [FromQuery] string? urgencyLevel = null,
            [FromQuery] string? workSchedule = null,
            [FromQuery] bool? isUrgent = null,
            [FromQuery] int pageNumber = 1,
            [FromQuery] int pageSize = DefaultPageSize)
        {
            if (pageNumber < 1)
                return BadRequest(new { message = "pageNumber phải lớn hơn hoặc bằng 1." });

            if (pageSize < 1)
                return BadRequest(new { message = "pageSize phải lớn hơn hoặc bằng 1." });

            pageSize = Math.Min(pageSize, MaxPageSize);

            var baseQuery = _context.JobPostings
                .AsNoTracking()
                .Where(jp => (jp.ApplicationDeadline == null || jp.ApplicationDeadline >= DateTime.Now))
                .Where(jp => jp.PostStatus == "open" || jp.PostStatus == "waiting")
                .AsQueryable();

            // Apply filters
            if (!string.IsNullOrEmpty(category))
                baseQuery = baseQuery.Where(jp => jp.IdCategory == category || jp.JobCategory == category);

            if (!string.IsNullOrEmpty(urgencyLevel))
                baseQuery = baseQuery.Where(jp => jp.UrgencyLevel == urgencyLevel);

            if (!string.IsNullOrEmpty(workSchedule))
                baseQuery = baseQuery.Where(jp => jp.WorkSchedule == workSchedule);

            if (isUrgent.HasValue)
                baseQuery = baseQuery.Where(jp => jp.IsUrgent == isUrgent.Value);

            var totalItems = await baseQuery.CountAsync();
            var totalPages = totalItems == 0
                ? 0
                : (int)Math.Ceiling(totalItems / (double)pageSize);

            var skip = (pageNumber - 1) * pageSize;

            var pagedIds = await baseQuery
                .OrderByDescending(jp => jp.IsFeatured)
                .ThenByDescending(jp => jp.CreatedAt)
                .ThenBy(jp => jp.IdJobPost)
                .Select(jp => jp.IdJobPost)
                .Skip(skip)
                .Take(pageSize)
                .ToListAsync();

            var result = new List<JobPostingDto>();
            if (pagedIds.Count > 0)
            {
                var idOrder = pagedIds
                    .Select((id, index) => new { id, index })
                    .ToDictionary(x => x.id, x => x.index);

                // Project directly to avoid entity materialization issues when legacy rows contain NULL string values.
                var jobs = await _context.JobPostings
                    .AsNoTracking()
                    .Where(jp => pagedIds.Contains(jp.IdJobPost))
                    .Select(jp => new
                    {
                        jp.IdJobPost,
                        Title = jp.Title ?? string.Empty,
                        Description = jp.Description ?? string.Empty,
                        jp.Requirements,
                        jp.Salary,
                        Location = jp.Location ?? string.Empty,
                        jp.Latitude,
                        jp.Longitude,
                        WorkType = jp.WorkType ?? string.Empty,
                        ExperienceLevel = jp.ExperienceLevel ?? string.Empty,
                        jp.IdCompany,
                        jp.IdUser,
                        jp.ApplicationDeadline,
                        jp.Benefits,
                        jp.CreatedAt,
                        jp.UpdatedAt,
                        jp.IsFeatured,
                        PostStatus = jp.PostStatus ?? "open",
                        jp.IdCategory,
                        jp.JobCategory,
                        UrgencyLevel = jp.UrgencyLevel ?? "normal",
                        jp.WorkSchedule,
                        jp.MinHoursPerWeek,
                        jp.MaxHoursPerWeek,
                        jp.WorkDaysPerWeek,
                        jp.ProjectDuration,
                        jp.SeasonalStartDate,
                        jp.SeasonalEndDate,
                        jp.HourlyRate,
                        jp.DailyRate,
                        jp.ProjectBudget,
                        jp.IsSeasonal,
                        jp.IsUrgent
                    })
                    .ToListAsync();

                var companyIds = jobs
                    .Where(j => !string.IsNullOrEmpty(j.IdCompany))
                    .Select(j => j.IdCompany!)
                    .Distinct()
                    .ToList();

                var userIds = jobs
                    .Where(j => !string.IsNullOrEmpty(j.IdUser))
                    .Select(j => j.IdUser!)
                    .Distinct()
                    .ToList();

                var categoryIds = jobs
                    .Where(j => !string.IsNullOrEmpty(j.IdCategory))
                    .Select(j => j.IdCategory!)
                    .Distinct()
                    .ToList();

                var companies = !companyIds.Any()
                    ? new List<CompanyDto>()
                    : await _context.Companies
                        .AsNoTracking()
                        .Where(c => companyIds.Contains(c.IdCompany))
                        .Select(c => new CompanyDto
                        {
                            IdCompany = c.IdCompany ?? string.Empty,
                            CompanyName = c.CompanyName ?? string.Empty,
                            LogoCompany = c.LogoCompany,
                            Address = c.Address,
                            Industry = c.Industry
                        })
                        .ToListAsync();

                var users = !userIds.Any()
                    ? new List<UserDto>()
                    : await _context.Users
                        .AsNoTracking()
                        .Where(u => userIds.Contains(u.IdUser!))
                        .Select(u => new UserDto
                        {
                            IdUser = u.IdUser ?? string.Empty,
                            UserName = u.UserName ?? string.Empty,
                            Email = u.Email ?? string.Empty,
                            AvatarUrl = u.AvatarUrl
                        })
                        .ToListAsync();

                var categories = !categoryIds.Any()
                    ? new List<JobCategoryDto>()
                    : await _context.JobCategories
                        .AsNoTracking()
                        .Where(c => categoryIds.Contains(c.IdCategory))
                        .Select(c => new JobCategoryDto
                        {
                            IdCategory = c.IdCategory ?? string.Empty,
                            CategoryName = c.CategoryName ?? string.Empty,
                            CategoryCode = c.CategoryCode ?? string.Empty,
                            Description = c.Description,
                            Icon = c.Icon,
                            IsActive = c.IsActive,
                            DisplayOrder = c.DisplayOrder
                        })
                        .ToListAsync();

                var workSchedules = await _context.JobWorkSchedules
                    .AsNoTracking()
                    .Where(ws => pagedIds.Contains(ws.IdJobPost))
                    .Select(ws => new JobWorkScheduleDto
                    {
                        IdSchedule = ws.IdSchedule ?? string.Empty,
                        IdJobPost = ws.IdJobPost ?? string.Empty,
                        ScheduleType = ws.ScheduleType ?? string.Empty,
                        StartTime = ws.StartTime,
                        EndTime = ws.EndTime,
                        WorkingDays = ws.WorkingDays,
                        HoursPerDay = ws.HoursPerDay,
                        DaysPerWeek = ws.DaysPerWeek,
                        IsFlexible = ws.IsFlexible,
                        Notes = ws.Notes
                    })
                    .ToListAsync();

                var skills = await _context.JobSkills
                    .AsNoTracking()
                    .Where(s => pagedIds.Contains(s.IdJobPost))
                    .Select(s => new JobSkillDto
                    {
                        IdJobPost = s.IdJobPost ?? string.Empty,
                        SkillName = s.SkillName ?? string.Empty,
                        SkillLevel = s.SkillLevel ?? "basic",
                        IsRequired = s.IsRequired
                    })
                    .ToListAsync();

                var companyById = companies
                    .Where(c => !string.IsNullOrEmpty(c.IdCompany))
                    .ToDictionary(c => c.IdCompany, c => c);

                var userById = users
                    .Where(u => !string.IsNullOrEmpty(u.IdUser))
                    .ToDictionary(u => u.IdUser, u => u);

                var categoryById = categories
                    .Where(c => !string.IsNullOrEmpty(c.IdCategory))
                    .ToDictionary(c => c.IdCategory, c => c);

                var schedulesByJob = workSchedules
                    .GroupBy(ws => ws.IdJobPost)
                    .ToDictionary(g => g.Key, g => g.ToList());

                var skillsByJob = skills
                    .GroupBy(s => s.IdJobPost)
                    .ToDictionary(g => g.Key, g => g.ToList());

                result = jobs
                    .OrderBy(j => idOrder[j.IdJobPost])
                    .Select(j => new JobPostingDto
                    {
                        IdJobPost = j.IdJobPost,
                        Title = j.Title,
                        Description = j.Description,
                        Requirements = j.Requirements,
                        Salary = j.Salary,
                        Location = j.Location,
                        Latitude = j.Latitude,
                        Longitude = j.Longitude,
                        WorkType = j.WorkType,
                        ExperienceLevel = j.ExperienceLevel,
                        IdCompany = j.IdCompany,
                        IdUser = j.IdUser,
                        ApplicationDeadline = j.ApplicationDeadline,
                        Benefits = j.Benefits,
                        CreatedAt = j.CreatedAt,
                        UpdatedAt = j.UpdatedAt,
                        IsFeatured = j.IsFeatured,
                        PostStatus = j.PostStatus,
                        IdCategory = j.IdCategory,
                        JobCategory = j.JobCategory,
                        UrgencyLevel = j.UrgencyLevel,
                        WorkSchedule = j.WorkSchedule,
                        MinHoursPerWeek = j.MinHoursPerWeek,
                        MaxHoursPerWeek = j.MaxHoursPerWeek,
                        WorkDaysPerWeek = j.WorkDaysPerWeek,
                        ProjectDuration = j.ProjectDuration,
                        SeasonalStartDate = j.SeasonalStartDate,
                        SeasonalEndDate = j.SeasonalEndDate,
                        HourlyRate = j.HourlyRate,
                        DailyRate = j.DailyRate,
                        ProjectBudget = j.ProjectBudget,
                        IsSeasonal = j.IsSeasonal,
                        IsUrgent = j.IsUrgent,
                        Company = !string.IsNullOrEmpty(j.IdCompany) && companyById.TryGetValue(j.IdCompany, out var companyDto)
                            ? companyDto
                            : null,
                        User = !string.IsNullOrEmpty(j.IdUser) && userById.TryGetValue(j.IdUser, out var userDto)
                            ? userDto
                            : null,
                        Category = !string.IsNullOrEmpty(j.IdCategory) && categoryById.TryGetValue(j.IdCategory, out var categoryDto)
                            ? categoryDto
                            : null,
                        WorkSchedules = schedulesByJob.TryGetValue(j.IdJobPost, out var scheduleDtos)
                            ? scheduleDtos
                            : new List<JobWorkScheduleDto>(),
                        Skills = skillsByJob.TryGetValue(j.IdJobPost, out var skillDtos)
                            ? skillDtos
                            : new List<JobSkillDto>()
                    })
                    .ToList();
            }
            return Ok(new PagedResponseDto<JobPostingDto>
            {
                Items = result,
                Pagination = new PaginationMetadataDto
                {
                    PageNumber = pageNumber,
                    PageSize = pageSize,
                    TotalItems = totalItems,
                    TotalPages = totalPages,
                    HasPreviousPage = pageNumber > 1,
                    HasNextPage = pageNumber < totalPages
                }
            });
        }

        // ---------------------------------------------------------------------
        // GET: api/jobposting/all (quản trị)
        // ---------------------------------------------------------------------
        [HttpGet("all")]
        public async Task<ActionResult<IEnumerable<JobPostingDto>>> GetAllIncludingExpired()
        {
            var jobPostings = await _context.JobPostings
                .Include(jp => jp.Company)
                .Include(jp => jp.User)
                .Include(jp => jp.Category)
                .Include(jp => jp.WorkSchedules)
                .Include(jp => jp.Skills)
                .OrderByDescending(jp => jp.CreatedAt)
                .ToListAsync();

            var result = jobPostings.Select(MapToDto).ToList();
            return Ok(result);
        }

        // ---------------------------------------------------------------------
        // GET: api/jobposting/featured
        // ---------------------------------------------------------------------
        [HttpGet("featured")]
        public async Task<ActionResult<IEnumerable<JobPostingDto>>> GetAllFeatured()
        {
            var now = DateTime.Now;

            // Base query: chỉ lấy job còn hiệu lực (open/waiting, chưa hết hạn)
            var baseQuery = _context.JobPostings
                .Where(jp =>
                    (jp.ApplicationDeadline == null || jp.ApplicationDeadline >= now) &&
                    (jp.PostStatus == "open" || jp.PostStatus == "waiting"));

            // Đếm số lượt ứng tuyển theo job
            var popularQuery = from jp in baseQuery
                               join app in _context.JobApplications
                                   on jp.IdJobPost equals app.IdJobPost into appGroup
                               select new
                               {
                                   Job = jp,
                                   ApplicationCount = appGroup.Count()
                               };

            var popularList = await popularQuery
                .OrderByDescending(x => x.ApplicationCount)
                .ThenByDescending(x => x.Job.CreatedAt)
                .Take(100)
                .Select(x => x.Job)
                .Include(jp => jp.Company)
                .Include(jp => jp.User)
                .Include(jp => jp.Category)
                .Include(jp => jp.WorkSchedules)
                .Include(jp => jp.Skills)
                .ToListAsync();

            List<JobPosting> finalJobs;

            // Nếu không có job nào có ứng tuyển, fallback về 100 job mới nhất
            if (!popularList.Any() ||
                !(await _context.JobApplications.AnyAsync()))
            {
                finalJobs = await baseQuery
                    .OrderByDescending(jp => jp.CreatedAt)
                    .Take(100)
                    .Include(jp => jp.Company)
                    .Include(jp => jp.User)
                    .Include(jp => jp.Category)
                    .Include(jp => jp.WorkSchedules)
                    .Include(jp => jp.Skills)
                    .ToListAsync();
            }
            else
            {
                finalJobs = popularList;
            }

            var result = finalJobs.Select(MapToDto).ToList();
            return Ok(result);
        }

        // ---------------------------------------------------------------------
        // GET: api/jobposting/company/{companyId}
        // ---------------------------------------------------------------------
        [HttpGet("company/{companyId}")]
        public async Task<ActionResult<IEnumerable<JobPostingDto>>> GetByCompany(string companyId)
        {
            if (string.IsNullOrWhiteSpace(companyId))
            {
                return BadRequest(new { message = "companyId là bắt buộc." });
            }

            var normalizedInput = companyId.Trim();

            // Hỗ trợ trường hợp client truyền idUser của recruiter thay vì idCompany.
            var resolvedCompanyId = await _context.RecruiterInfo
                .AsNoTracking()
                .Where(r => r.IdUser == normalizedInput && !string.IsNullOrWhiteSpace(r.IdCompany))
                .Select(r => r.IdCompany!)
                .FirstOrDefaultAsync();

            if (string.IsNullOrWhiteSpace(resolvedCompanyId))
            {
                resolvedCompanyId = normalizedInput;
            }

            // Lấy danh sách recruiter thuộc công ty để fallback cho các job cũ chưa set IdCompany.
            var recruiterUserIds = await _context.RecruiterInfo
                .AsNoTracking()
                .Where(r => r.IdCompany != null && r.IdCompany.ToLower() == resolvedCompanyId.ToLower())
                .Select(r => r.IdUser)
                .Distinct()
                .ToListAsync();

            // Project trực tiếp để tránh materialize entity legacy có string NULL gây InvalidCastException.
            var jobs = await _context.JobPostings
                .AsNoTracking()
                .Where(jp =>
                    (!string.IsNullOrWhiteSpace(jp.IdCompany) &&
                     jp.IdCompany!.ToLower() == resolvedCompanyId.ToLower()) ||
                    (string.IsNullOrWhiteSpace(jp.IdCompany) &&
                     jp.IdUser != null &&
                     recruiterUserIds.Contains(jp.IdUser)) ||
                    (jp.IdUser != null && jp.IdUser == normalizedInput))
                .OrderByDescending(jp => jp.CreatedAt)
                .Select(jp => new
                {
                    jp.IdJobPost,
                    Title = jp.Title ?? string.Empty,
                    Description = jp.Description ?? string.Empty,
                    jp.Requirements,
                    jp.Salary,
                    Location = jp.Location ?? string.Empty,
                    jp.Latitude,
                    jp.Longitude,
                    WorkType = jp.WorkType ?? string.Empty,
                    ExperienceLevel = jp.ExperienceLevel ?? string.Empty,
                    jp.IdCompany,
                    jp.IdUser,
                    jp.ApplicationDeadline,
                    jp.Benefits,
                    jp.CreatedAt,
                    jp.UpdatedAt,
                    jp.IsFeatured,
                    PostStatus = jp.PostStatus ?? "open",
                    jp.IdCategory,
                    jp.JobCategory,
                    UrgencyLevel = jp.UrgencyLevel ?? "normal",
                    jp.WorkSchedule,
                    jp.MinHoursPerWeek,
                    jp.MaxHoursPerWeek,
                    jp.WorkDaysPerWeek,
                    jp.ProjectDuration,
                    jp.SeasonalStartDate,
                    jp.SeasonalEndDate,
                    jp.HourlyRate,
                    jp.DailyRate,
                    jp.ProjectBudget,
                    jp.IsSeasonal,
                    jp.IsUrgent
                })
                .ToListAsync();

            if (!jobs.Any())
            {
                _logger.LogInformation(
                    "GetByCompany(companyId: {InputCompanyId}, resolvedCompanyId: {ResolvedCompanyId}) => 0 jobs",
                    normalizedInput,
                    resolvedCompanyId);
                return Ok(new List<JobPostingDto>());
            }

            var jobIds = jobs.Select(j => j.IdJobPost).Distinct().ToList();

            var companyIds = jobs
                .Where(j => !string.IsNullOrEmpty(j.IdCompany))
                .Select(j => j.IdCompany!)
                .Distinct()
                .ToList();

            var userIds = jobs
                .Where(j => !string.IsNullOrEmpty(j.IdUser))
                .Select(j => j.IdUser!)
                .Distinct()
                .ToList();

            var categoryIds = jobs
                .Where(j => !string.IsNullOrEmpty(j.IdCategory))
                .Select(j => j.IdCategory!)
                .Distinct()
                .ToList();

            var companies = !companyIds.Any()
                ? new List<CompanyDto>()
                : await _context.Companies
                    .AsNoTracking()
                    .Where(c => companyIds.Contains(c.IdCompany))
                    .Select(c => new CompanyDto
                    {
                        IdCompany = c.IdCompany ?? string.Empty,
                        CompanyName = c.CompanyName ?? string.Empty,
                        LogoCompany = c.LogoCompany,
                        Address = c.Address,
                        Industry = c.Industry
                    })
                    .ToListAsync();

            var users = !userIds.Any()
                ? new List<UserDto>()
                : await _context.Users
                    .AsNoTracking()
                    .Where(u => userIds.Contains(u.IdUser!))
                    .Select(u => new UserDto
                    {
                        IdUser = u.IdUser ?? string.Empty,
                        UserName = u.UserName ?? string.Empty,
                        Email = u.Email ?? string.Empty,
                        AvatarUrl = u.AvatarUrl
                    })
                    .ToListAsync();

            var categories = !categoryIds.Any()
                ? new List<JobCategoryDto>()
                : await _context.JobCategories
                    .AsNoTracking()
                    .Where(c => categoryIds.Contains(c.IdCategory))
                    .Select(c => new JobCategoryDto
                    {
                        IdCategory = c.IdCategory ?? string.Empty,
                        CategoryName = c.CategoryName ?? string.Empty,
                        CategoryCode = c.CategoryCode ?? string.Empty,
                        Description = c.Description,
                        Icon = c.Icon,
                        IsActive = c.IsActive,
                        DisplayOrder = c.DisplayOrder
                    })
                    .ToListAsync();

            var workSchedules = await _context.JobWorkSchedules
                .AsNoTracking()
                .Where(ws => jobIds.Contains(ws.IdJobPost))
                .Select(ws => new JobWorkScheduleDto
                {
                    IdSchedule = ws.IdSchedule ?? string.Empty,
                    IdJobPost = ws.IdJobPost ?? string.Empty,
                    ScheduleType = ws.ScheduleType ?? string.Empty,
                    StartTime = ws.StartTime,
                    EndTime = ws.EndTime,
                    WorkingDays = ws.WorkingDays,
                    HoursPerDay = ws.HoursPerDay,
                    DaysPerWeek = ws.DaysPerWeek,
                    IsFlexible = ws.IsFlexible,
                    Notes = ws.Notes
                })
                .ToListAsync();

            var skills = await _context.JobSkills
                .AsNoTracking()
                .Where(s => jobIds.Contains(s.IdJobPost))
                .Select(s => new JobSkillDto
                {
                    IdJobPost = s.IdJobPost ?? string.Empty,
                    SkillName = s.SkillName ?? string.Empty,
                    SkillLevel = s.SkillLevel ?? "basic",
                    IsRequired = s.IsRequired
                })
                .ToListAsync();

            var companyById = companies
                .Where(c => !string.IsNullOrEmpty(c.IdCompany))
                .ToDictionary(c => c.IdCompany, c => c);

            var userById = users
                .Where(u => !string.IsNullOrEmpty(u.IdUser))
                .ToDictionary(u => u.IdUser, u => u);

            var categoryById = categories
                .Where(c => !string.IsNullOrEmpty(c.IdCategory))
                .ToDictionary(c => c.IdCategory, c => c);

            var schedulesByJob = workSchedules
                .GroupBy(ws => ws.IdJobPost)
                .ToDictionary(g => g.Key, g => g.ToList());

            var skillsByJob = skills
                .GroupBy(s => s.IdJobPost)
                .ToDictionary(g => g.Key, g => g.ToList());

            var result = jobs.Select(j => new JobPostingDto
            {
                IdJobPost = j.IdJobPost,
                Title = j.Title,
                Description = j.Description,
                Requirements = j.Requirements,
                Salary = j.Salary,
                Location = j.Location,
                Latitude = j.Latitude,
                Longitude = j.Longitude,
                WorkType = j.WorkType,
                ExperienceLevel = j.ExperienceLevel,
                IdCompany = j.IdCompany,
                IdUser = j.IdUser,
                ApplicationDeadline = j.ApplicationDeadline,
                Benefits = j.Benefits,
                CreatedAt = j.CreatedAt,
                UpdatedAt = j.UpdatedAt,
                IsFeatured = j.IsFeatured,
                PostStatus = j.PostStatus,
                IdCategory = j.IdCategory,
                JobCategory = j.JobCategory,
                UrgencyLevel = j.UrgencyLevel,
                WorkSchedule = j.WorkSchedule,
                MinHoursPerWeek = j.MinHoursPerWeek,
                MaxHoursPerWeek = j.MaxHoursPerWeek,
                WorkDaysPerWeek = j.WorkDaysPerWeek,
                ProjectDuration = j.ProjectDuration,
                SeasonalStartDate = j.SeasonalStartDate,
                SeasonalEndDate = j.SeasonalEndDate,
                HourlyRate = j.HourlyRate,
                DailyRate = j.DailyRate,
                ProjectBudget = j.ProjectBudget,
                IsSeasonal = j.IsSeasonal,
                IsUrgent = j.IsUrgent,
                Company = !string.IsNullOrEmpty(j.IdCompany) && companyById.TryGetValue(j.IdCompany, out var companyDto)
                    ? companyDto
                    : null,
                User = !string.IsNullOrEmpty(j.IdUser) && userById.TryGetValue(j.IdUser, out var userDto)
                    ? userDto
                    : null,
                Category = !string.IsNullOrEmpty(j.IdCategory) && categoryById.TryGetValue(j.IdCategory, out var categoryDto)
                    ? categoryDto
                    : null,
                WorkSchedules = schedulesByJob.TryGetValue(j.IdJobPost, out var scheduleDtos)
                    ? scheduleDtos
                    : new List<JobWorkScheduleDto>(),
                Skills = skillsByJob.TryGetValue(j.IdJobPost, out var skillDtos)
                    ? skillDtos
                    : new List<JobSkillDto>()
            }).ToList();

            _logger.LogInformation(
                "GetByCompany(companyId: {InputCompanyId}, resolvedCompanyId: {ResolvedCompanyId}) => {JobCount} jobs",
                normalizedInput,
                resolvedCompanyId,
                result.Count);

            return Ok(result);
        }

        // ---------------------------------------------------------------------
        // GET: api/jobposting/search?locationQuery=...
        // ---------------------------------------------------------------------
        [HttpGet("search")]
        public async Task<ActionResult<IEnumerable<JobPostingDto>>> SearchJobs([FromQuery] string? locationQuery)
        {
            var query = _context.JobPostings
                .Where(jp => jp.PostStatus == "open" || jp.PostStatus == "waiting")
                .Include(jp => jp.Company)
                .Include(jp => jp.User)
                .Include(jp => jp.Category)
                .Include(jp => jp.WorkSchedules)
                .Include(jp => jp.Skills)
                .AsQueryable();

            if (string.IsNullOrWhiteSpace(locationQuery))
                return BadRequest(new { message = "locationQuery là bắt buộc." });

            var term = locationQuery.Trim().ToLower();
            query = query.Where(jp =>
                jp.Location != null &&
                jp.Location.ToLower().Contains(term) &&
                (jp.ApplicationDeadline == null || jp.ApplicationDeadline >= DateTime.Now)  // <-- thêm ngoặc
            );

            var results = await query
                .OrderByDescending(jp => jp.IsFeatured)
                .ThenByDescending(jp => jp.CreatedAt)
                .ToListAsync();

            var mappedResults = results.Select(MapToDto).ToList();
            _logger.LogInformation("Found {Count} jobs for locationQuery: '{LocationQuery}'", mappedResults.Count, locationQuery);
            return Ok(mappedResults);
        }

        // ---------------------------------------------------------------------
        // GET: api/jobposting/{id}
        // ---------------------------------------------------------------------
        [HttpGet("{id}")]
        public async Task<ActionResult<JobPostingDto>> GetById(string id)
        {
            var job = await _context.JobPostings
                .AsNoTracking()
                .Where(jp => jp.IdJobPost == id)
                .Select(jp => new
                {
                    jp.IdJobPost,
                    Title = jp.Title ?? string.Empty,
                    Description = jp.Description ?? string.Empty,
                    jp.Requirements,
                    jp.Salary,
                    Location = jp.Location ?? string.Empty,
                    jp.Latitude,
                    jp.Longitude,
                    WorkType = jp.WorkType ?? string.Empty,
                    ExperienceLevel = jp.ExperienceLevel ?? string.Empty,
                    jp.IdCompany,
                    jp.IdUser,
                    jp.ApplicationDeadline,
                    jp.Benefits,
                    jp.CreatedAt,
                    jp.UpdatedAt,
                    jp.IsFeatured,
                    PostStatus = jp.PostStatus ?? "open",
                    jp.IdCategory,
                    jp.JobCategory,
                    UrgencyLevel = jp.UrgencyLevel ?? "normal",
                    jp.WorkSchedule,
                    jp.MinHoursPerWeek,
                    jp.MaxHoursPerWeek,
                    jp.WorkDaysPerWeek,
                    jp.ProjectDuration,
                    jp.SeasonalStartDate,
                    jp.SeasonalEndDate,
                    jp.HourlyRate,
                    jp.DailyRate,
                    jp.ProjectBudget,
                    jp.IsSeasonal,
                    jp.IsUrgent
                })
                .FirstOrDefaultAsync();

            if (job == null)
                return NotFound(new { message = "Không tìm thấy tin tuyển dụng." });

            CompanyDto? company = null;
            if (!string.IsNullOrEmpty(job.IdCompany))
            {
                company = await _context.Companies
                    .AsNoTracking()
                    .Where(c => c.IdCompany == job.IdCompany)
                    .Select(c => new CompanyDto
                    {
                        IdCompany = c.IdCompany ?? string.Empty,
                        CompanyName = c.CompanyName ?? string.Empty,
                        TaxCode = c.TaxCode ?? string.Empty,
                        Address = c.Address,
                        Description = c.Description,
                        LogoCompany = c.LogoCompany,
                        WebsiteUrl = c.WebsiteUrl,
                        Scale = c.Scale ?? string.Empty,
                        Industry = c.Industry,
                        BusinessLicenseUrl = c.BusinessLicenseUrl,
                        Status = c.Status ?? string.Empty,
                        IsFeatured = c.IsFeatured,
                        CreatedAt = c.CreatedAt,
                        UpdatedAt = c.UpdatedAt
                    })
                    .FirstOrDefaultAsync();
            }

            UserDto? user = null;
            if (!string.IsNullOrEmpty(job.IdUser))
            {
                user = await _context.Users
                    .AsNoTracking()
                    .Where(u => u.IdUser == job.IdUser)
                    .Select(u => new UserDto
                    {
                        IdUser = u.IdUser ?? string.Empty,
                        UserName = u.UserName ?? string.Empty,
                        Email = u.Email ?? string.Empty,
                        PhoneNumber = u.PhoneNumber,
                        Password = u.Password,
                        IdRole = u.IdRole,
                        AccountStatus = u.AccountStatus,
                        AvatarUrl = u.AvatarUrl,
                        SocialLogin = u.SocialLogin,
                        CreatedAt = u.CreatedAt,
                        UpdatedAt = u.UpdatedAt,
                        Gender = u.Gender,
                        Address = u.Address,
                        DateOfBirth = u.DateOfBirth
                    })
                    .FirstOrDefaultAsync();
            }

            JobCategoryDto? category = null;
            if (!string.IsNullOrEmpty(job.IdCategory))
            {
                category = await _context.JobCategories
                    .AsNoTracking()
                    .Where(c => c.IdCategory == job.IdCategory)
                    .Select(c => new JobCategoryDto
                    {
                        IdCategory = c.IdCategory ?? string.Empty,
                        CategoryName = c.CategoryName ?? string.Empty,
                        CategoryCode = c.CategoryCode ?? string.Empty,
                        Description = c.Description,
                        Icon = c.Icon,
                        IsActive = c.IsActive,
                        DisplayOrder = c.DisplayOrder
                    })
                    .FirstOrDefaultAsync();
            }

            var workSchedules = await _context.JobWorkSchedules
                .AsNoTracking()
                .Where(ws => ws.IdJobPost == id)
                .Select(ws => new JobWorkScheduleDto
                {
                    IdSchedule = ws.IdSchedule ?? string.Empty,
                    IdJobPost = ws.IdJobPost ?? string.Empty,
                    ScheduleType = ws.ScheduleType ?? string.Empty,
                    StartTime = ws.StartTime,
                    EndTime = ws.EndTime,
                    WorkingDays = ws.WorkingDays,
                    HoursPerDay = ws.HoursPerDay,
                    DaysPerWeek = ws.DaysPerWeek,
                    IsFlexible = ws.IsFlexible,
                    Notes = ws.Notes
                })
                .ToListAsync();

            var skills = await _context.JobSkills
                .AsNoTracking()
                .Where(s => s.IdJobPost == id)
                .Select(s => new JobSkillDto
                {
                    IdJobPost = s.IdJobPost ?? string.Empty,
                    SkillName = s.SkillName ?? string.Empty,
                    SkillLevel = s.SkillLevel ?? "basic",
                    IsRequired = s.IsRequired
                })
                .ToListAsync();

            return Ok(new JobPostingDto
            {
                IdJobPost = job.IdJobPost,
                Title = job.Title,
                Description = job.Description,
                Requirements = job.Requirements,
                Salary = job.Salary,
                Location = job.Location,
                Latitude = job.Latitude,
                Longitude = job.Longitude,
                WorkType = job.WorkType,
                ExperienceLevel = job.ExperienceLevel,
                IdCompany = job.IdCompany,
                IdUser = job.IdUser,
                ApplicationDeadline = job.ApplicationDeadline,
                Benefits = job.Benefits,
                CreatedAt = job.CreatedAt,
                UpdatedAt = job.UpdatedAt,
                IsFeatured = job.IsFeatured,
                PostStatus = job.PostStatus,
                IdCategory = job.IdCategory,
                JobCategory = job.JobCategory,
                UrgencyLevel = job.UrgencyLevel,
                WorkSchedule = job.WorkSchedule,
                MinHoursPerWeek = job.MinHoursPerWeek,
                MaxHoursPerWeek = job.MaxHoursPerWeek,
                WorkDaysPerWeek = job.WorkDaysPerWeek,
                ProjectDuration = job.ProjectDuration,
                SeasonalStartDate = job.SeasonalStartDate,
                SeasonalEndDate = job.SeasonalEndDate,
                HourlyRate = job.HourlyRate,
                DailyRate = job.DailyRate,
                ProjectBudget = job.ProjectBudget,
                IsSeasonal = job.IsSeasonal,
                IsUrgent = job.IsUrgent,
                Company = company,
                User = user,
                Category = category,
                WorkSchedules = workSchedules,
                Skills = skills
            });
        }

        // ---------------------------------------------------------------------
        // POST: api/jobposting  (API tự kiểm tra & trừ quota)
        // ---------------------------------------------------------------------
        [HttpPost]
        public async Task<IActionResult> Create([FromBody] CreateJobPostingDto dto)
        {
            if (!ModelState.IsValid) return BadRequest(ModelState);

            // 0) Phải có user
            var recruiterId = GetCurrentUserId();
            if (string.IsNullOrEmpty(recruiterId))
                return Unauthorized(new { message = "Bạn cần đăng nhập để đăng tin." });

            // 1) Công ty phải tồn tại (nếu có)
            if (!string.IsNullOrEmpty(dto.IdCompany))
            {
                var companyExists = await _context.Companies.AnyAsync(c => c.IdCompany == dto.IdCompany);
                if (!companyExists)
                    return BadRequest(new { message = $"Công ty '{dto.IdCompany}' không tồn tại." });
            }

            // Dùng transaction để đảm bảo nhất quán
            await using var tx = await _context.Database.BeginTransactionAsync();

            // 2) Lấy transaction còn hiệu lực & còn lượt
            // Nếu có IdCompany, tìm transaction của owner của công ty (sử dụng chung gói)
            // Nếu không có IdCompany, tìm transaction của recruiter hiện tại
            string? transactionUserId = recruiterId;
            string? ownerId = null;
            
            Console.WriteLine($"=== JobPosting Create - Transaction Lookup ===");
            Console.WriteLine($"RecruiterId: {recruiterId}");
            Console.WriteLine($"IdCompany from DTO: {dto.IdCompany}");
            
            if (!string.IsNullOrEmpty(dto.IdCompany))
            {
                // Tìm owner của công ty để sử dụng gói dịch vụ của owner
                var owner = await _context.RecruiterInfo
                    .Where(r => r.IdCompany == dto.IdCompany && 
                                r.IsOwner && 
                                r.Status == "Approved")
                    .FirstOrDefaultAsync();
                
                if (owner != null)
                {
                    ownerId = owner.IdUser;
                    transactionUserId = owner.IdUser;
                    Console.WriteLine($"✅ Found owner: {ownerId} for company: {dto.IdCompany}");
                }
                else
                {
                    Console.WriteLine($"⚠️ No owner found for company: {dto.IdCompany}, using recruiter's transaction");
                }
            }
            else
            {
                Console.WriteLine($"⚠️ No IdCompany provided, using recruiter's transaction");
            }
            
            Console.WriteLine($"Transaction UserId to search: {transactionUserId}");
            
            var activeTx = await _context.JobTransactions
                .Where(t => t.IdUser == transactionUserId &&
                            t.Status == "Completed" &&
                            t.ExpiryDate >= DateTime.Now &&
                            t.RemainingJobPosts > 0)
                .OrderByDescending(t => t.ExpiryDate)
                .FirstOrDefaultAsync();

            if (activeTx == null)
            {
                await tx.RollbackAsync();
                var errorMsg = !string.IsNullOrEmpty(dto.IdCompany) && !string.IsNullOrEmpty(ownerId)
                    ? $"Công ty không có quota đăng tin hợp lệ. Vui lòng liên hệ chủ công ty để mua gói dịch vụ."
                    : "Bạn không có quota đăng tin hợp lệ. Vui lòng mua gói dịch vụ.";
                Console.WriteLine($"❌ No active transaction found for userId: {transactionUserId}");
                return BadRequest(new { message = errorMsg });
            }
            
            Console.WriteLine($"✅ Found active transaction: {activeTx.IdTransaction}, RemainingJobPosts: {activeTx.RemainingJobPosts}");

            // 3) Geocode nếu thiếu tọa độ
            decimal? lat = dto.Latitude, lon = dto.Longitude;
            if ((!lat.HasValue || !lon.HasValue) && !string.IsNullOrWhiteSpace(dto.Location))
            {
                var coords = await _geocodingService.GetCoordinatesAsync(dto.Location);
                if (coords != null) { lat = coords.Latitude; lon = coords.Longitude; }
            }

            // 4) Tạo job
            var now = DateTime.Now;
            var newJob = new JobPosting
            {
                IdJobPost = Guid.NewGuid().ToString(),
                Title = dto.Title,
                Description = dto.Description,
                Requirements = dto.Requirements,
                Salary = dto.Salary,
                Location = dto.Location,
                Latitude = lat,
                Longitude = lon,
                WorkType = dto.WorkType,
                ExperienceLevel = dto.ExperienceLevel,
                IdCompany = dto.IdCompany,
                IdUser = recruiterId, // Lưu người đăng tin tuyển dụng
                ApplicationDeadline = dto.ApplicationDeadline,
                Benefits = dto.Benefits,
                CreatedAt = now,
                UpdatedAt = now,
                PostStatus = "open",
                IsFeatured = 0,
                // Các trường mới cho việc làm linh hoạt
                IdCategory = dto.IdCategory,
                JobCategory = dto.JobCategory,
                UrgencyLevel = dto.UrgencyLevel ?? "normal",
                WorkSchedule = dto.WorkSchedule,
                MinHoursPerWeek = dto.MinHoursPerWeek,
                MaxHoursPerWeek = dto.MaxHoursPerWeek,
                WorkDaysPerWeek = dto.WorkDaysPerWeek,
                ProjectDuration = dto.ProjectDuration,
                SeasonalStartDate = dto.SeasonalStartDate,
                SeasonalEndDate = dto.SeasonalEndDate,
                HourlyRate = dto.HourlyRate,
                DailyRate = dto.DailyRate,
                ProjectBudget = dto.ProjectBudget,
                IsSeasonal = dto.IsSeasonal,
                IsUrgent = dto.IsUrgent
            };

            // 5) Trừ quota & ghi log
            activeTx.RemainingJobPosts -= 1;
            if (activeTx.RemainingJobPosts < 0)
                return Conflict(new { message = "Quota đã hết, vui lòng mua gói mới." });

            _context.JobTransactions.Update(activeTx);

            _context.JobPostUsageLogs.Add(new JobPostUsageLog
            {
                IdLog = Guid.NewGuid().ToString(),
                IdTransaction = activeTx.IdTransaction,
                IdJobPost = newJob.IdJobPost,
                UsedAt = now
            });

            // 6) Lưu job
            _context.JobPostings.Add(newJob);

            // 7) Xử lý Skills nếu có - loại bỏ duplicate
            if (dto.Skills != null && dto.Skills.Any())
            {
                // Loại bỏ duplicate skills (case-insensitive)
                var uniqueSkills = dto.Skills
                    .Where(s => !string.IsNullOrWhiteSpace(s))
                    .Select(s => s.Trim())
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();
                
                foreach (var skillName in uniqueSkills)
                {
                    _context.JobSkills.Add(new JobSkill
                    {
                        IdJobPost = newJob.IdJobPost,
                        SkillName = skillName,
                        SkillLevel = "basic",
                        IsRequired = true
                    });
                }
            }

            await _context.SaveChangesAsync();
            await tx.CommitAsync();

            // 8) Load lại với includes để trả về đầy đủ
            var result = await _context.JobPostings
                .Include(jp => jp.Company)
                .Include(jp => jp.User)
                .Include(jp => jp.Category)
                .Include(jp => jp.WorkSchedules)
                .Include(jp => jp.Skills)
                .FirstOrDefaultAsync(jp => jp.IdJobPost == newJob.IdJobPost);

            return CreatedAtAction(nameof(GetById), new { id = newJob.IdJobPost }, MapToDto(result!));
        }

        // ---------------------------------------------------------------------
        // PUT: api/jobposting/{id}
        // ---------------------------------------------------------------------
        [HttpPut("{id}")]
        public async Task<IActionResult> Update(string id, [FromBody] UpdateJobPostingDto dto)
        {
            if (!ModelState.IsValid) return BadRequest(ModelState);

            var entity = await _context.JobPostings.FindAsync(id);
            if (entity == null) return NotFound(new { message = "Không tìm thấy tin tuyển dụng." });

            bool locationOrCoordsChanged = false;

            if (!string.IsNullOrEmpty(dto.Title)) entity.Title = dto.Title;
            if (!string.IsNullOrEmpty(dto.Description)) entity.Description = dto.Description;
            if (!string.IsNullOrEmpty(dto.Requirements)) entity.Requirements = dto.Requirements;
            entity.Salary = dto.Salary;

            if (!string.IsNullOrEmpty(dto.Location) && entity.Location != dto.Location)
            {
                entity.Location = dto.Location;
                locationOrCoordsChanged = true;
            }

            if (dto.Latitude.HasValue) { locationOrCoordsChanged |= entity.Latitude != dto.Latitude; entity.Latitude = dto.Latitude; }
            if (dto.Longitude.HasValue) { locationOrCoordsChanged |= entity.Longitude != dto.Longitude; entity.Longitude = dto.Longitude; }

            if (locationOrCoordsChanged && (!dto.Latitude.HasValue || !dto.Longitude.HasValue) && !string.IsNullOrWhiteSpace(entity.Location))
            {
                _logger.LogInformation("Re-geocoding job {JobId} for new address: {Location}", id, entity.Location);
                var coords = await _geocodingService.GetCoordinatesAsync(entity.Location);
                if (coords != null) { entity.Latitude = coords.Latitude; entity.Longitude = coords.Longitude; }
                else { entity.Latitude = null; entity.Longitude = null; }
            }

            if (!string.IsNullOrEmpty(dto.WorkType)) entity.WorkType = dto.WorkType;
            if (!string.IsNullOrEmpty(dto.ExperienceLevel)) entity.ExperienceLevel = dto.ExperienceLevel;
            entity.ApplicationDeadline = dto.ApplicationDeadline;
            entity.Benefits = string.IsNullOrEmpty(dto.Benefits) ? null : dto.Benefits;

            // Cập nhật các trường mới cho việc làm linh hoạt
            if (!string.IsNullOrEmpty(dto.IdCategory)) entity.IdCategory = dto.IdCategory;
            if (!string.IsNullOrEmpty(dto.JobCategory)) entity.JobCategory = dto.JobCategory;
            if (!string.IsNullOrEmpty(dto.UrgencyLevel)) entity.UrgencyLevel = dto.UrgencyLevel;
            if (!string.IsNullOrEmpty(dto.WorkSchedule)) entity.WorkSchedule = dto.WorkSchedule;
            if (dto.MinHoursPerWeek.HasValue) entity.MinHoursPerWeek = dto.MinHoursPerWeek;
            if (dto.MaxHoursPerWeek.HasValue) entity.MaxHoursPerWeek = dto.MaxHoursPerWeek;
            if (dto.WorkDaysPerWeek.HasValue) entity.WorkDaysPerWeek = dto.WorkDaysPerWeek;
            if (!string.IsNullOrEmpty(dto.ProjectDuration)) entity.ProjectDuration = dto.ProjectDuration;
            if (dto.SeasonalStartDate.HasValue) entity.SeasonalStartDate = dto.SeasonalStartDate;
            if (dto.SeasonalEndDate.HasValue) entity.SeasonalEndDate = dto.SeasonalEndDate;
            if (dto.HourlyRate.HasValue) entity.HourlyRate = dto.HourlyRate;
            if (dto.DailyRate.HasValue) entity.DailyRate = dto.DailyRate;
            if (dto.ProjectBudget.HasValue) entity.ProjectBudget = dto.ProjectBudget;
            if (dto.IsSeasonal.HasValue) entity.IsSeasonal = dto.IsSeasonal.Value;
            if (dto.IsUrgent.HasValue) entity.IsUrgent = dto.IsUrgent.Value;

            // Xử lý Skills nếu có - loại bỏ duplicate
            if (dto.Skills != null)
            {
                // Xóa skills cũ
                var existingSkills = await _context.JobSkills
                    .Where(js => js.IdJobPost == id)
                    .ToListAsync();
                _context.JobSkills.RemoveRange(existingSkills);

                // Thêm skills mới - loại bỏ duplicate
                if (dto.Skills.Any())
                {
                    var uniqueSkills = dto.Skills
                        .Where(s => !string.IsNullOrWhiteSpace(s))
                        .Select(s => s.Trim())
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .ToList();
                    
                    foreach (var skillName in uniqueSkills)
                    {
                        _context.JobSkills.Add(new JobSkill
                        {
                            IdJobPost = id,
                            SkillName = skillName,
                            SkillLevel = "basic",
                            IsRequired = true
                        });
                    }
                }
            }

            bool postStatusChangedToInvalid = false;
            if (!string.IsNullOrEmpty(dto.PostStatus))
            {
                if ((dto.PostStatus == "closed" || dto.PostStatus == "editing") && entity.PostStatus != dto.PostStatus)
                    postStatusChangedToInvalid = true;

                entity.PostStatus = dto.PostStatus;
            }
            else
            {
                // Nếu không có PostStatus trong dto, tự động chuyển từ "waiting" thành "open" khi chỉnh sửa
                if (entity.PostStatus == "waiting")
                {
                    entity.PostStatus = "open";
                }
            }

            entity.UpdatedAt = DateTime.Now;

            if (postStatusChangedToInvalid && (entity.PostStatus == "closed" || entity.PostStatus == "editing"))
            {
                var savedJobsToRemove = await _context.JobSaveds.Where(js => js.IdJobPost == id).ToListAsync();
                if (savedJobsToRemove.Any())
                {
                    _context.JobSaveds.RemoveRange(savedJobsToRemove);
                    _logger.LogInformation("Removed {Count} JobSaved for JobPosting {Id} due to status '{Status}'",
                        savedJobsToRemove.Count, id, entity.PostStatus);
                }
            }

            await _context.SaveChangesAsync();
            return NoContent();
        }

        // ---------------------------------------------------------------------
        // DELETE: api/jobposting/{id}
        // ---------------------------------------------------------------------
        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(string id)
        {
            var jobPosting = await _context.JobPostings.FindAsync(id);
            if (jobPosting == null) return NotFound(new { message = "Không tìm thấy tin tuyển dụng." });

            _context.JobPostings.Remove(jobPosting);
            await _context.SaveChangesAsync();
            return NoContent();
        }

        // ---------------------------------------------------------------------
        // PATCH: api/jobposting/{id}/status
        // ---------------------------------------------------------------------
        [HttpPatch("{id}/status")]
        public async Task<IActionResult> UpdateStatus(string id, [FromBody] UpdateStatusDto dto)
        {
            if (dto == null || string.IsNullOrWhiteSpace(dto.Status))
                return BadRequest(new { message = "Trường 'status' là bắt buộc." });

            var valid = new[] { "open", "closed", "waiting", "editing" };
            if (!valid.Contains(dto.Status.ToLower()))
                return BadRequest(new { message = $"Giá trị status không hợp lệ. Chỉ chấp nhận: {string.Join(", ", valid)}" });

            var job = await _context.JobPostings.FindAsync(id);
            if (job == null) return NotFound(new { message = "Không tìm thấy tin tuyển dụng." });

            job.PostStatus = dto.Status;
            job.UpdatedAt = DateTime.Now;

            _context.Entry(job).Property(j => j.PostStatus).IsModified = true;
            _context.Entry(job).Property(j => j.UpdatedAt).IsModified = true;

            await _context.SaveChangesAsync();
            return NoContent();
        }

        // ---------------------------------------------------------------------
        // GET: api/jobposting/nearby
        // ---------------------------------------------------------------------
        [HttpGet("nearby")]
        public async Task<ActionResult<IEnumerable<JobPostingWithDistanceDto>>> GetNearbyJobs([FromQuery] NearbyJobsRequestDto request)
        {
            if (!ModelState.IsValid) return BadRequest(ModelState);

            try
            {
                var nearbyJobs = await _spatialQueryService.GetNearbyJobsAsync(request);
                return Ok(nearbyJobs);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error searching nearby jobs: lat={Lat}, lon={Lon}, r={R}",
                    request.Latitude, request.Longitude, request.RadiusKm);
                return StatusCode(500, new { message = "Lỗi khi tìm kiếm công việc gần đây." });
            }
        }

        // POST: api/jobposting/area
        [HttpPost("area")]
        [Consumes("application/json")]
        public async Task<ActionResult<IEnumerable<JobPostingDto>>> GetJobsInArea(
            [FromBody] AreaJobsRequestDto request)
        {
            if (!ModelState.IsValid) return BadRequest(ModelState);
            if (request.Polygon == null || request.Polygon.Count < 3)
                return BadRequest(new { message = "Polygon phải có ít nhất 3 điểm." });

            try
            {
                var jobsInArea = await _spatialQueryService.GetJobsInAreaAsync(request);
                return Ok(jobsInArea);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error searching jobs in area (points={Cnt})",
                    request.Polygon?.Count ?? 0);
                return StatusCode(500, new { message = "Lỗi khi tìm kiếm công việc trong vùng." });
            }
        }
        // POST: api/jobposting/nearby
        [HttpPost("nearby")]
        [Consumes("application/json")]
        public async Task<ActionResult<IEnumerable<JobPostingWithDistanceDto>>> PostNearby(
            [FromBody] NearbyJobsRequestDto request)
        {
            if (!ModelState.IsValid) return BadRequest(ModelState);
            try
            {
                var nearbyJobs = await _spatialQueryService.GetNearbyJobsAsync(request);
                return Ok(nearbyJobs);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error searching nearby jobs: lat={Lat}, lon={Lon}, r={R}",
                    request.Latitude, request.Longitude, request.RadiusKm);
                return StatusCode(500, new { message = "Lỗi khi tìm kiếm công việc gần đây." });
            }
        }

        // ---------------------------------------------------------------------
        // Helper method: Map JobPosting to JobPostingDto
        // ---------------------------------------------------------------------
        private JobPostingDto MapToDto(JobPosting jp)
        {
            return new JobPostingDto
            {
                IdJobPost = jp.IdJobPost,
                Title = jp.Title,
                Description = jp.Description,
                Requirements = jp.Requirements,
                Salary = jp.Salary,
                Location = jp.Location,
                Latitude = jp.Latitude,
                Longitude = jp.Longitude,
                WorkType = jp.WorkType,
                ExperienceLevel = jp.ExperienceLevel,
                IdCompany = jp.IdCompany,
                ApplicationDeadline = jp.ApplicationDeadline,
                Benefits = jp.Benefits,
                CreatedAt = jp.CreatedAt,
                UpdatedAt = jp.UpdatedAt,
                IsFeatured = jp.IsFeatured,
                PostStatus = jp.PostStatus,
                // Các trường mới
                IdCategory = jp.IdCategory,
                JobCategory = jp.JobCategory,
                UrgencyLevel = jp.UrgencyLevel,
                WorkSchedule = jp.WorkSchedule,
                MinHoursPerWeek = jp.MinHoursPerWeek,
                MaxHoursPerWeek = jp.MaxHoursPerWeek,
                WorkDaysPerWeek = jp.WorkDaysPerWeek,
                ProjectDuration = jp.ProjectDuration,
                SeasonalStartDate = jp.SeasonalStartDate,
                SeasonalEndDate = jp.SeasonalEndDate,
                HourlyRate = jp.HourlyRate,
                DailyRate = jp.DailyRate,
                ProjectBudget = jp.ProjectBudget,
                IsSeasonal = jp.IsSeasonal,
                IsUrgent = jp.IsUrgent,
                IdUser = jp.IdUser,
                // Navigation properties
                Company = jp.Company == null ? null : new CompanyDto
                {
                    IdCompany = jp.Company.IdCompany,
                    CompanyName = jp.Company.CompanyName,
                    LogoCompany = jp.Company.LogoCompany,
                    Address = jp.Company.Address,
                    Industry = jp.Company.Industry
                },
                User = jp.User == null ? null : new UserDto
                {
                    IdUser = jp.User.IdUser,
                    UserName = jp.User.UserName,
                    Email = jp.User.Email,
                    AvatarUrl = jp.User.AvatarUrl
                },
                Category = jp.Category == null ? null : new JobCategoryDto
                {
                    IdCategory = jp.Category.IdCategory,
                    CategoryName = jp.Category.CategoryName,
                    CategoryCode = jp.Category.CategoryCode,
                    Description = jp.Category.Description,
                    Icon = jp.Category.Icon,
                    IsActive = jp.Category.IsActive,
                    DisplayOrder = jp.Category.DisplayOrder
                },
                WorkSchedules = jp.WorkSchedules?.Select(ws => new JobWorkScheduleDto
                {
                    IdSchedule = ws.IdSchedule,
                    IdJobPost = ws.IdJobPost,
                    ScheduleType = ws.ScheduleType,
                    StartTime = ws.StartTime,
                    EndTime = ws.EndTime,
                    WorkingDays = ws.WorkingDays,
                    HoursPerDay = ws.HoursPerDay,
                    DaysPerWeek = ws.DaysPerWeek,
                    IsFlexible = ws.IsFlexible,
                    Notes = ws.Notes
                }).ToList(),
                Skills = jp.Skills?.Select(s => new JobSkillDto
                {
                    IdJobPost = s.IdJobPost,
                    SkillName = s.SkillName,
                    SkillLevel = s.SkillLevel,
                    IsRequired = s.IsRequired
                }).ToList()
            };
        }

    }
}
