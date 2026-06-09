using HuitWorks.WebAPI.Data;
using HuitWorks.WebAPI.DTOs;
using HuitWorks.WebAPI.Models;
using Microsoft.EntityFrameworkCore;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace HuitWorks.WebAPI.Services
{
    public class JobRecommendationService : IJobRecommendationService
    {
        private readonly JobConnectDbContext _context;
        private readonly IGeocodingService _geocodingService;
        private readonly ILogger<JobRecommendationService> _logger;

        public JobRecommendationService(
            JobConnectDbContext context,
            IGeocodingService geocodingService,
            ILogger<JobRecommendationService> logger)
        {
            _context = context;
            _geocodingService = geocodingService;
            _logger = logger;
        }

        public async Task<List<JobRecommendationDto>> GetPersonalizedRecommendationsAsync(JobRecommendationRequestDto request)
        {
            try
            {
                // Lấy thông tin user và candidate
                var user = await _context.Users.FindAsync(request.UserId);
                var candidate = await _context.CandidateInfo
                    .FirstOrDefaultAsync(c => c.IdUser == request.UserId);

                if (user == null)
                {
                    _logger.LogWarning("User not found: {UserId}", request.UserId);
                    return new List<JobRecommendationDto>();
                }

                // Lấy danh sách job phù hợp
                var jobs = await _context.JobPostings
                    .Where(jp => jp.PostStatus == "open" && 
                                (jp.ApplicationDeadline == null || jp.ApplicationDeadline >= DateTime.Now))
                    .Include(jp => jp.Company)
                    .ToListAsync();

                var recommendations = new List<JobRecommendationDto>();

                foreach (var job in jobs)
                {
                    // Use custom weights if provided, otherwise use default calculation
                    var matchScore = request.CustomWeights != null
                        ? await CalculateJobMatchScoreWithWeightsAsync(request.UserId, job.IdJobPost, request.CustomWeights)
                        : await CalculateJobMatchScoreAsync(request.UserId, job.IdJobPost);
                    
                    // Chỉ thêm job có điểm phù hợp > 0.3 (30%)
                    if (matchScore > 0.3)
                    {
                        var distanceKm = await CalculateDistanceAsync(user.Address, job.Location);
                        var recommendation = await MapJobPostingToDtoAsync(job, candidate, user, matchScore, distanceKm);
                        recommendations.Add(recommendation);
                    }
                }

                // Apply diversity and freshness scoring if enabled
                if (request.EnableDiversity || request.EnableFreshness)
                {
                    var finalRecommendations = new List<JobRecommendationDto>();
                    var selectedJobs = new List<JobRecommendationDto>();

                    foreach (var recommendation in recommendations.OrderByDescending(r => r.IsFeatured))
                    {
                        double finalScore = recommendation.MatchScore;

                        // Apply diversity scoring
                        if (request.EnableDiversity && selectedJobs.Any())
                        {
                            var diversityScore = CalculateDiversityScore(recommendation, selectedJobs);
                            if (diversityScore < request.DiversityThreshold)
                            {
                                continue; // Skip jobs that are too similar
                            }
                            finalScore = finalScore * 0.85 + diversityScore * 0.15; // Blend diversity into score
                        }

                        // Apply freshness scoring
                        if (request.EnableFreshness)
                        {
                            var freshnessScore = CalculateFreshnessScore(recommendation.CreatedAt);
                            finalScore = finalScore * 0.9 + freshnessScore * 0.1; // 10% weight for freshness
                        }

                        recommendation.MatchScore = finalScore;
                        selectedJobs.Add(recommendation);
                        finalRecommendations.Add(recommendation);

                        if (finalRecommendations.Count >= request.Limit)
                            break;
                    }

                    return finalRecommendations
                        .OrderByDescending(r => r.IsFeatured)
                        .ThenByDescending(r => r.MatchScore)
                        .ToList();
                }

                // Sắp xếp theo điểm phù hợp và featured
                return recommendations
                    .OrderByDescending(r => r.IsFeatured)
                    .ThenByDescending(r => r.MatchScore)
                    .Take(request.Limit)
                    .ToList();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting personalized recommendations for user {UserId}", request.UserId);
                return new List<JobRecommendationDto>();
            }
        }

        public async Task<PersonalizedHomepageDto> GetPersonalizedHomepageDataAsync(string userId)
        {
            try
            {
                var request = new JobRecommendationRequestDto
                {
                    UserId = userId,
                    Limit = 6
                };

                var recommendedJobs = await GetPersonalizedRecommendationsAsync(request);
                
                // Lấy featured jobs (không trùng với recommended)
                var recommendedJobIds = recommendedJobs.Select(r => r.IdJobPost).ToHashSet();
                var featuredJobs = await _context.JobPostings
                    .Where(jp => jp.IsFeatured == 1 && 
                                !recommendedJobIds.Contains(jp.IdJobPost) &&
                                jp.PostStatus == "open" &&
                                (jp.ApplicationDeadline == null || jp.ApplicationDeadline >= DateTime.Now))
                    .Include(jp => jp.Company)
                    .OrderByDescending(jp => jp.CreatedAt)
                    .Take(6)
                    .Select(jp => new JobPostingDto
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
                        Company = jp.Company != null ? new CompanyDto
                        {
                            IdCompany = jp.Company.IdCompany,
                            CompanyName = jp.Company.CompanyName,
                            LogoCompany = jp.Company.LogoCompany,
                            Industry = jp.Company.Industry,
                            Address = jp.Company.Address
                        } : null
                    })
                    .ToListAsync();

                // Lấy featured companies
                var featuredCompanies = await _context.Companies
                    .Where(c => !string.IsNullOrEmpty(c.LogoCompany))
                    .OrderByDescending(c => c.CreatedAt)
                    .Take(6)
                    .Select(c => new CompanyDto
                    {
                        IdCompany = c.IdCompany,
                        CompanyName = c.CompanyName,
                        LogoCompany = c.LogoCompany,
                        Industry = c.Industry,
                        Address = c.Address
                    })
                    .ToListAsync();

                // Lấy user preferences
                var user = await _context.Users.FindAsync(userId);
                var candidate = await _context.CandidateInfo
                    .FirstOrDefaultAsync(c => c.IdUser == userId);

                var userPreferences = new UserPreferenceDto
                {
                    PreferredLocation = user?.Address,
                    Skills = candidate?.Skills?.Split(',', StringSplitOptions.RemoveEmptyEntries)
                        .Select(s => s.Trim()).ToList() ?? new List<string>(),
                    WorkPosition = candidate?.WorkPosition,
                    ExperienceYears = candidate?.ExperienceYears,
                    PreferredWorkType = null // Có thể thêm logic để xác định từ lịch sử
                };

                return new PersonalizedHomepageDto
                {
                    RecommendedJobs = recommendedJobs,
                    FeaturedJobs = featuredJobs,
                    FeaturedCompanies = featuredCompanies,
                    UserPreferences = userPreferences,
                    TrendingSkills = await GetTrendingSkillsAsync(8),
                    PopularLocations = await GetPopularLocationsAsync(8)
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting personalized homepage data for user {UserId}", userId);
                return new PersonalizedHomepageDto();
            }
        }

        // Lightweight personalized homepage:
        // - Do NOT calculate match score (avoid looping over many jobs).
        // - Return first N jobs/companies ordered by CreatedAt.
        public async Task<PersonalizedHomepageDto> GetPersonalizedHomepageLiteAsync(string userId, int jobTake = 100, int companyTake = 100)
        {
            try
            {
                jobTake = Math.Min(Math.Max(jobTake, 1), 100);
                companyTake = Math.Min(Math.Max(companyTake, 1), 100);

                var now = DateTime.Now;

                var recommendedJobs = await _context.JobPostings
                    .AsNoTracking()
                    .Where(jp =>
                        jp.PostStatus == "open" &&
                        (jp.ApplicationDeadline == null || jp.ApplicationDeadline >= now))
                    .Include(jp => jp.Company)
                    .OrderByDescending(jp => jp.CreatedAt)
                    .Take(jobTake)
                    .Select(jp => new JobRecommendationDto
                    {
                        IdJobPost = jp.IdJobPost,
                        Title = jp.Title ?? string.Empty,
                        Description = jp.Description ?? string.Empty,
                        Requirements = jp.Requirements,
                        Salary = jp.Salary,
                        Location = jp.Location ?? string.Empty,
                        Latitude = jp.Latitude,
                        Longitude = jp.Longitude,
                        WorkType = jp.WorkType ?? string.Empty,
                        ExperienceLevel = jp.ExperienceLevel ?? string.Empty,
                        IdCompany = jp.IdCompany ?? string.Empty,
                        ApplicationDeadline = jp.ApplicationDeadline,
                        Benefits = jp.Benefits,
                        CreatedAt = jp.CreatedAt,
                        UpdatedAt = jp.UpdatedAt,
                        IsFeatured = jp.IsFeatured,
                        PostStatus = jp.PostStatus ?? "open",
                        Company = jp.Company != null
                            ? new CompanyDto
                            {
                                IdCompany = jp.Company.IdCompany,
                                CompanyName = jp.Company.CompanyName ?? string.Empty,
                                LogoCompany = jp.Company.LogoCompany,
                                Industry = jp.Company.Industry,
                                Address = jp.Company.Address
                            }
                            : null,
                        // Skip match scoring
                        MatchScore = 0,
                        MatchReason = string.Empty,
                        DistanceKm = null,
                        Explanation = null
                    })
                    .ToListAsync();

                var featuredJobs = await _context.JobPostings
                    .AsNoTracking()
                    .Where(jp =>
                        jp.IsFeatured == 1 &&
                        jp.PostStatus == "open" &&
                        (jp.ApplicationDeadline == null || jp.ApplicationDeadline >= now))
                    .Include(jp => jp.Company)
                    .OrderByDescending(jp => jp.CreatedAt)
                    .Take(jobTake)
                    .Select(jp => new JobPostingDto
                    {
                        IdJobPost = jp.IdJobPost,
                        Title = jp.Title ?? string.Empty,
                        Description = jp.Description ?? string.Empty,
                        Requirements = jp.Requirements,
                        Salary = jp.Salary,
                        Location = jp.Location ?? string.Empty,
                        Latitude = jp.Latitude,
                        Longitude = jp.Longitude,
                        WorkType = jp.WorkType ?? string.Empty,
                        ExperienceLevel = jp.ExperienceLevel ?? string.Empty,
                        IdCompany = jp.IdCompany,
                        ApplicationDeadline = jp.ApplicationDeadline,
                        Benefits = jp.Benefits,
                        CreatedAt = jp.CreatedAt,
                        UpdatedAt = jp.UpdatedAt,
                        IsFeatured = jp.IsFeatured,
                        PostStatus = jp.PostStatus ?? "open",
                        Company = jp.Company != null
                            ? new CompanyDto
                            {
                                IdCompany = jp.Company.IdCompany,
                                CompanyName = jp.Company.CompanyName ?? string.Empty,
                                LogoCompany = jp.Company.LogoCompany,
                                Industry = jp.Company.Industry,
                                Address = jp.Company.Address
                            }
                            : null
                    })
                    .ToListAsync();

                var featuredCompanies = await _context.Companies
                    .AsNoTracking()
                    .Where(c => !string.IsNullOrEmpty(c.LogoCompany))
                    .OrderByDescending(c => c.CreatedAt)
                    .Take(companyTake)
                    .Select(c => new CompanyDto
                    {
                        IdCompany = c.IdCompany,
                        CompanyName = c.CompanyName ?? string.Empty,
                        LogoCompany = c.LogoCompany,
                        Industry = c.Industry,
                        Address = c.Address
                    })
                    .ToListAsync();

                // User preferences (optional; keep it quick)
                var user = await _context.Users.FindAsync(userId);
                var candidate = await _context.CandidateInfo
                    .FirstOrDefaultAsync(c => c.IdUser == userId);

                var userPreferences = new UserPreferenceDto
                {
                    PreferredLocation = user?.Address,
                    Skills = candidate?.Skills?.Split(',', StringSplitOptions.RemoveEmptyEntries)
                        .Select(s => s.Trim())
                        .ToList() ?? new List<string>(),
                    WorkPosition = candidate?.WorkPosition,
                    ExperienceYears = candidate?.ExperienceYears,
                    PreferredWorkType = null
                };

                return new PersonalizedHomepageDto
                {
                    RecommendedJobs = recommendedJobs,
                    FeaturedJobs = featuredJobs,
                    FeaturedCompanies = featuredCompanies,
                    UserPreferences = userPreferences,
                    TrendingSkills = new List<string>(),
                    PopularLocations = new List<string>()
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting personalized homepage lite data for user {UserId}", userId);
                return new PersonalizedHomepageDto
                {
                    RecommendedJobs = new List<JobRecommendationDto>(),
                    FeaturedJobs = new List<JobPostingDto>(),
                    FeaturedCompanies = new List<CompanyDto>(),
                    UserPreferences = null,
                    TrendingSkills = new List<string>(),
                    PopularLocations = new List<string>()
                };
            }
        }

        public async Task<List<string>> GetTrendingSkillsAsync(int limit = 10, string? industry = null)
        {
            try
            {
                // Lấy skills phổ biến từ job requirements và candidate skills
                var jobPostingsQuery = _context.JobPostings
                    .Where(jp => jp.PostStatus == "open" && !string.IsNullOrEmpty(jp.Requirements));

                // Filter theo industry nếu có
                if (!string.IsNullOrWhiteSpace(industry))
                {
                    jobPostingsQuery = await ApplyIndustryFilterAsync(jobPostingsQuery, industry);
                }

                var jobSkills = await jobPostingsQuery
                    .Select(jp => jp.Requirements)
                    .ToListAsync();

                var candidateSkills = await _context.CandidateInfo
                    .Where(c => !string.IsNullOrEmpty(c.Skills))
                    .Select(c => c.Skills)
                    .ToListAsync();

                var allSkills = new List<string>();
                allSkills.AddRange(jobSkills.Where(s => !string.IsNullOrEmpty(s)));
                allSkills.AddRange(candidateSkills.Where(s => !string.IsNullOrEmpty(s)));

                // Extract skills từ text (simple approach)
                var skillCounts = new Dictionary<string, int>();
                foreach (var skillText in allSkills)
                {
                    var skills = ExtractSkillsFromText(skillText);
                    foreach (var skill in skills)
                    {
                        if (skillCounts.ContainsKey(skill))
                            skillCounts[skill]++;
                        else
                            skillCounts[skill] = 1;
                    }
                }

                return skillCounts
                    .OrderByDescending(kvp => kvp.Value)
                    .Take(limit)
                    .Select(kvp => kvp.Key)
                    .ToList();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting trending skills");
                return new List<string>();
            }
        }

        public async Task<List<string>> GetPopularLocationsAsync(int limit = 10, string? industry = null)
        {
            try
            {
                var jobPostingsQuery = _context.JobPostings
                    .Where(jp => jp.PostStatus == "open" && !string.IsNullOrEmpty(jp.Location));

                // Filter theo industry nếu có
                if (!string.IsNullOrWhiteSpace(industry))
                {
                    jobPostingsQuery = await ApplyIndustryFilterAsync(jobPostingsQuery, industry);
                }

                var locations = await jobPostingsQuery
                    .GroupBy(jp => jp.Location)
                    .Select(g => new { Location = g.Key, Count = g.Count() })
                    .OrderByDescending(x => x.Count)
                    .Take(limit)
                    .Select(x => x.Location)
                    .ToListAsync();

                return locations;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting popular locations");
                return new List<string>();
            }
        }

        public async Task<PublicHomepageSummaryDto> GetPublicHomepageSummaryAsync()
        {
            try
            {
                var trendingSkills = await GetTrendingSkillsAsync(8);
                var popularLocations = await GetPopularLocationsAsync(8);

                var now = DateTime.Now;
                var totalJobs = await _context.JobPostings
                    .Where(jp => (jp.ApplicationDeadline == null || jp.ApplicationDeadline >= now)
                                 && (jp.PostStatus == "open" || jp.PostStatus == "waiting"))
                    .CountAsync();

                var totalCompanies = await _context.Companies.CountAsync();
                var totalCandidates = await _context.Users
                    .Where(u => u.AccountStatus == "active")
                    .CountAsync();

                var hasReview = await _context.UserReviews.AnyAsync();
                var averageRating = hasReview
                    ? Math.Round(await _context.UserReviews.AverageAsync(r => r.Rating), 1)
                    : 4.8;

                return new PublicHomepageSummaryDto
                {
                    TrendingSkills = trendingSkills,
                    PopularLocations = popularLocations,
                    Message = "Đăng nhập để xem gợi ý công việc cá nhân hóa",
                    TotalJobs = totalJobs,
                    TotalCompanies = totalCompanies,
                    TotalCandidates = totalCandidates,
                    AverageRating = averageRating
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error building public homepage summary");
                return new PublicHomepageSummaryDto
                {
                    Message = "Không thể tải dữ liệu, vui lòng thử lại",
                    TrendingSkills = new List<string>(),
                    PopularLocations = new List<string>(),
                    TotalJobs = 0,
                    TotalCompanies = 0,
                    TotalCandidates = 0,
                    AverageRating = 4.8
                };
            }
        }

        // Lightweight endpoint for homepage stats: only compute counts
        // (skip TrendingSkills/PopularLocations to reduce DB + parsing cost).
        public async Task<PublicHomepageSummaryDto> GetPublicHomepageCountsAsync()
        {
            try
            {
                var now = DateTime.Now;

                var totalJobs = await _context.JobPostings
                    .Where(jp =>
                        (jp.ApplicationDeadline == null || jp.ApplicationDeadline >= now) &&
                        (jp.PostStatus == "open" || jp.PostStatus == "waiting"))
                    .CountAsync();

                var totalCompanies = await _context.Companies.CountAsync();
                var totalCandidates = await _context.Users
                    .Where(u => u.AccountStatus == "active")
                    .CountAsync();

                var hasReview = await _context.UserReviews.AnyAsync();
                var averageRating = hasReview
                    ? Math.Round(await _context.UserReviews.AverageAsync(r => r.Rating), 1)
                    : 4.8;

                return new PublicHomepageSummaryDto
                {
                    TrendingSkills = new List<string>(),
                    PopularLocations = new List<string>(),
                    Message = "Đăng nhập để xem gợi ý công việc cá nhân hóa",
                    TotalJobs = totalJobs,
                    TotalCompanies = totalCompanies,
                    TotalCandidates = totalCandidates,
                    AverageRating = averageRating
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error building public homepage counts");
                return new PublicHomepageSummaryDto
                {
                    Message = "Không thể tải dữ liệu, vui lòng thử lại",
                    TrendingSkills = new List<string>(),
                    PopularLocations = new List<string>(),
                    TotalJobs = 0,
                    TotalCompanies = 0,
                    TotalCandidates = 0,
                    AverageRating = 4.8
                };
            }
        }

        public async Task<double> CalculateJobMatchScoreAsync(string userId, string jobId)
        {
            try
            {
                var user = await _context.Users.FindAsync(userId);
                var candidate = await _context.CandidateInfo
                    .FirstOrDefaultAsync(c => c.IdUser == userId);
                var job = await _context.JobPostings
                    .Include(jp => jp.Company)
                    .FirstOrDefaultAsync(jp => jp.IdJobPost == jobId);

                if (user == null || job == null)
                    return 0.0;

                double score = 0.0;
                double maxScore = 0.0;

                // 1. Skills matching (40% weight)
                maxScore += 40;
                if (candidate != null && !string.IsNullOrEmpty(candidate.Skills) && !string.IsNullOrEmpty(job.Requirements))
                {
                    var userSkills = ExtractSkillsFromText(candidate.Skills);
                    var jobSkills = ExtractSkillsFromText(job.Requirements);
                    var matchedSkills = userSkills.Intersect(jobSkills, StringComparer.OrdinalIgnoreCase).Count();
                    var totalJobSkills = jobSkills.Count;
                    
                    if (totalJobSkills > 0)
                    {
                        score += (double)matchedSkills / totalJobSkills * 40;
                    }
                }

                // 2. Location matching (25% weight)
                maxScore += 25;
                if (!string.IsNullOrEmpty(user.Address) && !string.IsNullOrEmpty(job.Location))
                {
                    var distance = await CalculateDistanceAsync(user.Address, job.Location);
                    if (distance.HasValue && distance.Value <= 50) // Within 50km
                    {
                        score += (50 - distance.Value) / 50 * 25;
                    }
                }

                // 3. Experience level matching (20% weight)
                maxScore += 20;
                if (candidate?.ExperienceYears.HasValue == true && !string.IsNullOrEmpty(job.ExperienceLevel))
                {
                    var experienceMatch = CalculateExperienceMatch(candidate.ExperienceYears.Value, job.ExperienceLevel);
                    score += experienceMatch * 20;
                }

                // 4. Work type preference (10% weight)
                maxScore += 10;
                // Có thể thêm logic để xác định work type preference từ lịch sử
                score += 5; // Default score

                // 5. Salary expectation (5% weight)
                maxScore += 5;
                // Có thể thêm logic để so sánh salary expectation
                score += 2.5; // Default score

                return maxScore > 0 ? Math.Min(score / maxScore, 1.0) : 0.0;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error calculating job match score for user {UserId} and job {JobId}", userId, jobId);
                return 0.0;
            }
        }

        public async Task<SmartScheduleRecommendationResponseDto> GetScheduleAwareRecommendationsAsync(SmartScheduleRecommendationRequestDto request)
        {
            try
            {
                if (request == null)
                    throw new ArgumentNullException(nameof(request));

                var user = await _context.Users
                    .AsNoTracking()
                    .FirstOrDefaultAsync(u => u.IdUser == request.UserId);

                if (user == null)
                {
                    _logger.LogWarning("Schedule-aware recommendation aborted: user {UserId} not found", request.UserId);
                    return new SmartScheduleRecommendationResponseDto();
                }

                var candidate = await _context.CandidateInfo
                    .AsNoTracking()
                    .FirstOrDefaultAsync(c => c.IdUser == request.UserId);

                var jobs = await _context.JobPostings
                    .Where(jp => jp.PostStatus == "open" &&
                                 (jp.ApplicationDeadline == null || jp.ApplicationDeadline >= DateTime.Now))
                    .Include(jp => jp.Company)
                    .Include(jp => jp.WorkSchedules)
                    .Include(jp => jp.Skills)
                    .ToListAsync();

                if (!jobs.Any())
                {
                    return new SmartScheduleRecommendationResponseDto
                    {
                        GeneratedAt = DateTime.UtcNow,
                        Clusters = new List<SmartScheduleClusterDto>()
                    };
                }

                var schedulePreferences = request.PreferredScheduleTypes?.ToList() ?? DeriveSchedulePreferences(candidate?.FreeTime);
                var workingDayPreferences = request.PreferredWorkingDays?.ToList() ?? DeriveWorkingDays(candidate?.FreeTime);
                var skillUniverse = BuildSkillUniverse(request.PreferredSkills, candidate?.Skills);
                var minHours = request.PreferredMinHoursPerWeek ?? DerivePreferredMinHours(candidate?.FreeTime);
                var maxHours = request.PreferredMaxHoursPerWeek ?? DerivePreferredMaxHours(candidate?.FreeTime);

                var anchorLocation = request.AnchorLocation
                    ?? request.PreferredAreas?.FirstOrDefault()
                    ?? user.Address
                    ?? jobs.First().Location;

                var maxDistanceKm = request.MaxDistanceKm.GetValueOrDefault(30);
                if (maxDistanceKm <= 0) maxDistanceKm = 30;

                var vectors = new List<JobClusterVector>();
                foreach (var job in jobs)
                {
                    var scheduleScore = CalculateScheduleCompatibilityScore(job, schedulePreferences, workingDayPreferences, minHours, maxHours);
                    var skillScore = CalculateSkillOverlapScore(job, skillUniverse);
                    var distance = await CalculateDistanceAsync(anchorLocation, job.Location);
                    var geoScore = CalculateGeoScore(distance, maxDistanceKm);
                    var hours = EstimateHoursPerWeek(job);
                    var isFlexible = job.WorkSchedules?.Any(ws => ws.IsFlexible) == true || job.WorkType?.Contains("remote", StringComparison.OrdinalIgnoreCase) == true;
                    var featureVector = new[]
                    {
                        scheduleScore,
                        skillScore,
                        geoScore,
                        Normalize(hours, 5, 60),
                        isFlexible ? 1d : 0d
                    };

                    var finalScore = 0.45 * skillScore + 0.35 * scheduleScore + 0.2 * geoScore;
                    if (request.IncludeFeaturedFirst && job.IsFeatured > 0)
                        finalScore = Math.Min(finalScore + 0.05, 1d);

                    vectors.Add(new JobClusterVector
                    {
                        Job = job,
                        FeatureVector = featureVector,
                        SkillScore = skillScore,
                        ScheduleScore = scheduleScore,
                        GeoScore = geoScore,
                        FinalScore = finalScore,
                        DistanceKm = distance,
                        ScheduleSummary = BuildScheduleSummary(job)
                    });
                }

                var clusterCount = Math.Clamp(request.ClusterCount, 2, 6);
                var clusterResults = RunKMeans(vectors, clusterCount);

                var clusterTasks = clusterResults.Select(async cluster => new SmartScheduleClusterDto
                {
                    ClusterId = cluster.Id,
                    Label = BuildClusterLabel(cluster),
                    Description = BuildClusterDescription(cluster),
                    Centroid = cluster.Centroid,
                    Jobs = (await Task.WhenAll(
                        cluster.Members
                            .OrderByDescending(v => request.IncludeFeaturedFirst ? v.Job.IsFeatured : 0)
                            .ThenByDescending(v => v.FinalScore)
                            .Take(Math.Max(1, request.TakePerCluster))
                            .Select(async v => new SmartScheduleJobDto
                            {
                                Job = await MapJobPostingToDtoAsync(v.Job, candidate, user, v.FinalScore, v.DistanceKm),
                                SkillScore = Math.Round(v.SkillScore, 3),
                                ScheduleScore = Math.Round(v.ScheduleScore, 3),
                                GeoScore = Math.Round(v.GeoScore, 3),
                                FinalScore = Math.Round(v.FinalScore, 3),
                                DistanceKm = v.DistanceKm,
                                ScheduleSummary = v.ScheduleSummary
                            })
                    )).ToList()
                });

                var clusters = await Task.WhenAll(clusterTasks);

                var response = new SmartScheduleRecommendationResponseDto
                {
                    GeneratedAt = DateTime.UtcNow,
                    Strategy = "schedule-skill-geo-hybrid",
                    Clusters = clusters
                        .Where(cluster => cluster.Jobs.Any())
                        .ToList()
                };

                return response;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error building schedule-aware recommendations for user {UserId}", request?.UserId);
                return new SmartScheduleRecommendationResponseDto();
            }
        }

        private List<string> ExtractSkillsFromText(string text)
        {
            if (string.IsNullOrEmpty(text))
                return new List<string>();

            // Common programming languages and technologies
            var commonSkills = new[]
            {
                "C#", "Java", "Python", "JavaScript", "TypeScript", "React", "Angular", "Vue", "Node.js",
                "ASP.NET", "Spring", "Django", "Flask", "Express", "SQL", "MySQL", "PostgreSQL", "MongoDB",
                "Redis", "Docker", "Kubernetes", "AWS", "Azure", "Git", "GitHub", "GitLab", "Jenkins",
                "HTML", "CSS", "Bootstrap", "Tailwind", "SASS", "LESS", "Webpack", "Vite", "NPM", "Yarn",
                "PHP", "Laravel", "Symfony", "Ruby", "Rails", "Go", "Rust", "Swift", "Kotlin", "Flutter",
                "React Native", "Xamarin", "Unity", "Unreal", "Photoshop", "Illustrator", "Figma", "Sketch",
                "Linux", "Windows", "macOS", "iOS", "Android", "REST", "GraphQL", "Microservices", "API",
                "Machine Learning", "AI", "Data Science", "Analytics", "Business Intelligence", "DevOps",
                "Agile", "Scrum", "Kanban", "JIRA", "Confluence", "Slack", "Teams", "Zoom"
            };

            var foundSkills = new List<string>();
            var textLower = text.ToLower();

            foreach (var skill in commonSkills)
            {
                if (textLower.Contains(skill.ToLower()))
                {
                    foundSkills.Add(skill);
                }
            }

            // Also extract skills from comma-separated lists
            var commaSkills = text.Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(s => s.Trim())
                .Where(s => s.Length > 2 && s.Length < 50)
                .ToList();

            foundSkills.AddRange(commaSkills);

            return foundSkills.Distinct().ToList();
        }

        private double CalculateExperienceMatch(int userExperience, string jobExperienceLevel)
        {
            var level = jobExperienceLevel.ToLower();
            
            if (level.Contains("intern") || level.Contains("fresher") || level.Contains("entry"))
                return userExperience <= 1 ? 1.0 : Math.Max(0.3, 1.0 - (userExperience - 1) * 0.2);
            
            if (level.Contains("junior") || level.Contains("1-2") || level.Contains("2-3"))
                return userExperience >= 1 && userExperience <= 3 ? 1.0 : Math.Max(0.2, 1.0 - Math.Abs(userExperience - 2) * 0.3);
            
            if (level.Contains("middle") || level.Contains("mid") || level.Contains("3-5") || level.Contains("4-6"))
                return userExperience >= 3 && userExperience <= 6 ? 1.0 : Math.Max(0.2, 1.0 - Math.Abs(userExperience - 4.5) * 0.2);
            
            if (level.Contains("senior") || level.Contains("lead") || level.Contains("5+") || level.Contains("6+"))
                return userExperience >= 5 ? 1.0 : Math.Max(0.1, userExperience / 5.0);
            
            return 0.5; // Default match
        }

        private string GenerateMatchReason(Models.JobPosting job, Models.CandidateInfo? candidate, Models.User user, double matchScore)
        {
            var reasons = new List<string>();

            if (candidate != null && !string.IsNullOrEmpty(candidate.Skills) && !string.IsNullOrEmpty(job.Requirements))
            {
                var userSkills = ExtractSkillsFromText(candidate.Skills);
                var jobSkills = ExtractSkillsFromText(job.Requirements);
                var matchedSkills = userSkills.Intersect(jobSkills, StringComparer.OrdinalIgnoreCase).ToList();
                
                if (matchedSkills.Any())
                {
                    reasons.Add($"Kỹ năng phù hợp: {string.Join(", ", matchedSkills.Take(3))}");
                }
            }

            if (!string.IsNullOrEmpty(user.Address) && !string.IsNullOrEmpty(job.Location))
            {
                var distance = CalculateDistanceAsync(user.Address, job.Location).Result;
                if (distance.HasValue && distance.Value <= 20)
                {
                    reasons.Add($"Gần khu vực của bạn ({distance.Value:F1}km)");
                }
            }

            if (candidate?.ExperienceYears.HasValue == true && !string.IsNullOrEmpty(job.ExperienceLevel))
            {
                var experienceMatch = CalculateExperienceMatch(candidate.ExperienceYears.Value, job.ExperienceLevel);
                if (experienceMatch > 0.7)
                {
                    reasons.Add("Kinh nghiệm phù hợp");
                }
            }

            if (reasons.Any())
            {
                return string.Join(" • ", reasons);
            }

            return matchScore > 0.7 ? "Công việc phù hợp với hồ sơ của bạn" : "Có thể phù hợp với bạn";
        }

        private List<string> GetMatchedSkills(Models.JobPosting job, Models.CandidateInfo? candidate)
        {
            if (candidate == null || string.IsNullOrEmpty(candidate.Skills) || string.IsNullOrEmpty(job.Requirements))
                return new List<string>();

            var userSkills = ExtractSkillsFromText(candidate.Skills);
            var jobSkills = ExtractSkillsFromText(job.Requirements);
            
            return userSkills.Intersect(jobSkills, StringComparer.OrdinalIgnoreCase).ToList();
        }

        private async Task<JobRecommendationDto> MapJobPostingToDtoAsync(JobPosting job, CandidateInfo? candidate, User user, double matchScore, double? distanceKm)
        {
            return new JobRecommendationDto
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
                IdCompany = job.IdCompany ?? string.Empty,
                ApplicationDeadline = job.ApplicationDeadline,
                Benefits = job.Benefits,
                CreatedAt = job.CreatedAt,
                UpdatedAt = job.UpdatedAt,
                IsFeatured = job.IsFeatured,
                PostStatus = job.PostStatus,
                Company = job.Company != null
                    ? new CompanyDto
                    {
                        IdCompany = job.Company.IdCompany,
                        CompanyName = job.Company.CompanyName,
                        LogoCompany = job.Company.LogoCompany,
                        Industry = job.Company.Industry,
                        Address = job.Company.Address
                    }
                    : null,
                MatchScore = matchScore,
                MatchReason = GenerateMatchReason(job, candidate, user, matchScore),
                MatchedSkills = GetMatchedSkills(job, candidate),
                DistanceKm = distanceKm,
                Explanation = await GenerateDetailedExplanationAsync(job, candidate, user, matchScore, distanceKm)
            };
        }

        private HashSet<string> BuildSkillUniverse(IEnumerable<string>? preferredSkills, string? candidateSkills)
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (preferredSkills != null)
            {
                foreach (var skill in preferredSkills.SelectMany(s => s.Split(',', StringSplitOptions.RemoveEmptyEntries)))
                {
                    var trimmed = skill.Trim();
                    if (!string.IsNullOrEmpty(trimmed))
                        set.Add(trimmed);
                }
            }

            if (!string.IsNullOrWhiteSpace(candidateSkills))
            {
                foreach (var skill in ExtractSkillsFromText(candidateSkills))
                {
                    if (!string.IsNullOrEmpty(skill))
                        set.Add(skill);
                }
            }

            return set;
        }

        private List<string> DeriveSchedulePreferences(string? freeTime)
        {
            var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrWhiteSpace(freeTime))
                return result.ToList();

            var normalized = NormalizeToken(freeTime);

            if (normalized.Contains("toi") || normalized.Contains("evening"))
                result.Add("evening");
            if (normalized.Contains("sang") || normalized.Contains("morning"))
                result.Add("morning");
            if (normalized.Contains("dem") || normalized.Contains("night"))
                result.Add("night");
            if (normalized.Contains("cuoi tuan") || normalized.Contains("weekend"))
                result.Add("weekend");
            if (normalized.Contains("linh hoat") || normalized.Contains("flex"))
                result.Add("flexible");

            return result.ToList();
        }

        private List<string> DeriveWorkingDays(string? freeTime)
        {
            var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrWhiteSpace(freeTime))
                return result.ToList();

            var normalized = NormalizeToken(freeTime);

            if (normalized.Contains("thu 2") || normalized.Contains("monday"))
                result.Add("monday");
            if (normalized.Contains("thu 3") || normalized.Contains("tuesday"))
                result.Add("tuesday");
            if (normalized.Contains("thu 4") || normalized.Contains("wednesday"))
                result.Add("wednesday");
            if (normalized.Contains("thu 5") || normalized.Contains("thursday"))
                result.Add("thursday");
            if (normalized.Contains("thu 6") || normalized.Contains("friday"))
                result.Add("friday");
            if (normalized.Contains("thu 7") || normalized.Contains("saturday"))
                result.Add("saturday");
            if (normalized.Contains("chu nhat") || normalized.Contains("sunday"))
                result.Add("sunday");
            if (normalized.Contains("cuoi tuan") || normalized.Contains("weekend"))
            {
                result.Add("saturday");
                result.Add("sunday");
            }

            return result.ToList();
        }

        private double? DerivePreferredMinHours(string? freeTime)
        {
            if (string.IsNullOrWhiteSpace(freeTime))
                return null;

            var numbers = Regex.Matches(freeTime, @"\d+")
                .Select(m => double.Parse(m.Value, CultureInfo.InvariantCulture))
                .ToList();

            if (!numbers.Any())
                return null;

            return Math.Min(numbers.Min(), 15);
        }

        private double? DerivePreferredMaxHours(string? freeTime)
        {
            if (string.IsNullOrWhiteSpace(freeTime))
                return null;

            var numbers = Regex.Matches(freeTime, @"\d+")
                .Select(m => double.Parse(m.Value, CultureInfo.InvariantCulture))
                .ToList();

            if (!numbers.Any())
                return null;

            return Math.Max(numbers.Max(), 35);
        }

        private double CalculateScheduleCompatibilityScore(
            JobPosting job,
            List<string> preferredScheduleTypes,
            List<string> preferredWorkingDays,
            double? preferredMinHours,
            double? preferredMaxHours)
        {
            double weightSum = 0;
            double score = 0;

            if (preferredScheduleTypes.Any())
            {
                weightSum += 0.45;
                var jobTokens = ExtractScheduleTokens(job);
                if (jobTokens.Any())
                {
                    var matches = jobTokens.Intersect(preferredScheduleTypes, StringComparer.OrdinalIgnoreCase).Count();
                    score += 0.45 * matches / preferredScheduleTypes.Count;
                }
            }

            if (preferredWorkingDays.Any())
            {
                weightSum += 0.2;
                var jobDays = ExtractWorkingDays(job);
                if (jobDays.Any())
                {
                    var matches = jobDays.Intersect(preferredWorkingDays, StringComparer.OrdinalIgnoreCase).Count();
                    score += 0.2 * matches / preferredWorkingDays.Count;
                }
            }

            if (preferredMinHours.HasValue || preferredMaxHours.HasValue)
            {
                weightSum += 0.35;
                var hours = EstimateHoursPerWeek(job);
                var min = preferredMinHours ?? hours;
                var max = preferredMaxHours ?? hours;
                score += 0.35 * CalculateRangeScore(hours, min, max);
            }

            return weightSum > 0 ? Math.Min(score / weightSum, 1.0) : 0.7;
        }

        private double CalculateSkillOverlapScore(JobPosting job, HashSet<string> preferredSkills)
        {
            var jobSkills = job.Skills?.Select(s => s.SkillName).ToList()
                ?? (!string.IsNullOrEmpty(job.Requirements) ? ExtractSkillsFromText(job.Requirements) : new List<string>());

            if (!jobSkills.Any())
                return preferredSkills.Any() ? 0.3 : 0.6;

            if (!preferredSkills.Any())
                return 0.6;

            var matches = jobSkills.Intersect(preferredSkills, StringComparer.OrdinalIgnoreCase).Count();
            return Math.Min(1.0, (double)matches / jobSkills.Count);
        }

        private List<string> ExtractScheduleTokens(JobPosting job)
        {
            var tokens = new List<string>();

            if (!string.IsNullOrWhiteSpace(job.WorkSchedule))
                tokens.Add(job.WorkSchedule);

            if (job.WorkSchedules != null)
            {
                tokens.AddRange(job.WorkSchedules.Select(ws => ws.ScheduleType));
            }

            if (!string.IsNullOrWhiteSpace(job.WorkType))
                tokens.Add(job.WorkType);

            return tokens
                .Select(NormalizeToken)
                .Where(t => !string.IsNullOrEmpty(t))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private List<string> ExtractWorkingDays(JobPosting job)
        {
            var days = new List<string>();

            if (job.WorkSchedules != null)
            {
                foreach (var schedule in job.WorkSchedules)
                {
                    if (!string.IsNullOrWhiteSpace(schedule.WorkingDays))
                    {
                        days.AddRange(schedule.WorkingDays
                            .Split(new[] { ',', ';', '|' }, StringSplitOptions.RemoveEmptyEntries)
                            .Select(d => NormalizeToken(d)));
                    }
                }
            }

            return days
                .Where(d => !string.IsNullOrEmpty(d))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private static double CalculateGeoScore(double? distanceKm, decimal maxDistanceKm)
        {
            if (!distanceKm.HasValue)
                return 0.5;

            var limit = (double)Math.Max(5, maxDistanceKm);
            var normalized = 1 - Math.Min(distanceKm.Value / (limit * 1.5), 1);
            return Math.Max(0, normalized);
        }

        private double EstimateHoursPerWeek(JobPosting job)
        {
            if (job.MinHoursPerWeek.HasValue && job.MaxHoursPerWeek.HasValue)
                return (job.MinHoursPerWeek.Value + job.MaxHoursPerWeek.Value) / 2.0;

            if (job.MinHoursPerWeek.HasValue)
                return job.MinHoursPerWeek.Value;

            if (job.MaxHoursPerWeek.HasValue)
                return job.MaxHoursPerWeek.Value;

            if (job.WorkSchedules != null)
            {
                var schedule = job.WorkSchedules.FirstOrDefault();
                if (schedule != null)
                {
                    if (schedule.HoursPerDay.HasValue && schedule.DaysPerWeek.HasValue)
                        return (double)(schedule.HoursPerDay.Value * schedule.DaysPerWeek.Value);

                    if (schedule.StartTime.HasValue && schedule.EndTime.HasValue && schedule.DaysPerWeek.HasValue)
                    {
                        var hoursPerDay = (schedule.EndTime.Value - schedule.StartTime.Value).TotalHours;
                        return Math.Max(0, hoursPerDay) * schedule.DaysPerWeek.Value;
                    }
                }
            }

            return 40;
        }

        private static double Normalize(double value, double min, double max)
        {
            if (max - min <= 0)
                return 0;
            var normalized = (value - min) / (max - min);
            return Math.Clamp(normalized, 0, 1);
        }

        private static double CalculateRangeScore(double value, double min, double max)
        {
            if (max < min)
            {
                var temp = max;
                max = min;
                min = temp;
            }

            if (value >= min && value <= max)
                return 1;

            var distance = value < min ? min - value : value - max;
            var tolerance = Math.Max(5, (max - min) * 0.5);
            return Math.Max(0, 1 - distance / tolerance);
        }

        private string BuildScheduleSummary(JobPosting job)
        {
            var schedule = job.WorkSchedules?
                .OrderByDescending(ws => ws.IsFlexible)
                .FirstOrDefault();

            if (schedule != null)
            {
                var timeRange = schedule.StartTime.HasValue && schedule.EndTime.HasValue
                    ? $"{schedule.StartTime:hh\\:mm}-{schedule.EndTime:hh\\:mm}"
                    : null;

                var parts = new[]
                {
                    schedule.ScheduleType,
                    timeRange,
                    schedule.WorkingDays
                }.Where(p => !string.IsNullOrWhiteSpace(p));

                return string.Join(" • ", parts);
            }

            if (!string.IsNullOrWhiteSpace(job.WorkSchedule))
                return job.WorkSchedule!;

            return job.IsSeasonal ? "Lịch linh hoạt (seasonal)" : "Lịch linh hoạt";
        }

        private string BuildClusterLabel(ClusterEnvelope cluster)
        {
            if (!cluster.Members.Any())
                return "Chưa có dữ liệu";

            var scheduleLabel = cluster.Members
                .Select(m => m.ScheduleSummary ?? "Linh hoạt")
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .GroupBy(s => s)
                .OrderByDescending(g => g.Count())
                .FirstOrDefault()?.Key ?? "Linh hoạt";

            var city = cluster.Members
                .Select(m => ExtractCityFromAddress(m.Job.Location ?? string.Empty))
                .Where(c => !string.IsNullOrWhiteSpace(c))
                .GroupBy(c => c)
                .OrderByDescending(g => g.Count())
                .FirstOrDefault()?.Key ?? "Đa khu vực";

            var hours = cluster.Members.Average(m => EstimateHoursPerWeek(m.Job));

            return $"{scheduleLabel} • {city} • ~{hours:F0}h/tuần";
        }

        private string BuildClusterDescription(ClusterEnvelope cluster)
        {
            if (!cluster.Members.Any())
                return string.Empty;

            var avgScore = cluster.Members.Average(m => m.FinalScore) * 100;
            var distances = cluster.Members
                .Where(m => m.DistanceKm.HasValue)
                .Select(m => m.DistanceKm!.Value)
                .ToList();
            var avgDistance = distances.Any() ? $"{distances.Average():F1}km" : "N/A";

            var dominantSkill = cluster.Members
                .SelectMany(m => m.Job.Skills ?? Enumerable.Empty<JobSkill>())
                .Select(s => s.SkillName)
                .GroupBy(s => s)
                .OrderByDescending(g => g.Count())
                .FirstOrDefault()?.Key ?? "Đa kỹ năng";

            return $"Điểm phù hợp TB {avgScore:F0}% • Khoảng cách TB {avgDistance} • Kỹ năng nổi bật: {dominantSkill}";
        }

        private List<ClusterEnvelope> RunKMeans(List<JobClusterVector> vectors, int clusterCount)
        {
            if (!vectors.Any())
                return new List<ClusterEnvelope>();

            var dimension = vectors[0].FeatureVector.Length;
            var actualCluster = Math.Min(clusterCount, vectors.Count);
            var centroids = vectors
                .OrderBy(_ => Guid.NewGuid())
                .Take(actualCluster)
                .Select(v => v.FeatureVector.ToArray())
                .ToList();

            var assignments = new int[vectors.Count];
            var changed = true;
            var iterations = 0;

            while (changed && iterations < 20)
            {
                changed = false;
                iterations++;

                for (int i = 0; i < vectors.Count; i++)
                {
                    var vector = vectors[i].FeatureVector;
                    var nearest = 0;
                    var minDistance = double.MaxValue;

                    for (int c = 0; c < centroids.Count; c++)
                    {
                        var dist = EuclideanDistance(vector, centroids[c]);
                        if (dist < minDistance)
                        {
                            minDistance = dist;
                            nearest = c;
                        }
                    }

                    if (assignments[i] != nearest)
                    {
                        assignments[i] = nearest;
                        changed = true;
                    }
                }

                for (int c = 0; c < centroids.Count; c++)
                {
                    var clusterVectors = vectors
                        .Where((_, idx) => assignments[idx] == c)
                        .ToList();

                    if (!clusterVectors.Any())
                    {
                        centroids[c] = vectors[Random.Shared.Next(vectors.Count)].FeatureVector.ToArray();
                        continue;
                    }

                    var newCentroid = new double[dimension];
                    foreach (var v in clusterVectors)
                    {
                        for (int d = 0; d < dimension; d++)
                        {
                            newCentroid[d] += v.FeatureVector[d];
                        }
                    }

                    for (int d = 0; d < dimension; d++)
                    {
                        newCentroid[d] /= clusterVectors.Count;
                    }

                    centroids[c] = newCentroid;
                }
            }

            var results = new List<ClusterEnvelope>();
            for (int c = 0; c < centroids.Count; c++)
            {
                var members = vectors
                    .Where((_, idx) => assignments[idx] == c)
                    .ToList();

                if (!members.Any())
                    continue;

                results.Add(new ClusterEnvelope
                {
                    Id = $"cluster-{c + 1}",
                    Centroid = centroids[c],
                    Members = members
                });
            }

            return results;
        }

        private static double EuclideanDistance(double[] a, double[] b)
        {
            var sum = 0d;
            for (int i = 0; i < a.Length; i++)
            {
                var diff = a[i] - b[i];
                sum += diff * diff;
            }

            return Math.Sqrt(sum);
        }

        private static string NormalizeToken(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return string.Empty;

            var normalized = value.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
            var builder = new StringBuilder(normalized.Length);

            foreach (var ch in normalized)
            {
                var unicodeCategory = CharUnicodeInfo.GetUnicodeCategory(ch);
                if (unicodeCategory != UnicodeCategory.NonSpacingMark)
                {
                    builder.Append(ch);
                }
            }

            return builder.ToString().Normalize(NormalizationForm.FormC);
        }

        private sealed class JobClusterVector
        {
            public JobPosting Job { get; set; } = null!;
            public double[] FeatureVector { get; set; } = Array.Empty<double>();
            public double SkillScore { get; set; }
            public double ScheduleScore { get; set; }
            public double GeoScore { get; set; }
            public double FinalScore { get; set; }
            public double? DistanceKm { get; set; }
            public string? ScheduleSummary { get; set; }
        }

        private sealed class ClusterEnvelope
        {
            public string Id { get; set; } = string.Empty;
            public double[] Centroid { get; set; } = Array.Empty<double>();
            public List<JobClusterVector> Members { get; set; } = new();
        }

        private async Task<double?> CalculateDistanceAsync(string? userAddress, string? jobLocation)
        {
            if (string.IsNullOrEmpty(userAddress) || string.IsNullOrEmpty(jobLocation))
                return null;

            try
            {
                // Simple distance calculation based on city names
                // In a real implementation, you would use proper geocoding
                var userCity = ExtractCityFromAddress(userAddress);
                var jobCity = ExtractCityFromAddress(jobLocation);

                if (string.IsNullOrEmpty(userCity) || string.IsNullOrEmpty(jobCity))
                    return null;

                // If same city, return 0
                if (userCity.Equals(jobCity, StringComparison.OrdinalIgnoreCase))
                    return 0;

                // Simple distance mapping for major cities in Vietnam
                var cityDistances = new Dictionary<string, Dictionary<string, double>>
                {
                    ["hà nội"] = new Dictionary<string, double>
                    {
                        ["hồ chí minh"] = 1130,
                        ["đà nẵng"] = 760,
                        ["hải phòng"] = 120,
                        ["cần thơ"] = 1200
                    },
                    ["hồ chí minh"] = new Dictionary<string, double>
                    {
                        ["hà nội"] = 1130,
                        ["đà nẵng"] = 650,
                        ["hải phòng"] = 1200,
                        ["cần thơ"] = 170
                    },
                    ["đà nẵng"] = new Dictionary<string, double>
                    {
                        ["hà nội"] = 760,
                        ["hồ chí minh"] = 650,
                        ["hải phòng"] = 800,
                        ["cần thơ"] = 700
                    }
                };

                var userCityLower = userCity.ToLower();
                var jobCityLower = jobCity.ToLower();

                if (cityDistances.ContainsKey(userCityLower) && 
                    cityDistances[userCityLower].ContainsKey(jobCityLower))
                {
                    return cityDistances[userCityLower][jobCityLower];
                }

                // Default distance for unknown cities
                return 50;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error calculating distance between {UserAddress} and {JobLocation}", userAddress, jobLocation);
                return null;
            }
        }

        private string ExtractCityFromAddress(string address)
        {
            if (string.IsNullOrEmpty(address))
                return string.Empty;

            var majorCities = new[]
            {
                "Hà Nội", "Hồ Chí Minh", "Đà Nẵng", "Hải Phòng", "Cần Thơ", "Nha Trang", "Huế", "Vũng Tàu",
                "Quy Nhon", "Thái Nguyên", "Nam Định", "Vinh", "Buôn Ma Thuột", "Hạ Long", "Long Xuyên",
                "Thủ Dầu Một", "Biên Hòa", "Rạch Giá", "Mỹ Tho", "Cao Lãnh", "Sóc Trăng", "Bạc Liêu",
                "Cà Mau", "Kiên Giang", "An Giang", "Đồng Tháp", "Vĩnh Long", "Trà Vinh", "Bến Tre"
            };

            foreach (var city in majorCities)
            {
                if (address.Contains(city, StringComparison.OrdinalIgnoreCase))
                {
                    return city;
                }
            }

            // If no major city found, try to extract from common patterns
            var patterns = new[]
            {
                @"Thành phố\s+([^,\n]+)",
                @"Tỉnh\s+([^,\n]+)",
                @"([^,\n]+)\s*,\s*Việt Nam"
            };

            foreach (var pattern in patterns)
            {
                var match = Regex.Match(address, pattern, RegexOptions.IgnoreCase);
                if (match.Success)
                {
                    return match.Groups[1].Value.Trim();
                }
            }

            return string.Empty;
        }

        /// <summary>
        /// Tạo giải thích chi tiết về độ phù hợp của công việc
        /// </summary>
        private async Task<JobRecommendationExplanationDto> GenerateDetailedExplanationAsync(
            JobPosting job, 
            CandidateInfo? candidate, 
            User user, 
            double matchScore,
            double? distanceKm)
        {
            var explanation = new JobRecommendationExplanationDto
            {
                OverallMatchScore = matchScore
            };

            // 1. Skill Match Explanation
            explanation.SkillMatch = GenerateSkillMatchExplanation(job, candidate);

            // 2. Salary Fit Explanation
            explanation.SalaryFit = GenerateSalaryFitExplanation(job, candidate);

            // 3. Distance Proximity Explanation
            explanation.DistanceProximity = GenerateDistanceProximityExplanation(user, job, distanceKm);

            // 4. Schedule Compatibility Explanation
            explanation.ScheduleCompatibility = GenerateScheduleCompatibilityExplanation(job, candidate);

            // 5. Experience Suitability Explanation
            explanation.ExperienceSuitability = GenerateExperienceSuitabilityExplanation(job, candidate);

            // 6. Generate human-readable explanations
            explanation.HumanReadableExplanations = GenerateHumanReadableExplanations(explanation);

            // 7. Generate summary explanation
            explanation.SummaryExplanation = GenerateSummaryExplanation(explanation);

            return explanation;
        }

        /// <summary>
        /// Tạo giải thích về kỹ năng
        /// </summary>
        private SkillMatchExplanationDto GenerateSkillMatchExplanation(
            JobPosting job, 
            CandidateInfo? candidate)
        {
            var skillExplanation = new SkillMatchExplanationDto();

            if (candidate == null || string.IsNullOrEmpty(candidate.Skills) || string.IsNullOrEmpty(job.Requirements))
            {
                skillExplanation.Score = 0.5; // Default score khi không có dữ liệu
                skillExplanation.Explanation = "Không đủ thông tin để đánh giá kỹ năng";
                return skillExplanation;
            }

            var userSkills = ExtractSkillsFromText(candidate.Skills);
            var jobSkills = ExtractSkillsFromText(job.Requirements);

            if (!jobSkills.Any())
            {
                skillExplanation.Score = 0.6; // Default khi job không yêu cầu kỹ năng cụ thể
                skillExplanation.Explanation = "Công việc không yêu cầu kỹ năng cụ thể";
                return skillExplanation;
            }

            skillExplanation.MatchedSkills = userSkills.Intersect(jobSkills, StringComparer.OrdinalIgnoreCase).ToList();
            skillExplanation.MissingSkills = jobSkills.Except(userSkills, StringComparer.OrdinalIgnoreCase).ToList();
            skillExplanation.MatchedSkillsCount = skillExplanation.MatchedSkills.Count;
            skillExplanation.TotalRequiredSkills = jobSkills.Count;
            skillExplanation.Score = (double)skillExplanation.MatchedSkillsCount / skillExplanation.TotalRequiredSkills;

            // Generate explanation text
            var percentage = skillExplanation.MatchPercentage;
            if (percentage >= 80)
            {
                skillExplanation.Explanation = $"Công việc này khớp {percentage:F0}% kỹ năng của bạn ({skillExplanation.MatchedSkillsCount}/{skillExplanation.TotalRequiredSkills} kỹ năng)";
            }
            else if (percentage >= 50)
            {
                skillExplanation.Explanation = $"Công việc này khớp {percentage:F0}% kỹ năng của bạn. Bạn có {skillExplanation.MatchedSkillsCount} trong số {skillExplanation.TotalRequiredSkills} kỹ năng yêu cầu";
            }
            else
            {
                skillExplanation.Explanation = $"Công việc này khớp {percentage:F0}% kỹ năng của bạn ({skillExplanation.MatchedSkillsCount}/{skillExplanation.TotalRequiredSkills} kỹ năng). Bạn có thể cần học thêm một số kỹ năng";
            }

            return skillExplanation;
        }

        /// <summary>
        /// Tạo giải thích về mức lương
        /// </summary>
        private SalaryFitExplanationDto GenerateSalaryFitExplanation(
            JobPosting job, 
            CandidateInfo? candidate)
        {
            var salaryExplanation = new SalaryFitExplanationDto
            {
                JobSalary = job.Salary
            };

            // Lấy expected salary từ candidate (có thể từ preferences hoặc profile)
            // Tạm thời giả sử không có, có thể mở rộng sau
            salaryExplanation.ExpectedSalary = null;

            if (!job.Salary.HasValue)
            {
                salaryExplanation.Score = 0.5;
                salaryExplanation.Status = "unknown";
                salaryExplanation.Explanation = "Công việc không công bố mức lương cụ thể";
                return salaryExplanation;
            }

            // Nếu có expected salary, so sánh
            if (salaryExplanation.ExpectedSalary.HasValue)
            {
                var jobSalary = job.Salary.Value;
                var expectedSalary = salaryExplanation.ExpectedSalary.Value;
                salaryExplanation.SalaryPercentage = (double)(jobSalary / expectedSalary) * 100;

                if (jobSalary >= expectedSalary * 1.1m)
                {
                    salaryExplanation.Score = 1.0;
                    salaryExplanation.Status = "above";
                    salaryExplanation.Explanation = $"Mức lương ({jobSalary:N0} VNĐ) cao hơn mong đợi của bạn ({expectedSalary:N0} VNĐ)";
                }
                else if (jobSalary >= expectedSalary * 0.9m)
                {
                    salaryExplanation.Score = 0.9;
                    salaryExplanation.Status = "within";
                    salaryExplanation.Explanation = $"Mức lương ({jobSalary:N0} VNĐ) nằm trong phạm vi mong đợi của bạn";
                }
                else if (jobSalary >= expectedSalary * 0.7m)
                {
                    salaryExplanation.Score = 0.7;
                    salaryExplanation.Status = "below";
                    salaryExplanation.Explanation = $"Mức lương ({jobSalary:N0} VNĐ) thấp hơn một chút so với mong đợi của bạn ({expectedSalary:N0} VNĐ)";
                }
                else
                {
                    salaryExplanation.Score = 0.5;
                    salaryExplanation.Status = "below";
                    salaryExplanation.Explanation = $"Mức lương ({jobSalary:N0} VNĐ) thấp hơn đáng kể so với mong đợi của bạn ({expectedSalary:N0} VNĐ)";
                }
            }
            else
            {
                // Không có expected salary, đánh giá dựa trên mức lương tuyệt đối
                var salary = job.Salary.Value;
                if (salary >= 20000000) // >= 20 triệu
                {
                    salaryExplanation.Score = 0.9;
                    salaryExplanation.Status = "above";
                    salaryExplanation.Explanation = $"Mức lương {salary:N0} VNĐ là một mức lương hấp dẫn";
                }
                else if (salary >= 10000000) // >= 10 triệu
                {
                    salaryExplanation.Score = 0.7;
                    salaryExplanation.Status = "within";
                    salaryExplanation.Explanation = $"Mức lương {salary:N0} VNĐ ở mức trung bình";
                }
                else
                {
                    salaryExplanation.Score = 0.5;
                    salaryExplanation.Status = "below";
                    salaryExplanation.Explanation = $"Mức lương {salary:N0} VNĐ";
                }
            }

            return salaryExplanation;
        }

        /// <summary>
        /// Tạo giải thích về khoảng cách
        /// </summary>
        private DistanceProximityExplanationDto GenerateDistanceProximityExplanation(
            User user, 
            JobPosting job, 
            double? distanceKm)
        {
            var distanceExplanation = new DistanceProximityExplanationDto
            {
                UserLocation = user.Address,
                JobLocation = job.Location,
                DistanceKm = distanceKm
            };

            if (!distanceKm.HasValue)
            {
                distanceExplanation.Score = 0.5;
                distanceExplanation.ProximityLevel = "unknown";
                distanceExplanation.Explanation = "Không thể xác định khoảng cách";
                return distanceExplanation;
            }

            var distance = distanceKm.Value;

            if (distance <= 5)
            {
                distanceExplanation.Score = 1.0;
                distanceExplanation.ProximityLevel = "very_close";
                distanceExplanation.Explanation = $"Công việc rất gần bạn (chỉ {distance:F1} km)";
            }
            else if (distance <= 15)
            {
                distanceExplanation.Score = 0.9;
                distanceExplanation.ProximityLevel = "close";
                distanceExplanation.Explanation = $"Công việc gần bạn ({distance:F1} km)";
            }
            else if (distance <= 30)
            {
                distanceExplanation.Score = 0.7;
                distanceExplanation.ProximityLevel = "moderate";
                distanceExplanation.Explanation = $"Công việc cách bạn {distance:F1} km - khoảng cách vừa phải";
            }
            else if (distance <= 50)
            {
                distanceExplanation.Score = 0.5;
                distanceExplanation.ProximityLevel = "moderate";
                distanceExplanation.Explanation = $"Công việc cách bạn {distance:F1} km - có thể cần đi lại xa hơn";
            }
            else
            {
                distanceExplanation.Score = 0.3;
                distanceExplanation.ProximityLevel = "far";
                distanceExplanation.Explanation = $"Công việc cách bạn {distance:F1} km - khoảng cách khá xa";
            }

            return distanceExplanation;
        }

        /// <summary>
        /// Tạo giải thích về lịch làm việc
        /// </summary>
        private ScheduleCompatibilityExplanationDto GenerateScheduleCompatibilityExplanation(
            JobPosting job, 
            CandidateInfo? candidate)
        {
            var scheduleExplanation = new ScheduleCompatibilityExplanationDto
            {
                WorkType = job.WorkType,
                WorkSchedule = job.WorkSchedule,
                HoursPerWeek = EstimateHoursPerWeek(job),
                IsFlexible = job.WorkSchedules?.Any(ws => ws.IsFlexible) == true || 
                            job.WorkType?.Contains("remote", StringComparison.OrdinalIgnoreCase) == true ||
                            job.WorkType?.Contains("flexible", StringComparison.OrdinalIgnoreCase) == true
            };

            // Tạm thời không có preferred hours từ candidate, có thể mở rộng sau
            scheduleExplanation.PreferredHoursPerWeek = null;

            // Đánh giá dựa trên work type
            if (scheduleExplanation.IsFlexible)
            {
                scheduleExplanation.Score = 0.9;
                scheduleExplanation.CompatibilityLevel = "perfect";
                scheduleExplanation.Explanation = "Công việc có lịch làm việc linh hoạt, phù hợp với sinh viên";
            }
            else if (job.WorkType?.Contains("part-time", StringComparison.OrdinalIgnoreCase) == true)
            {
                scheduleExplanation.Score = 0.8;
                scheduleExplanation.CompatibilityLevel = "good";
                var hours = scheduleExplanation.HoursPerWeek ?? 20;
                scheduleExplanation.Explanation = $"Công việc part-time, khoảng {hours:F0} giờ/tuần - phù hợp với lịch học";
            }
            else if (job.WorkType?.Contains("remote", StringComparison.OrdinalIgnoreCase) == true)
            {
                scheduleExplanation.Score = 0.85;
                scheduleExplanation.CompatibilityLevel = "good";
                scheduleExplanation.Explanation = "Công việc làm việc từ xa - linh hoạt về thời gian và địa điểm";
            }
            else
            {
                var hours = scheduleExplanation.HoursPerWeek ?? 40;
                if (hours <= 30)
                {
                    scheduleExplanation.Score = 0.7;
                    scheduleExplanation.CompatibilityLevel = "moderate";
                    scheduleExplanation.Explanation = $"Công việc {job.WorkType}, khoảng {hours:F0} giờ/tuần";
                }
                else
                {
                    scheduleExplanation.Score = 0.5;
                    scheduleExplanation.CompatibilityLevel = "moderate";
                    scheduleExplanation.Explanation = $"Công việc {job.WorkType}, khoảng {hours:F0} giờ/tuần - cần cân nhắc với lịch học";
                }
            }

            return scheduleExplanation;
        }

        /// <summary>
        /// Tạo giải thích về kinh nghiệm
        /// </summary>
        private ExperienceSuitabilityExplanationDto GenerateExperienceSuitabilityExplanation(
            JobPosting job, 
            CandidateInfo? candidate)
        {
            var experienceExplanation = new ExperienceSuitabilityExplanationDto
            {
                CandidateExperienceYears = candidate?.ExperienceYears,
                RequiredExperienceLevel = job.ExperienceLevel
            };

            if (!candidate?.ExperienceYears.HasValue == true || string.IsNullOrEmpty(job.ExperienceLevel))
            {
                experienceExplanation.Score = 0.6;
                experienceExplanation.SuitabilityLevel = "unknown";
                experienceExplanation.Explanation = "Không đủ thông tin để đánh giá kinh nghiệm";
                return experienceExplanation;
            }

            var userExp = candidate.ExperienceYears.Value;
            var experienceMatch = CalculateExperienceMatch(userExp, job.ExperienceLevel);
            experienceExplanation.Score = experienceMatch;

            var level = job.ExperienceLevel.ToLower();

            if (level.Contains("intern") || level.Contains("fresher") || level.Contains("entry"))
            {
                if (userExp <= 1)
                {
                    experienceExplanation.SuitabilityLevel = "perfect";
                    experienceExplanation.Explanation = "Yêu cầu kinh nghiệm entry-level - rất phù hợp với bạn";
                }
                else
                {
                    experienceExplanation.SuitabilityLevel = "suitable";
                    experienceExplanation.Explanation = "Yêu cầu kinh nghiệm entry-level - bạn có nhiều kinh nghiệm hơn yêu cầu";
                }
            }
            else if (level.Contains("junior") || level.Contains("1-2") || level.Contains("2-3"))
            {
                if (userExp >= 1 && userExp <= 3)
                {
                    experienceExplanation.SuitabilityLevel = "perfect";
                    experienceExplanation.Explanation = $"Yêu cầu kinh nghiệm junior ({userExp} năm) - phù hợp với bạn";
                }
                else if (userExp < 1)
                {
                    experienceExplanation.SuitabilityLevel = "acceptable";
                    experienceExplanation.Explanation = "Yêu cầu kinh nghiệm junior - bạn có thể học hỏi nhanh";
                }
                else
                {
                    experienceExplanation.SuitabilityLevel = "suitable";
                    experienceExplanation.Explanation = $"Yêu cầu kinh nghiệm junior - bạn có {userExp} năm kinh nghiệm";
                }
            }
            else if (level.Contains("middle") || level.Contains("mid") || level.Contains("3-5") || level.Contains("4-6"))
            {
                if (userExp >= 3 && userExp <= 6)
                {
                    experienceExplanation.SuitabilityLevel = "perfect";
                    experienceExplanation.Explanation = $"Yêu cầu kinh nghiệm middle ({userExp} năm) - rất phù hợp";
                }
                else if (userExp < 3)
                {
                    experienceExplanation.SuitabilityLevel = "challenging";
                    experienceExplanation.Explanation = "Yêu cầu kinh nghiệm middle - bạn có thể cần học hỏi thêm";
                }
                else
                {
                    experienceExplanation.SuitabilityLevel = "suitable";
                    experienceExplanation.Explanation = $"Yêu cầu kinh nghiệm middle - bạn có {userExp} năm kinh nghiệm";
                }
            }
            else if (level.Contains("senior") || level.Contains("lead") || level.Contains("5+") || level.Contains("6+"))
            {
                if (userExp >= 5)
                {
                    experienceExplanation.SuitabilityLevel = "perfect";
                    experienceExplanation.Explanation = $"Yêu cầu kinh nghiệm senior ({userExp} năm) - phù hợp với bạn";
                }
                else
                {
                    experienceExplanation.SuitabilityLevel = "challenging";
                    experienceExplanation.Explanation = "Yêu cầu kinh nghiệm senior - đây là cơ hội thử thách để phát triển";
                }
            }
            else
            {
                experienceExplanation.SuitabilityLevel = "suitable";
                experienceExplanation.Explanation = $"Bạn có {userExp} năm kinh nghiệm";
            }

            return experienceExplanation;
        }

        /// <summary>
        /// Tạo danh sách các câu giải thích ngắn gọn, dễ hiểu
        /// </summary>
        private List<string> GenerateHumanReadableExplanations(JobRecommendationExplanationDto explanation)
        {
            var explanations = new List<string>();

            // Skill match explanation
            if (explanation.SkillMatch.Score >= 0.7)
            {
                explanations.Add($"Công việc này khớp {explanation.SkillMatch.MatchPercentage:F0}% kỹ năng của bạn");
            }
            else if (explanation.SkillMatch.Score >= 0.4)
            {
                explanations.Add($"Bạn có {explanation.SkillMatch.MatchedSkillsCount}/{explanation.SkillMatch.TotalRequiredSkills} kỹ năng yêu cầu");
            }

            // Salary explanation
            if (explanation.SalaryFit.Status == "above" || explanation.SalaryFit.Status == "within")
            {
                if (explanation.SalaryFit.JobSalary.HasValue)
                {
                    explanations.Add($"Mức lương phù hợp với mong đợi ({explanation.SalaryFit.JobSalary:N0} VNĐ)");
                }
            }

            // Distance explanation
            if (explanation.DistanceProximity.DistanceKm.HasValue)
            {
                var distance = explanation.DistanceProximity.DistanceKm.Value;
                if (distance <= 15)
                {
                    explanations.Add($"Công việc rất gần bạn (chỉ {distance:F1} km)");
                }
                else if (distance <= 30)
                {
                    explanations.Add($"Công việc cách bạn {distance:F1} km - khoảng cách hợp lý");
                }
            }

            // Schedule explanation
            if (explanation.ScheduleCompatibility.IsFlexible)
            {
                explanations.Add("Lịch làm việc linh hoạt, phù hợp với sinh viên");
            }
            else if (explanation.ScheduleCompatibility.WorkType?.Contains("part-time", StringComparison.OrdinalIgnoreCase) == true)
            {
                explanations.Add("Công việc part-time, phù hợp với lịch học");
            }

            // Experience explanation
            if (explanation.ExperienceSuitability.SuitabilityLevel == "perfect")
            {
                explanations.Add(explanation.ExperienceSuitability.Explanation);
            }

            // If no explanations generated, add default
            if (!explanations.Any())
            {
                explanations.Add("Công việc này có thể phù hợp với bạn");
            }

            return explanations;
        }

        /// <summary>
        /// Tạo câu tóm tắt giải thích chính
        /// </summary>
        private string GenerateSummaryExplanation(JobRecommendationExplanationDto explanation)
        {
            var overallScore = explanation.OverallMatchPercentage;
            var reasons = new List<string>();

            if (explanation.SkillMatch.Score >= 0.7)
            {
                reasons.Add($"khớp {explanation.SkillMatch.MatchPercentage:F0}% kỹ năng");
            }

            if (explanation.DistanceProximity.ProximityLevel == "very_close" || explanation.DistanceProximity.ProximityLevel == "close")
            {
                reasons.Add($"gần khu vực của bạn");
            }

            if (explanation.ScheduleCompatibility.IsFlexible || 
                explanation.ScheduleCompatibility.WorkType?.Contains("part-time", StringComparison.OrdinalIgnoreCase) == true)
            {
                reasons.Add("lịch làm việc linh hoạt");
            }

            if (reasons.Any())
            {
                return $"Công việc này phù hợp {overallScore:F0}% với hồ sơ của bạn vì {string.Join(", ", reasons)}";
            }

            return overallScore >= 70 
                ? $"Công việc này phù hợp {overallScore:F0}% với hồ sơ của bạn" 
                : $"Công việc này có thể phù hợp với bạn (độ phù hợp: {overallScore:F0}%)";
        }

        #region Advanced Recommendation Features

        /// <summary>
        /// Submit feedback về một recommendation
        /// </summary>
        public async Task<bool> SubmitRecommendationFeedbackAsync(RecommendationFeedbackDto feedback)
        {
            try
            {
                // In a production system, you would save this to a database table
                // For now, we'll log it for future implementation
                _logger.LogInformation(
                    "User {UserId} submitted feedback {FeedbackType} for job {JobId}. Rating: {Rating}, Reason: {Reason}",
                    feedback.UserId, feedback.FeedbackType, feedback.JobId, feedback.Rating, feedback.Reason);

                // TODO: Save to RecommendationFeedback table in database
                // Example: await _context.RecommendationFeedbacks.AddAsync(new RecommendationFeedback { ... });
                // await _context.SaveChangesAsync();

                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error submitting recommendation feedback");
                return false;
            }
        }

        /// <summary>
        /// So sánh nhiều jobs với nhau
        /// </summary>
        public async Task<JobComparisonResponseDto> CompareJobsAsync(JobComparisonDto request)
        {
            try
            {
                var jobs = await _context.JobPostings
                    .Where(jp => request.JobIds.Contains(jp.IdJobPost) && jp.PostStatus == "open")
                    .Include(jp => jp.Company)
                    .ToListAsync();

                if (!jobs.Any())
                {
                    return new JobComparisonResponseDto();
                }

                var user = !string.IsNullOrEmpty(request.UserId)
                    ? await _context.Users.FindAsync(request.UserId)
                    : null;
                var candidate = !string.IsNullOrEmpty(request.UserId)
                    ? await _context.CandidateInfo.FirstOrDefaultAsync(c => c.IdUser == request.UserId)
                    : null;

                var comparedJobs = new List<ComparedJobDto>();

                foreach (var job in jobs)
                {
                    var matchScore = user != null 
                        ? await CalculateJobMatchScoreAsync(request.UserId ?? "", job.IdJobPost)
                        : 0.5;
                    
                    var distanceKm = user != null
                        ? await CalculateDistanceAsync(user.Address, job.Location)
                        : null;

                    var explanation = user != null
                        ? await GenerateDetailedExplanationAsync(job, candidate, user, matchScore, distanceKm)
                        : null;

                    var scores = new Dictionary<string, double>
                    {
                        ["skill"] = explanation?.SkillMatch.Score ?? 0,
                        ["salary"] = explanation?.SalaryFit.Score ?? 0,
                        ["distance"] = explanation?.DistanceProximity.Score ?? 0,
                        ["schedule"] = explanation?.ScheduleCompatibility.Score ?? 0,
                        ["experience"] = explanation?.ExperienceSuitability.Score ?? 0
                    };

                    var jobDto = await MapJobPostingToDtoAsync(job, candidate, user ?? new User { IdUser = "" }, matchScore, distanceKm);

                    comparedJobs.Add(new ComparedJobDto
                    {
                        Job = jobDto,
                        Explanation = explanation,
                        Scores = scores,
                        OverallScore = matchScore,
                        Rank = 0 // Will be set after sorting
                    });
                }

                // Sort by overall score
                comparedJobs = comparedJobs
                    .OrderByDescending(j => j.OverallScore)
                    .Select((job, index) =>
                    {
                        job.Rank = index + 1;
                        return job;
                    })
                    .ToList();

                // Build summary
                var summary = new ComparisonSummaryDto
                {
                    BestMatchJobId = comparedJobs.FirstOrDefault()?.Job.IdJobPost ?? "",
                    BestSalaryJobId = comparedJobs.OrderByDescending(j => j.Job.Salary ?? 0).FirstOrDefault()?.Job.IdJobPost ?? "",
                    ClosestJobId = comparedJobs.Where(j => j.Explanation?.DistanceProximity.DistanceKm.HasValue == true)
                        .OrderBy(j => j.Explanation!.DistanceProximity.DistanceKm)
                        .FirstOrDefault()?.Job.IdJobPost ?? "",
                    Recommendations = comparedJobs.Select(j => j.Job.IdJobPost).ToList()
                };

                return new JobComparisonResponseDto
                {
                    Jobs = comparedJobs,
                    Summary = summary
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error comparing jobs");
                return new JobComparisonResponseDto();
            }
        }

        /// <summary>
        /// Lấy lịch sử recommendations của user
        /// </summary>
        public async Task<List<RecommendationHistoryDto>> GetRecommendationHistoryAsync(string userId, int limit = 50)
        {
            try
            {
                // In production, this would query a RecommendationHistory table
                // For now, we'll return recent recommendations from the current session
                var request = new JobRecommendationRequestDto
                {
                    UserId = userId,
                    Limit = limit
                };

                var recommendations = await GetPersonalizedRecommendationsAsync(request);

                return recommendations.Select((rec, index) => new RecommendationHistoryDto
                {
                    Id = Guid.NewGuid().ToString(),
                    UserId = userId,
                    JobId = rec.IdJobPost,
                    RecommendedAt = DateTime.UtcNow.AddMinutes(-index), // Simulated timestamp
                    MatchScore = rec.MatchScore,
                    JobDetails = rec
                }).ToList();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting recommendation history for user {UserId}", userId);
                return new List<RecommendationHistoryDto>();
            }
        }

        /// <summary>
        /// Lấy thống kê recommendations của user
        /// </summary>
        public async Task<RecommendationStatsDto> GetRecommendationStatsAsync(string userId)
        {
            try
            {
                var history = await GetRecommendationHistoryAsync(userId, 100);

                var stats = new RecommendationStatsDto
                {
                    TotalRecommendations = history.Count,
                    AverageMatchScore = history.Any() ? history.Average(h => h.MatchScore) : 0,
                    ViewedCount = history.Count(h => h.FeedbackType == "viewed"),
                    LikedCount = history.Count(h => h.FeedbackType == "like"),
                    DislikedCount = history.Count(h => h.FeedbackType == "dislike"),
                    AppliedCount = history.Count(h => h.FeedbackType == "applied")
                };

                // Extract top skills from job details
                var allSkills = history
                    .Where(h => h.JobDetails?.MatchedSkills != null)
                    .SelectMany(h => h.JobDetails!.MatchedSkills)
                    .GroupBy(s => s)
                    .OrderByDescending(g => g.Count())
                    .Take(10)
                    .ToDictionary(g => g.Key, g => g.Count());

                stats.TopSkills = allSkills;

                // Extract top locations
                var allLocations = history
                    .Where(h => !string.IsNullOrEmpty(h.JobDetails?.Location))
                    .GroupBy(h => h.JobDetails!.Location)
                    .OrderByDescending(g => g.Count())
                    .Take(10)
                    .ToDictionary(g => g.Key, g => g.Count());

                stats.TopLocations = allLocations;

                // Generate trends (last 7 days)
                var trends = new List<RecommendationTrendDto>();
                for (int i = 6; i >= 0; i--)
                {
                    var date = DateTime.UtcNow.Date.AddDays(-i);
                    var dayHistory = history.Where(h => h.RecommendedAt.Date == date).ToList();
                    trends.Add(new RecommendationTrendDto
                    {
                        Date = date,
                        RecommendationCount = dayHistory.Count,
                        ViewCount = dayHistory.Count(h => h.FeedbackType == "viewed"),
                        LikeCount = dayHistory.Count(h => h.FeedbackType == "like"),
                        AverageScore = dayHistory.Any() ? dayHistory.Average(h => h.MatchScore) : 0
                    });
                }

                stats.Trends = trends;

                return stats;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting recommendation stats for user {UserId}", userId);
                return new RecommendationStatsDto();
            }
        }

        /// <summary>
        /// Lấy chi tiết một job được recommend với explanation đầy đủ
        /// </summary>
        public async Task<JobRecommendationDto?> GetRecommendedJobDetailsAsync(string userId, string jobId)
        {
            try
            {
                var job = await _context.JobPostings
                    .Include(jp => jp.Company)
                    .FirstOrDefaultAsync(jp => jp.IdJobPost == jobId);

                if (job == null)
                    return null;

                var user = await _context.Users.FindAsync(userId);
                if (user == null)
                    return null;

                var candidate = await _context.CandidateInfo
                    .FirstOrDefaultAsync(c => c.IdUser == userId);

                var matchScore = await CalculateJobMatchScoreAsync(userId, jobId);
                var distanceKm = await CalculateDistanceAsync(user.Address, job.Location);

                return await MapJobPostingToDtoAsync(job, candidate, user, matchScore, distanceKm);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting recommended job details for user {UserId} and job {JobId}", userId, jobId);
                return null;
            }
        }

        #endregion

        #region Enhanced Scoring Methods

        /// <summary>
        /// Tính diversity score để tránh recommendations quá giống nhau
        /// </summary>
        private double CalculateDiversityScore(JobRecommendationDto newJob, List<JobRecommendationDto> existingJobs)
        {
            if (!existingJobs.Any())
                return 1.0; // First job has maximum diversity

            double minSimilarity = 1.0;

            foreach (var existingJob in existingJobs)
            {
                double similarity = 0.0;

                // Compare skills
                var newSkills = newJob.MatchedSkills?.ToHashSet(StringComparer.OrdinalIgnoreCase) ?? new HashSet<string>();
                var existingSkills = existingJob.MatchedSkills?.ToHashSet(StringComparer.OrdinalIgnoreCase) ?? new HashSet<string>();
                if (newSkills.Any() && existingSkills.Any())
                {
                    var intersection = newSkills.Intersect(existingSkills).Count();
                    var union = newSkills.Union(existingSkills).Count();
                    similarity += (double)intersection / union * 0.4; // 40% weight for skills
                }

                // Compare location
                if (newJob.Location == existingJob.Location)
                {
                    similarity += 0.2; // 20% weight for location
                }
                else if (newJob.DistanceKm.HasValue && existingJob.DistanceKm.HasValue)
                {
                    var distanceDiff = Math.Abs(newJob.DistanceKm.Value - existingJob.DistanceKm.Value);
                    similarity += Math.Max(0, 0.2 - distanceDiff / 50.0); // Decrease with distance difference
                }

                // Compare salary
                if (newJob.Salary.HasValue && existingJob.Salary.HasValue)
                {
                    var salaryDiff = Math.Abs((double)(newJob.Salary.Value - existingJob.Salary.Value)) / Math.Max((double)newJob.Salary.Value, (double)existingJob.Salary.Value);
                    similarity += (1 - Math.Min(salaryDiff, 1.0)) * 0.2; // 20% weight for salary
                }

                // Compare company
                if (newJob.IdCompany == existingJob.IdCompany)
                {
                    similarity += 0.2; // 20% weight for company
                }

                minSimilarity = Math.Min(minSimilarity, similarity);
            }

            return 1.0 - minSimilarity; // Diversity = 1 - similarity
        }

        /// <summary>
        /// Tính freshness score để ưu tiên jobs mới
        /// </summary>
        private double CalculateFreshnessScore(DateTime createdAt)
        {
            var daysSinceCreation = (DateTime.UtcNow - createdAt).TotalDays;

            // Jobs posted within 7 days get high score
            if (daysSinceCreation <= 7)
                return 1.0;

            // Jobs posted within 30 days get medium-high score
            if (daysSinceCreation <= 30)
                return 1.0 - (daysSinceCreation - 7) / 23.0 * 0.5; // Linear decay from 1.0 to 0.5

            // Jobs older than 30 days get low score
            if (daysSinceCreation <= 90)
                return 0.5 - (daysSinceCreation - 30) / 60.0 * 0.3; // Linear decay from 0.5 to 0.2

            return 0.2; // Minimum freshness score
        }

        /// <summary>
        /// Tính toán match score với weights tùy chỉnh
        /// </summary>
        private async Task<double> CalculateJobMatchScoreWithWeightsAsync(
            string userId, 
            string jobId, 
            RecommendationWeightsDto? customWeights)
        {
            var baseScore = await CalculateJobMatchScoreAsync(userId, jobId);

            // If no custom weights, return base score
            if (customWeights == null)
                return baseScore;

            // Recalculate with custom weights
            var user = await _context.Users.FindAsync(userId);
            var candidate = await _context.CandidateInfo.FirstOrDefaultAsync(c => c.IdUser == userId);
            var job = await _context.JobPostings
                .Include(jp => jp.Company)
                .FirstOrDefaultAsync(jp => jp.IdJobPost == jobId);

            if (user == null || job == null)
                return baseScore;

            var explanation = await GenerateDetailedExplanationAsync(
                job, 
                candidate, 
                user, 
                baseScore, 
                await CalculateDistanceAsync(user.Address, job.Location));

            // Normalize weights to sum to 1.0
            var totalWeight = customWeights.SkillWeight + customWeights.SalaryWeight + 
                            customWeights.DistanceWeight + customWeights.ScheduleWeight + 
                            customWeights.ExperienceWeight;

            if (totalWeight <= 0)
                return baseScore;

            var normalizedWeights = new RecommendationWeightsDto
            {
                SkillWeight = customWeights.SkillWeight / totalWeight,
                SalaryWeight = customWeights.SalaryWeight / totalWeight,
                DistanceWeight = customWeights.DistanceWeight / totalWeight,
                ScheduleWeight = customWeights.ScheduleWeight / totalWeight,
                ExperienceWeight = customWeights.ExperienceWeight / totalWeight
            };

            var weightedScore = 
                explanation.SkillMatch.Score * normalizedWeights.SkillWeight +
                explanation.SalaryFit.Score * normalizedWeights.SalaryWeight +
                explanation.DistanceProximity.Score * normalizedWeights.DistanceWeight +
                explanation.ScheduleCompatibility.Score * normalizedWeights.ScheduleWeight +
                explanation.ExperienceSuitability.Score * normalizedWeights.ExperienceWeight;

            return Math.Min(weightedScore, 1.0);
        }

        /// <summary>
        /// Helper method để filter job postings theo industry
        /// </summary>
        private async Task<IQueryable<JobPosting>> ApplyIndustryFilterAsync(IQueryable<JobPosting> query, string industry)
        {
            if (string.IsNullOrWhiteSpace(industry))
                return query;

            // Normalize industry value
            var industryLower = industry.ToLower().Trim();

            // Map các giá trị phổ biến sang tên tiếng Việt
            var industryMappings = new Dictionary<string, List<string>>
            {
                { "design", new List<string> { "Thiết kế", "Design", "Designer", "Thiết Kế" } },
                { "marketing", new List<string> { "Marketing", "Tiếp thị", "Quảng cáo", "Tiếp Thị" } },
                { "it", new List<string> { "IT", "Công nghệ thông tin", "CNTT", "Technology", "Công Nghệ Thông Tin" } },
                { "sales", new List<string> { "Sales", "Kinh doanh", "Bán hàng", "Kinh Doanh" } },
                { "finance", new List<string> { "Finance", "Tài chính", "Tài Chính" } },
                { "hr", new List<string> { "HR", "Nhân sự", "Human Resources", "Nhân Sự" } },
                { "education", new List<string> { "Education", "Giáo dục", "Giáo Dục" } },
                { "healthcare", new List<string> { "Healthcare", "Y tế", "Sức khỏe", "Y Tế" } },
                { "manufacturing", new List<string> { "Manufacturing", "Sản xuất", "Sản Xuất" } },
                { "realestate", new List<string> { "RealEstate", "Bất động sản", "Bất Động Sản" } },
                { "media", new List<string> { "Media", "Truyền thông", "Truyền Thông" } },
                { "e-commerce", new List<string> { "E-commerce", "Thương mại điện tử", "Thương Mại Điện Tử" } },
                { "fintech", new List<string> { "Fintech", "Công nghệ tài chính" } }
            };

            // Tạo danh sách search terms
            var searchTerms = new List<string> { industry };
            if (industryMappings.ContainsKey(industryLower))
            {
                searchTerms.AddRange(industryMappings[industryLower]);
            }

            // Tìm category IDs phù hợp - case insensitive và partial match
            var matchingCategoryIds = await _context.JobCategories
                .Where(c => searchTerms.Any(term => 
                    (c.CategoryCode != null && c.CategoryCode.ToLower() == term.ToLower()) ||
                    (c.CategoryName != null && c.CategoryName.ToLower() == term.ToLower()) ||
                    (c.CategoryCode != null && c.CategoryCode.ToLower().Contains(term.ToLower())) ||
                    (c.CategoryName != null && c.CategoryName.ToLower().Contains(term.ToLower()))
                ))
                .Select(c => c.IdCategory)
                .Distinct()
                .ToListAsync();

            // Tìm company IDs phù hợp - case insensitive
            var matchingCompanyIds = await _context.Companies
                .Where(c => c.Industry != null && searchTerms.Any(term => 
                    c.Industry.ToLower() == term.ToLower() || 
                    c.Industry.ToLower().Contains(term.ToLower())
                ))
                .Select(c => c.IdCompany)
                .Distinct()
                .ToListAsync();

            // Filter job postings
            return query.Where(jp => 
                (jp.IdCategory != null && matchingCategoryIds.Contains(jp.IdCategory)) ||
                (jp.IdCompany != null && matchingCompanyIds.Contains(jp.IdCompany)) ||
                (jp.JobCategory != null && searchTerms.Any(term => jp.JobCategory.ToLower().Contains(term.ToLower())))
            );
        }

        #endregion
    }
}
