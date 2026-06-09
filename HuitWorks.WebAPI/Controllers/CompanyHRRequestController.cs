using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using HuitWorks.WebAPI.Data;
using HuitWorks.WebAPI.DTOs;
using HuitWorks.WebAPI.Models;
using System.Security.Claims;

namespace HuitWorks.WebAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class CompanyHRRequestController : ControllerBase
    {
        private readonly JobConnectDbContext _context;

        public CompanyHRRequestController(JobConnectDbContext context)
        {
            _context = context;
        }

        private string? GetCurrentUserId()
            => User.FindFirst(ClaimTypes.NameIdentifier)?.Value
               ?? User.FindFirst("sub")?.Value;

        // GET: api/companyHRRequest/test
        [HttpGet("test")]
        public async Task<IActionResult> Test()
        {
            try
            {
                Console.WriteLine("=== TEST ENDPOINT CALLED ===");
                
                // Test database connection
                var canConnect = await _context.Database.CanConnectAsync();
                Console.WriteLine($"Database can connect: {canConnect}");
                
                // Test count records
                var count = await _context.CompanyHRRequests.CountAsync();
                Console.WriteLine($"Current records count: {count}");
                
                // Test DbSet
                Console.WriteLine($"CompanyHRRequests DbSet: {_context.CompanyHRRequests != null}");
                
                // Try to query the table directly
                try
                {
                    var testQuery = await _context.CompanyHRRequests.Take(1).ToListAsync();
                    Console.WriteLine($"Test query successful. Records found: {testQuery.Count}");
                }
                catch (Exception queryEx)
                {
                    Console.WriteLine($"❌ Test query failed: {queryEx.Message}");
                    return StatusCode(500, new { message = $"Database query failed: {queryEx.Message}", stackTrace = queryEx.StackTrace });
                }
                
                return Ok(new 
                { 
                    message = "Test endpoint working",
                    databaseConnected = canConnect,
                    currentRecords = count,
                    dbSetAvailable = _context.CompanyHRRequests != null
                });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ TEST ENDPOINT ERROR: {ex.Message}");
                Console.WriteLine($"Stack trace: {ex.StackTrace}");
                if (ex.InnerException != null)
                {
                    Console.WriteLine($"Inner exception: {ex.InnerException.Message}");
                }
                return StatusCode(500, new { message = $"Test failed: {ex.Message}", stackTrace = ex.StackTrace });
            }
        }

        // GET: api/companyHRRequest
        [HttpGet]
        public async Task<ActionResult<IEnumerable<CompanyHRRequestDto>>> GetAll()
        {
            var list = await _context.CompanyHRRequests
                .Include(r => r.User)
                .Include(r => r.Company)
                .Include(r => r.Responder)
                .Select(r => new CompanyHRRequestDto
                {
                    IdRequest = r.IdRequest,
                    IdUser = r.IdUser,
                    IdCompany = r.IdCompany,
                    Status = r.Status,
                    Message = r.Message,
                    RequestedAt = r.RequestedAt,
                    RespondedAt = r.RespondedAt,
                    RespondedBy = r.RespondedBy,
                    User = r.User != null ? new UserDto
                    {
                        IdUser = r.User.IdUser,
                        UserName = r.User.UserName,
                        Email = r.User.Email,
                        PhoneNumber = r.User.PhoneNumber,
                        AvatarUrl = r.User.AvatarUrl
                    } : null,
                    Company = r.Company != null ? new CompanyDto
                    {
                        IdCompany = r.Company.IdCompany,
                        CompanyName = r.Company.CompanyName,
                        LogoCompany = r.Company.LogoCompany
                    } : null,
                    Responder = r.Responder != null ? new UserDto
                    {
                        IdUser = r.Responder.IdUser,
                        UserName = r.Responder.UserName,
                        Email = r.Responder.Email
                    } : null
                })
                .ToListAsync();

            return Ok(list);
        }

        // GET: api/companyHRRequest/{id}
        [HttpGet("{id}")]
        public async Task<ActionResult<CompanyHRRequestDto>> GetById(string id)
        {
            var request = await _context.CompanyHRRequests
                .Include(r => r.User)
                .Include(r => r.Company)
                .Include(r => r.Responder)
                .Where(r => r.IdRequest == id)
                .Select(r => new CompanyHRRequestDto
                {
                    IdRequest = r.IdRequest,
                    IdUser = r.IdUser,
                    IdCompany = r.IdCompany,
                    Status = r.Status,
                    Message = r.Message,
                    RequestedAt = r.RequestedAt,
                    RespondedAt = r.RespondedAt,
                    RespondedBy = r.RespondedBy,
                    User = r.User != null ? new UserDto
                    {
                        IdUser = r.User.IdUser,
                        UserName = r.User.UserName,
                        Email = r.User.Email,
                        PhoneNumber = r.User.PhoneNumber,
                        AvatarUrl = r.User.AvatarUrl
                    } : null,
                    Company = r.Company != null ? new CompanyDto
                    {
                        IdCompany = r.Company.IdCompany,
                        CompanyName = r.Company.CompanyName,
                        LogoCompany = r.Company.LogoCompany
                    } : null,
                    Responder = r.Responder != null ? new UserDto
                    {
                        IdUser = r.Responder.IdUser,
                        UserName = r.Responder.UserName,
                        Email = r.Responder.Email
                    } : null
                })
                .FirstOrDefaultAsync();

            if (request == null)
                return NotFound(new { message = "Không tìm thấy yêu cầu." });

            return Ok(request);
        }

        // GET: api/companyHRRequest/company/{companyId}
        [HttpGet("company/{companyId}")]
        public async Task<ActionResult<IEnumerable<CompanyHRRequestDto>>> GetByCompany(string companyId)
        {
            var list = await _context.CompanyHRRequests
                .Where(r => r.IdCompany == companyId)
                .Include(r => r.User)
                .Include(r => r.Company)
                .Include(r => r.Responder)
                .Select(r => new CompanyHRRequestDto
                {
                    IdRequest = r.IdRequest,
                    IdUser = r.IdUser,
                    IdCompany = r.IdCompany,
                    Status = r.Status,
                    Message = r.Message,
                    RequestedAt = r.RequestedAt,
                    RespondedAt = r.RespondedAt,
                    RespondedBy = r.RespondedBy,
                    User = r.User != null ? new UserDto
                    {
                        IdUser = r.User.IdUser,
                        UserName = r.User.UserName,
                        Email = r.User.Email,
                        PhoneNumber = r.User.PhoneNumber,
                        AvatarUrl = r.User.AvatarUrl
                    } : null,
                    Company = r.Company != null ? new CompanyDto
                    {
                        IdCompany = r.Company.IdCompany,
                        CompanyName = r.Company.CompanyName,
                        LogoCompany = r.Company.LogoCompany
                    } : null,
                    Responder = r.Responder != null ? new UserDto
                    {
                        IdUser = r.Responder.IdUser,
                        UserName = r.Responder.UserName,
                        Email = r.Responder.Email
                    } : null
                })
                .OrderByDescending(r => r.RequestedAt)
                .ToListAsync();

            return Ok(list);
        }

        // GET: api/companyHRRequest/user/{userId}
        [HttpGet("user/{userId}")]
        public async Task<ActionResult<IEnumerable<CompanyHRRequestDto>>> GetByUser(string userId)
        {
            var list = await _context.CompanyHRRequests
                .Where(r => r.IdUser == userId)
                .Include(r => r.User)
                .Include(r => r.Company)
                .Include(r => r.Responder)
                .Select(r => new CompanyHRRequestDto
                {
                    IdRequest = r.IdRequest,
                    IdUser = r.IdUser,
                    IdCompany = r.IdCompany,
                    Status = r.Status,
                    Message = r.Message,
                    RequestedAt = r.RequestedAt,
                    RespondedAt = r.RespondedAt,
                    RespondedBy = r.RespondedBy,
                    User = r.User != null ? new UserDto
                    {
                        IdUser = r.User.IdUser,
                        UserName = r.User.UserName,
                        Email = r.User.Email,
                        PhoneNumber = r.User.PhoneNumber,
                        AvatarUrl = r.User.AvatarUrl
                    } : null,
                    Company = r.Company != null ? new CompanyDto
                    {
                        IdCompany = r.Company.IdCompany,
                        CompanyName = r.Company.CompanyName,
                        LogoCompany = r.Company.LogoCompany
                    } : null,
                    Responder = r.Responder != null ? new UserDto
                    {
                        IdUser = r.Responder.IdUser,
                        UserName = r.Responder.UserName,
                        Email = r.Responder.Email
                    } : null
                })
                .OrderByDescending(r => r.RequestedAt)
                .ToListAsync();

            return Ok(list);
        }

        // POST: api/companyHRRequest
        [HttpPost]
        public async Task<ActionResult<CompanyHRRequestDto>> Create([FromBody] CreateCompanyHRRequestDto dto)
        {
            try
            {
                Console.WriteLine("=== POST CompanyHRRequest - Start ===");
                Console.WriteLine($"Received DTO: IdUser={dto?.IdUser}, IdCompany={dto?.IdCompany}, Message={dto?.Message}");
                Console.WriteLine($"ModelState.IsValid: {ModelState.IsValid}");

                if (!ModelState.IsValid)
                {
                    Console.WriteLine("❌ ModelState is invalid");
                    foreach (var error in ModelState)
                    {
                        Console.WriteLine($"  {error.Key}: {string.Join(", ", error.Value.Errors.Select(e => e.ErrorMessage))}");
                    }
                    return BadRequest(ModelState);
                }

                if (dto == null)
                {
                    Console.WriteLine("❌ DTO is null");
                    return BadRequest(new { message = "Dữ liệu không hợp lệ." });
                }

                // Kiểm tra user tồn tại
                var userExists = await _context.Users.AnyAsync(u => u.IdUser == dto.IdUser);
                Console.WriteLine($"User exists check: {userExists} (IdUser: {dto.IdUser})");
                
                if (!userExists)
                {
                    Console.WriteLine($"❌ User không tồn tại: {dto.IdUser}");
                    return BadRequest(new { message = "Người dùng không tồn tại." });
                }

                // Kiểm tra company tồn tại
                var companyExists = await _context.Companies.AnyAsync(c => c.IdCompany == dto.IdCompany);
                Console.WriteLine($"Company exists check: {companyExists} (IdCompany: {dto.IdCompany})");
                
                if (!companyExists)
                {
                    Console.WriteLine($"❌ Company không tồn tại: {dto.IdCompany}");
                    return BadRequest(new { message = "Công ty không tồn tại." });
                }

                // Kiểm tra đã có request chưa
                var existingRequest = await _context.CompanyHRRequests
                    .FirstOrDefaultAsync(r => r.IdUser == dto.IdUser && r.IdCompany == dto.IdCompany && r.Status == "Pending");

                if (existingRequest != null)
                {
                    Console.WriteLine($"⚠️ Đã có request pending: {existingRequest.IdRequest}");
                    return Conflict(new { message = "Bạn đã gửi yêu cầu cho công ty này rồi." });
                }

                // Kiểm tra đã là HR của công ty chưa
                var existingHR = await _context.RecruiterInfo
                    .FirstOrDefaultAsync(r => r.IdUser == dto.IdUser && r.IdCompany == dto.IdCompany && r.Status == "Approved");

                if (existingHR != null)
                {
                    Console.WriteLine($"⚠️ Đã là HR của công ty này");
                    return Conflict(new { message = "Bạn đã là HR của công ty này rồi." });
                }

                var entity = new CompanyHRRequest
                {
                    IdRequest = Guid.NewGuid().ToString(),
                    IdUser = dto.IdUser,
                    IdCompany = dto.IdCompany,
                    Status = "Pending",
                    Message = dto.Message,
                    RequestedAt = DateTime.Now
                };

                Console.WriteLine($"Creating entity: IdRequest={entity.IdRequest}, IdUser={entity.IdUser}, IdCompany={entity.IdCompany}");

                // Check entity state before adding
                Console.WriteLine($"Entity state before Add: {_context.Entry(entity).State}");
                
                _context.CompanyHRRequests.Add(entity);
                Console.WriteLine("Entity added to context");
                
                // Check entity state after adding
                Console.WriteLine($"Entity state after Add: {_context.Entry(entity).State}");
                
                // Check if entity is tracked
                var tracked = _context.Entry(entity);
                Console.WriteLine($"Entity is tracked: {tracked != null}, State: {tracked.State}");

                Console.WriteLine("Calling SaveChangesAsync...");
                int saveResult = 0;
                try
                {
                    saveResult = await _context.SaveChangesAsync();
                    Console.WriteLine($"✅ SaveChangesAsync completed successfully. Result: {saveResult} rows affected");
                }
                catch (Exception saveEx)
                {
                    Console.WriteLine($"❌ EXCEPTION in SaveChangesAsync: {saveEx.Message}");
                    Console.WriteLine($"Stack trace: {saveEx.StackTrace}");
                    if (saveEx.InnerException != null)
                    {
                        Console.WriteLine($"Inner exception: {saveEx.InnerException.Message}");
                    }
                    throw; // Re-throw to be caught by outer catch
                }

                if (saveResult == 0)
                {
                    Console.WriteLine("⚠️ Warning: SaveChangesAsync returned 0 rows affected - entity may not be saved");
                }

                // Verify the entity was saved by querying database directly
                Console.WriteLine($"Verifying entity was saved... IdRequest: {entity.IdRequest}");
                var verifyEntity = await _context.CompanyHRRequests
                    .AsNoTracking()
                    .FirstOrDefaultAsync(r => r.IdRequest == entity.IdRequest);
                
                if (verifyEntity == null)
                {
                    Console.WriteLine($"❌ ERROR: Entity not found in database after SaveChanges!");
                    Console.WriteLine($"Trying to find by IdUser and IdCompany...");
                    var alternative = await _context.CompanyHRRequests
                        .AsNoTracking()
                        .FirstOrDefaultAsync(r => r.IdUser == entity.IdUser && r.IdCompany == entity.IdCompany);
                    
                    if (alternative != null)
                    {
                        Console.WriteLine($"Found alternative entity with IdRequest: {alternative.IdRequest}");
                        entity.IdRequest = alternative.IdRequest;
                    }
                    else
                    {
                        return StatusCode(500, new { message = "Không thể lưu yêu cầu vào database. Entity not found after SaveChanges." });
                    }
                }
                else
                {
                    Console.WriteLine($"✅ Entity verified in database. IdRequest: {verifyEntity.IdRequest}");
                }

                Console.WriteLine($"✅ Entity saved successfully. IdRequest: {entity.IdRequest}");

                var result = await _context.CompanyHRRequests
                    .Include(r => r.User)
                    .Include(r => r.Company)
                    .Where(r => r.IdRequest == entity.IdRequest)
                    .Select(r => new CompanyHRRequestDto
                    {
                        IdRequest = r.IdRequest,
                        IdUser = r.IdUser,
                        IdCompany = r.IdCompany,
                        Status = r.Status,
                        Message = r.Message,
                        RequestedAt = r.RequestedAt,
                        User = r.User != null ? new UserDto
                        {
                            IdUser = r.User.IdUser,
                            UserName = r.User.UserName,
                            Email = r.User.Email
                        } : null,
                        Company = r.Company != null ? new CompanyDto
                        {
                            IdCompany = r.Company.IdCompany,
                            CompanyName = r.Company.CompanyName
                        } : null
                    })
                    .FirstOrDefaultAsync();

                Console.WriteLine($"=== POST CompanyHRRequest - Success ===");
                return CreatedAtAction(nameof(GetById), new { id = result.IdRequest }, result);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ EXCEPTION in Create CompanyHRRequest: {ex.Message}");
                Console.WriteLine($"Stack trace: {ex.StackTrace}");
                if (ex.InnerException != null)
                {
                    Console.WriteLine($"Inner exception: {ex.InnerException.Message}");
                }
                return StatusCode(500, new { message = $"Lỗi khi tạo yêu cầu: {ex.Message}" });
            }
        }

        // PUT: api/companyHRRequest/{id}/approve
        [HttpPut("{id}/approve")]
        public async Task<IActionResult> Approve(string id, [FromBody] UpdateCompanyHRRequestDto? dto = null)
        {
            // Ignore ModelState validation for optional DTO when Status is not provided
            // Status will be set automatically to "Approved" in this method
            if (dto != null && !string.IsNullOrEmpty(dto.Status) && !ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }
            
            var userId = GetCurrentUserId();
            if (string.IsNullOrEmpty(userId))
                return Unauthorized(new { message = "Chưa đăng nhập." });

            var request = await _context.CompanyHRRequests
                .Include(r => r.Company)
                .FirstOrDefaultAsync(r => r.IdRequest == id);

            if (request == null)
                return NotFound(new { message = "Không tìm thấy yêu cầu." });

            // Kiểm tra quyền: chỉ owner hoặc HR đã approved của công ty mới được approve
            var companyOwner = await _context.RecruiterInfo
                .FirstOrDefaultAsync(r => r.IdCompany == request.IdCompany && r.IsOwner && r.Status == "Approved");

            if (companyOwner == null || companyOwner.IdUser != userId)
            {
                // Kiểm tra xem có phải là HR approved của công ty không
                var hrCheck = await _context.RecruiterInfo
                    .FirstOrDefaultAsync(r => r.IdUser == userId && r.IdCompany == request.IdCompany && r.Status == "Approved" && r.IsOwner);

                if (hrCheck == null)
                    return Forbid("Chỉ chủ công ty mới được phê duyệt yêu cầu.");
            }

            if (request.Status != "Pending")
                return BadRequest(new { message = "Yêu cầu đã được xử lý rồi." });

            // Cập nhật request
            request.Status = "Approved";
            request.RespondedAt = DateTime.Now;
            request.RespondedBy = userId;
            if (dto?.Message != null)
                request.Message = dto.Message;

            // Tạo hoặc cập nhật RecruiterInfo
            var recruiterInfo = await _context.RecruiterInfo.FindAsync(request.IdUser);
            if (recruiterInfo == null)
            {
                recruiterInfo = new RecruiterInfo
                {
                    IdUser = request.IdUser,
                    IdCompany = request.IdCompany,
                    Title = "HR",
                    Status = "Approved",
                    IsOwner = false
                };
                _context.RecruiterInfo.Add(recruiterInfo);
            }
            else
            {
                recruiterInfo.IdCompany = request.IdCompany;
                recruiterInfo.Status = "Approved";
                _context.RecruiterInfo.Update(recruiterInfo);
            }

            // Tạo notification cho HR khi được phê duyệt
            var company = await _context.Companies.FindAsync(request.IdCompany);
            var notification = new Notification
            {
                IdNotification = Guid.NewGuid().ToString(),
                IdUser = request.IdUser,
                Title = $"Yêu cầu HR đã được phê duyệt",
                Type = "Cập nhật ứng tuyển",
                DateTime = DateTime.Now,
                Status = "Đã gửi",
                IsRead = 0,
                ActionUrl = "/Company/Index"
            };
            
            var message = !string.IsNullOrEmpty(company?.CompanyName) 
                ? $"Yêu cầu tham gia công ty {company.CompanyName} đã được phê duyệt."
                : "Yêu cầu tham gia công ty đã được phê duyệt.";
            notification.Title = message;

            _context.Notifications.Add(notification);
            await _context.SaveChangesAsync();

            return Ok(new { message = "Đã phê duyệt yêu cầu thành công." });
        }

        // PUT: api/companyHRRequest/{id}/reject
        [HttpPut("{id}/reject")]
        public async Task<IActionResult> Reject(string id, [FromBody] UpdateCompanyHRRequestDto? dto = null)
        {
            // Ignore ModelState validation for optional DTO when Status is not provided
            // Status will be set automatically to "Rejected" in this method
            if (dto != null && !string.IsNullOrEmpty(dto.Status) && !ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }
            
            var userId = GetCurrentUserId();
            if (string.IsNullOrEmpty(userId))
                return Unauthorized(new { message = "Chưa đăng nhập." });

            var request = await _context.CompanyHRRequests
                .FirstOrDefaultAsync(r => r.IdRequest == id);

            if (request == null)
                return NotFound(new { message = "Không tìm thấy yêu cầu." });

            // Kiểm tra quyền: chỉ owner mới được reject
            var companyOwner = await _context.RecruiterInfo
                .FirstOrDefaultAsync(r => r.IdCompany == request.IdCompany && r.IsOwner && r.Status == "Approved");

            if (companyOwner == null || companyOwner.IdUser != userId)
                return Forbid("Chỉ chủ công ty mới được từ chối yêu cầu.");

            if (request.Status != "Pending")
                return BadRequest(new { message = "Yêu cầu đã được xử lý rồi." });

            // Cập nhật request
            request.Status = "Rejected";
            request.RespondedAt = DateTime.Now;
            request.RespondedBy = userId;
            if (dto?.Message != null)
                request.Message = dto.Message;

            _context.CompanyHRRequests.Update(request);

            // Tạo notification cho HR khi bị từ chối
            var company = await _context.Companies.FindAsync(request.IdCompany);
            var notification = new Notification
            {
                IdNotification = Guid.NewGuid().ToString(),
                IdUser = request.IdUser,
                Title = $"Yêu cầu HR đã bị từ chối",
                Type = "Cập nhật ứng tuyển",
                DateTime = DateTime.Now,
                Status = "Đã gửi",
                IsRead = 0,
                ActionUrl = "/Company/Index"
            };
            
            var message = !string.IsNullOrEmpty(company?.CompanyName) 
                ? $"Yêu cầu tham gia công ty {company.CompanyName} đã bị từ chối."
                : "Yêu cầu tham gia công ty đã bị từ chối.";
            if (!string.IsNullOrEmpty(dto?.Message))
            {
                message += $" Lý do: {dto.Message}";
            }
            notification.Title = message;

            _context.Notifications.Add(notification);
            await _context.SaveChangesAsync();

            return Ok(new { message = "Đã từ chối yêu cầu." });
        }

        // DELETE: api/companyHRRequest/{id}
        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(string id)
        {
            var request = await _context.CompanyHRRequests.FindAsync(id);
            if (request == null)
                return NotFound(new { message = "Không tìm thấy yêu cầu." });

            _context.CompanyHRRequests.Remove(request);
            await _context.SaveChangesAsync();

            return NoContent();
        }
    }
}

