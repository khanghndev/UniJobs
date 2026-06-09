using HuitWorks.WebAPI.DTOs;
using HuitWorks.WebAPI.Models;
using Microsoft.AspNetCore.Hosting;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using System.Linq;
using System.Text.Json;
using System.IO;
using System.Net.Http;

namespace HuitWorks.WebAPI.Services
{
    public interface ICvRenderService
    {
        Task<byte[]> RenderPdfAsync(CvDocumentDto document);
        Task<string> RenderHtmlAsync(CvDocumentDto document);
        Task<string> SavePdfToStorageAsync(byte[] pdfBytes, string fileName);
    }

    public class CvRenderService : ICvRenderService
    {
        private readonly IWebHostEnvironment _environment;
        private readonly ILogger<CvRenderService> _logger;
        private readonly IAppwriteStorageService _appwriteStorageService;
        private readonly IHttpClientFactory _httpClientFactory;

        public CvRenderService(
            IWebHostEnvironment environment,
            ILogger<CvRenderService> logger,
            IAppwriteStorageService appwriteStorageService,
            IHttpClientFactory httpClientFactory)
        {
            _environment = environment;
            _logger = logger;
            _appwriteStorageService = appwriteStorageService;
            _httpClientFactory = httpClientFactory;
            QuestPDF.Settings.License = LicenseType.Community;
        }

        public Task<byte[]> RenderPdfAsync(CvDocumentDto document)
        {
            try
            {
                var pdfDocument = Document.Create(documentContainer =>
                {
                    documentContainer.Page(page =>
                    {
                        page.Size(PageSizes.A4);
                        page.Margin(12, Unit.Point); // 12px margin như preview
                        page.PageColor(Colors.White);
                        page.DefaultTextStyle(x => x.FontSize(12));

                        // Render based on template engine
                        switch (document.Template?.Engine?.ToLower())
                        {
                            case "questpdf":
                                page.Content().Element(c => RenderQuestPdfTemplate(c, document));
                                break;
                            case "razor":
                                // For Razor templates, we would render HTML first then convert to PDF
                                page.Content().Element(c => RenderDefaultTemplate(c, document));
                                break;
                            default:
                                page.Content().Element(c => RenderDefaultTemplate(c, document));
                                break;
                        }
                    });
                });

                var bytes = pdfDocument.GeneratePdf();
                return Task.FromResult(bytes);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error rendering PDF for document {DocumentId}", document.IdDocument);
                throw;
            }
        }

        public Task<string> RenderHtmlAsync(CvDocumentDto document)
        {
            try
            {
                var html = GenerateHtmlFromDocument(document);
                return Task.FromResult(html);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error rendering HTML for document {DocumentId}", document.IdDocument);
                throw;
            }
        }

        public async Task<string> SavePdfToStorageAsync(byte[] pdfBytes, string fileName)
        {
            if (_appwriteStorageService?.IsConfigured == true)
            {
                try
                {
                    return await _appwriteStorageService.UploadCvAsync(pdfBytes, fileName);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to upload CV to Appwrite, falling back to local storage");
                }
            }

            return await SavePdfLocallyAsync(pdfBytes, fileName);
        }

        private async Task<string> SavePdfLocallyAsync(byte[] pdfBytes, string fileName)
        {
            var webRootPath = _environment.WebRootPath;
            if (string.IsNullOrEmpty(webRootPath))
            {
                webRootPath = Path.Combine(_environment.ContentRootPath, "wwwroot");
            }

            var uploadsPath = Path.Combine(webRootPath, "uploads", "cv");
            Directory.CreateDirectory(uploadsPath);

            var filePath = Path.Combine(uploadsPath, fileName);
            await File.WriteAllBytesAsync(filePath, pdfBytes);

            return $"/uploads/cv/{fileName}";
        }

