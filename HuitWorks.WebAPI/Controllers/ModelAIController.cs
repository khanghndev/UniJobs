using HuitWorks.WebAPI.DTOs;
using HuitWorks.WebAPI.Services;
using Microsoft.AspNetCore.Mvc;

namespace HuitWorks.WebAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class ModelAIController : ControllerBase
    {
        private readonly IModelAIService _modelAiService;

        public ModelAIController(IModelAIService modelAiService)
        {
            _modelAiService = modelAiService;
        }

        [HttpGet("health")]
        public async Task<IActionResult> Health(CancellationToken cancellationToken)
        {
            var responseBody = await _modelAiService.GetHealthAsync(cancellationToken);
            return Content(responseBody, "application/json");
        }

        [HttpPost("recommend")]
        public async Task<IActionResult> Recommend([FromBody] CvRecommendRequestDto request, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(request?.Url))
                return BadRequest(new { message = "url is required" });

            var responseBody = await _modelAiService.RecommendSkillsAsync(new
            {
                url = request.Url,
                top_k_jobs = request.TopKJobs ?? 100,
                top_k_skills = request.TopKSkills ?? 20,
                threshold = request.Threshold ?? 0.85
            }, cancellationToken);

            return Content(responseBody, "application/json");
        }

        [HttpPost("cv/match")]
        public async Task<IActionResult> MatchCV([FromBody] CvUrlRequestDto request, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(request?.Url))
                return BadRequest(new { message = "url is required" });

            var responseBody = await _modelAiService.MatchCvAsync(new
            {
                url = request.Url,
                top_k_jobs = request.TopKJobs ?? 100
            }, cancellationToken);

            return Content(responseBody, "application/json");
        }

        [HttpPost("job/match")]
        public async Task<IActionResult> MatchJob([FromBody] CvTextRequestDto request, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(request?.Text))
                return BadRequest(new { message = "text is required" });

            var responseBody = await _modelAiService.MatchJobAsync(new
            {
                text = request.Text,
                top_k_jobs = request.TopKJobs ?? 100
            }, cancellationToken);

            return Content(responseBody, "application/json");
        }

        [HttpPost("job/add")]
        public async Task<IActionResult> AddJob([FromBody] JobAddRequestDto request, CancellationToken cancellationToken)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.JobId))
                return BadRequest(new { message = "job_id is required" });

            var responseBody = await _modelAiService.AddJobAsync(new
            {
                job_title = request.JobTitle,
                job_industry = request.JobIndustry,
                job_level = request.JobLevel,
                job_location = request.JobLocation,
                job_skills = request.JobSkills,
                job_knowledge = request.JobKnowledge,
                job_language = request.JobLanguage,
                job_id = request.JobId,
                job_text = request.JobText
            }, cancellationToken);

            return Content(responseBody, "application/json");
        }

        [HttpPost("cv/add")]
        public async Task<IActionResult> AddCv([FromBody] CvAddRequestDto request, CancellationToken cancellationToken)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.CvId))
                return BadRequest(new { message = "cv_id is required" });

            var responseBody = await _modelAiService.AddCvAsync(new
            {
                cv_apply_job = request.CvApplyJob,
                cv_industry = request.CvIndustry,
                cv_level = request.CvLevel,
                cv_location = request.CvLocation,
                cv_skills = request.CvSkills,
                cv_knowledge = request.CvKnowledge,
                cv_languages = request.CvLanguages,
                cv_id = request.CvId,
                cv_text = request.CvText
            }, cancellationToken);

            return Content(responseBody, "application/json");
        }
    }
}