        private void RenderQuestPdfTemplate(IContainer container, CvDocumentDto document)
        {
            var templateSlug = document.Template?.Slug?.ToLower() ?? "classic";
            var useSidebar = templateSlug != "minimal";
            var accentColor = ParseColor(document.ColorScheme ?? "#1c5484");
            
            container.Column(column =>
            {
                // Header section with avatar
                column.Item().PaddingBottom(15).Element(header =>
                {
                    if (document.Content?.PersonalInfo != null)
                    {
                        var personalInfo = document.Content.PersonalInfo;
                        
                        header.Row(headerRow =>
                        {
                            // Avatar (if exists)
                            if (!string.IsNullOrEmpty(personalInfo.Avatar))
                            {
                                try
                                {
                                    var imageBytes = DownloadImageAsync(personalInfo.Avatar).GetAwaiter().GetResult();
                                    if (imageBytes != null && imageBytes.Length > 0)
                                    {
                                        headerRow.AutoItem().Width(96).Height(96)
                                            .Border(4)
                                            .BorderColor(ParseColorToQuestColor(accentColor))
                                            .Background(Colors.White)
                                            .Image(imageBytes)
                                            .FitArea();
                                    }
                                }
                                catch (Exception ex)
                                {
                                    _logger.LogWarning(ex, "Failed to load avatar image from {AvatarUrl}", personalInfo.Avatar);
                                }
                            }

                            // Name and title
                            headerRow.RelativeItem().PaddingLeft(!string.IsNullOrEmpty(personalInfo.Avatar) ? 16 : 0).Column(nameColumn =>
                            {
                                nameColumn.Item().Text(personalInfo.FullName ?? "")
                                    .FontSize(22)
                                    .Bold()
                                    .FontColor(ParseColorToQuestColor(accentColor));

                                if (!string.IsNullOrEmpty(personalInfo.JobTitle))
                                {
                                    nameColumn.Item().PaddingTop(4).Text(personalInfo.JobTitle)
                                        .FontSize(14)
                                        .FontColor(Colors.Grey.Medium);
                                }
                            });
                        });
                    }
                });

                // Body with sidebar layout (for classic/modern) or single column (for minimal)
                if (useSidebar)
                {
                    // Two-column layout: sidebar + main content
                    column.Item().Row(bodyRow =>
                    {
                        // Sidebar (left column) - Personal Info, Skills, Certificates
                        bodyRow.AutoItem().Width(220).PaddingRight(16).BorderRight(1).BorderColor(Colors.Grey.Lighten2).Column(sidebar =>
                        {
                            // Personal Information
                            if (document.Content?.PersonalInfo != null)
                            {
                                var personalInfo = document.Content.PersonalInfo;
                                sidebar.Item().PaddingBottom(16).Column(personalSection =>
                                {
                                    personalSection.Item().PaddingBottom(6).Text("THÔNG TIN CÁ NHÂN")
                                        .FontSize(11)
                                        .Bold()
                                        .FontColor(ParseColorToQuestColor(accentColor));

                                    if (!string.IsNullOrEmpty(personalInfo.Email))
                                    {
                                        personalSection.Item().PaddingBottom(4).Text($"📧 {personalInfo.Email}")
                                            .FontSize(9);
                                    }
                                    if (!string.IsNullOrEmpty(personalInfo.Phone))
                                    {
                                        personalSection.Item().PaddingBottom(4).Text($"📱 {personalInfo.Phone}")
                                            .FontSize(9);
                                    }
                                    if (!string.IsNullOrEmpty(personalInfo.Address))
                                    {
                                        personalSection.Item().PaddingBottom(4).Text($"📍 {personalInfo.Address}")
                                            .FontSize(9);
                                    }
                                    if (!string.IsNullOrEmpty(personalInfo.Website))
                                    {
                                        personalSection.Item().PaddingBottom(4).Text($"🌐 {personalInfo.Website}")
                                            .FontSize(9);
                                    }
                                });
                            }

                            // Skills
                            if (document.Content?.Skills?.Any() == true)
                            {
                                sidebar.Item().PaddingBottom(16).Column(skillsSection =>
                                {
                                    skillsSection.Item().PaddingBottom(6).Text("KỸ NĂNG")
                                        .FontSize(11)
                                        .Bold()
                                        .FontColor(ParseColorToQuestColor(accentColor));

                                    foreach (var skill in document.Content.Skills)
                                    {
                                        if (string.IsNullOrEmpty(skill.Name)) continue;
                                        
                                        skillsSection.Item().PaddingBottom(8).Column(skillItem =>
                                        {
                                            skillItem.Item().Row(skillRow =>
                                            {
                                                skillRow.RelativeItem().Text(skill.Name)
                                                    .FontSize(9)
                                                    .Bold();
                                                if (!string.IsNullOrEmpty(skill.Level))
                                                {
                                                    skillRow.AutoItem().Text(skill.Level)
                                                        .FontSize(8)
                                                        .FontColor(Colors.Grey.Medium);
                                                }
                                            });
                                            
                                            // Skill meter
                                            var levelWidth = GetSkillLevelWidth(skill.Level);
                                            skillItem.Item().Height(6).Row(meterRow =>
                                            {
                                                // Filled portion
                                                meterRow.AutoItem().Width(levelWidth).Height(6).Background(ParseColorToQuestColor(accentColor));
                                                // Empty portion
                                                meterRow.RelativeItem().Height(6).Background(Colors.Grey.Lighten3);
                                            });
                                            
                                            if (!string.IsNullOrEmpty(skill.Category))
                                            {
                                                skillItem.Item().PaddingTop(2).Text(skill.Category)
                                                    .FontSize(8)
                                                    .FontColor(Colors.Grey.Medium);
                                            }
                                        });
                                    }
                                });
                            }

                            // Certificates
                            if (document.Content?.Certifications?.Any() == true)
                            {
                                sidebar.Item().PaddingBottom(16).Column(certsSection =>
                                {
                                    certsSection.Item().PaddingBottom(6).Text("CHỨNG CHỈ")
                                        .FontSize(11)
                                        .Bold()
                                        .FontColor(ParseColorToQuestColor(accentColor));

                                    foreach (var cert in document.Content.Certifications)
                                    {
                                        if (string.IsNullOrEmpty(cert.Name)) continue;
                                        
                                        certsSection.Item().PaddingBottom(6).Column(certItem =>
                                        {
                                            certItem.Item().Text(cert.Name)
                                                .FontSize(9)
                                                .Bold();
                                            if (!string.IsNullOrEmpty(cert.Issuer))
                                            {
                                                certItem.Item().Text(cert.Issuer)
                                                    .FontSize(8)
                                                    .FontColor(Colors.Grey.Medium);
                                            }
                                            if (cert.IssueDate != default)
                                            {
                                                certItem.Item().Text(cert.IssueDate.ToString("yyyy-MM-dd"))
                                                    .FontSize(8)
                                                    .FontColor(Colors.Grey.Medium);
                                            }
                                        });
                                    }
                                });
                            }
                        });

                        // Main content (right column) - Objective, Experience, Education, Awards
                        bodyRow.RelativeItem().Column(mainContent =>
                        {
                            // Objective/Summary
                            if (document.Content?.Summary?.ProfessionalSummary != null)
                            {
                                mainContent.Item().PaddingBottom(16).Column(summary =>
                                {
                                    summary.Item().PaddingBottom(6).Text("MỤC TIÊU NGHỀ NGHIỆP")
                                        .FontSize(11)
                                        .Bold()
                                        .FontColor(ParseColorToQuestColor(accentColor));

                                    summary.Item().Text(document.Content.Summary.ProfessionalSummary)
                                        .FontSize(9)
                                        .LineHeight(1.4f);
                                });
                            }

                            // Experience
                            if (document.Content?.Experiences?.Any() == true)
                            {
                                mainContent.Item().PaddingBottom(16).Column(experience =>
                                {
                                    experience.Item().PaddingBottom(6).Text("KINH NGHIỆM")
                                        .FontSize(11)
                                        .Bold()
                                        .FontColor(ParseColorToQuestColor(accentColor));

                                    foreach (var exp in document.Content.Experiences)
                                    {
                                        if (string.IsNullOrEmpty(exp.Position) && string.IsNullOrEmpty(exp.Company)) continue;
                                        
                                        experience.Item().PaddingBottom(10).Column(expItem =>
                                        {
                                            expItem.Item().Row(row =>
                                            {
                                                row.RelativeItem().Text(exp.Position ?? "")
                                                    .Bold()
                                                    .FontSize(10);
                                                if (exp.StartDate != default)
                                                {
                                                    var dateStr = $"{exp.StartDate:yyyy-MM-dd} - {(exp.IsCurrent ? "Hiện tại" : exp.EndDate?.ToString("yyyy-MM-dd") ?? "")}";
                                                    row.AutoItem().Text(dateStr)
                                                        .FontSize(8)
                                                        .FontColor(Colors.Grey.Medium);
                                                }
                                            });

                                            if (!string.IsNullOrEmpty(exp.Company))
                                            {
                                                expItem.Item().Text(exp.Company)
                                                    .FontSize(9)
                                                    .FontColor(Colors.Grey.Medium);
                                            }

                                            if (!string.IsNullOrEmpty(exp.Description))
                                            {
                                                expItem.Item().PaddingTop(4).Text(exp.Description)
                                                    .FontSize(9)
                                                    .LineHeight(1.4f);
                                            }
                                        });
                                    }
                                });
                            }

                            // Education
                            if (document.Content?.Educations?.Any() == true)
                            {
                                mainContent.Item().PaddingBottom(16).Column(education =>
                                {
                                    education.Item().PaddingBottom(6).Text("HỌC VẤN")
                                        .FontSize(11)
                                        .Bold()
                                        .FontColor(ParseColorToQuestColor(accentColor));

                                    foreach (var edu in document.Content.Educations)
                                    {
                                        if (string.IsNullOrEmpty(edu.Institution) && string.IsNullOrEmpty(edu.Degree)) continue;
                                        
                                        education.Item().PaddingBottom(8).Column(eduItem =>
                                        {
                                            if (!string.IsNullOrEmpty(edu.Institution))
                                            {
                                                eduItem.Item().Text(edu.Institution)
                                                    .Bold()
                                                    .FontSize(10);
                                            }
                                            if (!string.IsNullOrEmpty(edu.Degree))
                                            {
                                                eduItem.Item().Text(edu.Degree)
                                                    .FontSize(9)
                                                    .FontColor(Colors.Grey.Medium);
                                            }
                                            if (edu.StartDate != default)
                                            {
                                                var dateStr = $"{edu.StartDate:yyyy-MM-dd} - {edu.EndDate?.ToString("yyyy-MM-dd") ?? ""}";
                                                eduItem.Item().Text(dateStr)
                                                    .FontSize(8)
                                                    .FontColor(Colors.Grey.Medium);
                                            }
                                            if (!string.IsNullOrEmpty(edu.Description))
                                            {
                                                eduItem.Item().PaddingTop(4).Text(edu.Description)
                                                    .FontSize(9)
                                                    .LineHeight(1.4f);
                                            }
                                        });
                                    }
                                });
                            }

                            // Awards (from Projects)
                            if (document.Content?.Projects?.Any() == true)
                            {
                                mainContent.Item().PaddingBottom(16).Column(awards =>
                                {
                                    awards.Item().PaddingBottom(6).Text("GIẢI THƯỞNG")
                                        .FontSize(11)
                                        .Bold()
                                        .FontColor(ParseColorToQuestColor(accentColor));

                                    foreach (var project in document.Content.Projects)
                                    {
                                        if (string.IsNullOrEmpty(project.Name)) continue;
                                        
                                        awards.Item().PaddingBottom(6).Column(awardItem =>
                                        {
                                            awardItem.Item().Text(project.Name)
                                                .Bold()
                                                .FontSize(10);
                                            if (!string.IsNullOrEmpty(project.Technologies))
                                            {
                                                awardItem.Item().Text(project.Technologies)
                                                    .FontSize(9)
                                                    .FontColor(Colors.Grey.Medium);
                                            }
                                            if (project.StartDate.HasValue)
                                            {
                                                awardItem.Item().Text(project.StartDate.Value.ToString("yyyy-MM-dd"))
                                                    .FontSize(8)
                                                    .FontColor(Colors.Grey.Medium);
                                            }
                                            if (!string.IsNullOrEmpty(project.Description))
                                            {
                                                awardItem.Item().PaddingTop(2).Text(project.Description)
                                                    .FontSize(9)
                                                    .LineHeight(1.4f);
                                            }
                                        });
                                    }
                                });
                            }
                        });
                    });
                }
                else
                {
                    // Single column layout for minimal template
                    RenderMinimalLayout(column, document, accentColor);
                }
            });
        }

        private void RenderMinimalLayout(ColumnDescriptor column, CvDocumentDto document, string accentColor)
        {
            // Single column layout - similar to current implementation but with better formatting
            if (document.Content?.Summary?.ProfessionalSummary != null)
            {
                column.Item().PaddingBottom(15).Column(summary =>
                {
                    summary.Item().PaddingBottom(6).Text("MỤC TIÊU NGHỀ NGHIỆP")
                        .FontSize(11)
                        .Bold()
                        .FontColor(ParseColorToQuestColor(accentColor));

                    summary.Item().Text(document.Content.Summary.ProfessionalSummary)
                        .FontSize(9)
                        .LineHeight(1.4f);
                });
            }

            // Experience, Education, Skills, etc. in single column
            // (Similar structure but without sidebar)
        }

        private string ParseColor(string colorHex)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(colorHex))
                    return "#1c5484"; // Default blue

                // Ensure hex string has # prefix
                colorHex = colorHex.Trim();
                if (!colorHex.StartsWith("#"))
                    colorHex = "#" + colorHex;
                
                // Validate hex format
                if (colorHex.Length == 7 && System.Text.RegularExpressions.Regex.IsMatch(colorHex, "^#[0-9A-Fa-f]{6}$"))
                {
                    return colorHex;
                }
            }
            catch
            {
                // Fallback to default
            }
            return "#1c5484"; // Default blue
        }

        private QuestPDF.Infrastructure.Color ParseColorToQuestColor(string colorHex)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(colorHex))
                    return Colors.Blue.Medium;

                // Ensure hex string has # prefix
                colorHex = colorHex.Trim();
                if (!colorHex.StartsWith("#"))
                    colorHex = "#" + colorHex;
                
                // Map hex colors to QuestPDF predefined Colors
                // QuestPDF doesn't support custom Color creation from hex, so we map to closest predefined colors
                colorHex = colorHex.ToUpper();
                return colorHex switch
                {
                    "#1C5484" or "#1c5484" => Colors.Blue.Medium,
                    "#007BFF" or "#007bff" or "#0066CC" => Colors.Blue.Darken1,
                    "#0056B3" => Colors.Blue.Darken2,
                    "#28A745" or "#28a745" or "#20C997" => Colors.Green.Medium,
                    "#DC3545" or "#dc3545" => Colors.Red.Medium,
                    "#FFC107" or "#ffc107" => Colors.Orange.Medium,
                    "#6C757D" or "#6c757d" or "#495057" => Colors.Grey.Medium,
                    "#17A2B8" => Colors.Cyan.Medium,
                    "#6F42C1" => Colors.Purple.Medium,
                    "#E83E8C" => Colors.Pink.Medium,
                    "#000000" or "#000" => Colors.Black,
                    "#FFFFFF" or "#FFF" => Colors.White,
                    _ => Colors.Blue.Medium // Default fallback for unmapped colors
                };
            }
            catch
            {
                // Fallback to default
            }
            return Colors.Blue.Medium;
        }

        private float GetSkillLevelWidth(string? level)
        {
            if (string.IsNullOrEmpty(level)) return 45f;
            
            var levelLower = level.ToLower();
            return levelLower switch
            {
                "bắt đầu" or "beginner" => 30f,
                "trung cấp" or "intermediate" => 55f,
                "thành thạo" or "proficient" => 80f,
                "chuyên gia" or "expert" or "advanced" => 95f,
                _ => 45f
            };
        }

        private void RenderDefaultTemplate(IContainer container, CvDocumentDto document)
        {
            // Fallback to QuestPDF template if no specific template is defined
            RenderQuestPdfTemplate(container, document);
        }

        private string GenerateHtmlFromDocument(CvDocumentDto document)
        {
            var html = $@"
<!DOCTYPE html>
<html lang=""{document.Locale}"">
<head>
    <meta charset=""UTF-8"">
    <meta name=""viewport"" content=""width=device-width, initial-scale=1.0"">
    <title>{document.Title ?? "CV"}</title>
    <style>
        body {{ font-family: Arial, sans-serif; margin: 0; padding: 20px; background-color: #f5f5f5; }}
        .cv-container {{ max-width: 800px; margin: 0 auto; background: white; padding: 30px; box-shadow: 0 0 10px rgba(0,0,0,0.1); }}
        .header {{ text-align: center; margin-bottom: 30px; border-bottom: 2px solid #007bff; padding-bottom: 20px; }}
        .name {{ font-size: 28px; font-weight: bold; color: #007bff; margin-bottom: 5px; }}
        .title {{ font-size: 18px; color: #666; margin-bottom: 15px; }}
        .contact {{ font-size: 14px; color: #555; }}
        .section {{ margin-bottom: 25px; }}
        .section-title {{ font-size: 18px; font-weight: bold; color: #007bff; margin-bottom: 15px; border-bottom: 1px solid #eee; padding-bottom: 5px; }}
        .item {{ margin-bottom: 15px; }}
        .item-title {{ font-weight: bold; font-size: 14px; }}
        .item-subtitle {{ color: #666; font-size: 13px; }}
        .item-date {{ color: #999; font-size: 12px; float: right; }}
        .item-description {{ margin-top: 5px; font-size: 13px; line-height: 1.4; }}
        .skills {{ display: flex; flex-wrap: wrap; gap: 10px; }}
        .skill {{ background: #f0f0f0; padding: 5px 10px; border-radius: 15px; font-size: 12px; }}
        ul {{ margin: 5px 0; padding-left: 20px; }}
        li {{ margin-bottom: 3px; font-size: 13px; }}
    </style>
</head>
<body>
    <div class=""cv-container"">
        <div class=""header"">
            <div style=""display: flex; align-items: center; gap: 20px; margin-bottom: 15px;"">
                {(document.Content?.PersonalInfo?.Avatar != null ? $@"
                <img src=""{document.Content.PersonalInfo.Avatar}"" alt=""Avatar"" style=""width: 80px; height: 80px; border-radius: 8px; object-fit: cover; border: 3px solid #007bff;"" />" : "")}
                <div>
                    <div class=""name"">{document.Content?.PersonalInfo?.FullName ?? ""}</div>
                    <div class=""title"">{document.Content?.PersonalInfo?.JobTitle ?? ""}</div>
                </div>
            </div>
            <div class=""contact"">
                📧 {document.Content?.PersonalInfo?.Email ?? ""} | 
                📱 {document.Content?.PersonalInfo?.Phone ?? ""} | 
                📍 {document.Content?.PersonalInfo?.Address ?? ""}
            </div>
        </div>

        {(document.Content?.Summary?.ProfessionalSummary != null ? $@"
        <div class=""section"">
            <div class=""section-title"">Professional Summary</div>
            <div class=""item-description"">{document.Content.Summary.ProfessionalSummary}</div>
        </div>" : "")}

        {(document.Content?.Experiences?.Any() == true ? $@"
        <div class=""section"">
            <div class=""section-title"">Professional Experience</div>
            {string.Join("", document.Content.Experiences.Select(exp => $@"
            <div class=""item"">
                <div class=""item-title"">{exp.Position} <span class=""item-date"">{exp.StartDate:MMM yyyy} - {(exp.IsCurrent ? "Present" : exp.EndDate?.ToString("MMM yyyy"))}</span></div>
                <div class=""item-subtitle"">{exp.Company} - {exp.Location}</div>
                <div class=""item-description"">{exp.Description}</div>
                {(exp.Achievements?.Any() == true ? $@"
                <ul>
                    {string.Join("", exp.Achievements.Select(a => $"<li>{a}</li>"))}
                </ul>" : "")}
            </div>"))}
        </div>" : "")}

        {(document.Content?.Educations?.Any() == true ? $@"
        <div class=""section"">
            <div class=""section-title"">Education</div>
            {string.Join("", document.Content.Educations.Select(edu => $@"
            <div class=""item"">
                <div class=""item-title"">{edu.Degree} <span class=""item-date"">{edu.StartDate:MMM yyyy} - {edu.EndDate?.ToString("MMM yyyy")}</span></div>
                <div class=""item-subtitle"">{edu.Institution} - {edu.FieldOfStudy}</div>
                {(edu.Gpa.HasValue ? $"<div class=\"item-description\">GPA: {edu.Gpa:F2}</div>" : "")}
            </div>"))}
        </div>" : "")}

        {(document.Content?.Skills?.Any() == true ? $@"
        <div class=""section"">
            <div class=""section-title"">Skills</div>
            <div class=""skills"">
                {string.Join("", document.Content.Skills.Select(skill => $"<span class=\"skill\">{skill.Name}</span>"))}
            </div>
        </div>" : "")}
    </div>
</body>
</html>";

            return html;
        }

        private async Task<byte[]?> DownloadImageAsync(string imageUrl)
        {
            if (string.IsNullOrWhiteSpace(imageUrl))
                return null;

            try
            {
                using var httpClient = _httpClientFactory.CreateClient();
                httpClient.Timeout = TimeSpan.FromSeconds(10);
                var response = await httpClient.GetAsync(imageUrl);
                if (response.IsSuccessStatusCode)
                {
                    return await response.Content.ReadAsByteArrayAsync();
                }
                _logger.LogWarning("Failed to download image from {Url}: {StatusCode}", imageUrl, response.StatusCode);
                return null;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Error downloading image from {Url}", imageUrl);
                return null;
            }
        }
    }
}
