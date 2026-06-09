using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using HuitWorks.WebAPI.Data;
using HuitWorks.WebAPI.Models;
using HuitWorks.WebAPI.DTOs;
using System.Linq;

namespace HuitWorks.WebAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class UserController : ControllerBase
    {
        private readonly JobConnectDbContext _context;

        public UserController(JobConnectDbContext context)
        {
            _context = context;
        }

        // GET: api/user
        [HttpGet]
        public async Task<ActionResult<IEnumerable<UserDto>>> GetUsers()
        {
            var users = await _context.Users
                .Include(u => u.Role)
                .Select(u => new UserDto
                {
                    IdUser = u.IdUser,
                    UserName = u.UserName,
                    Email = u.Email,
                    PhoneNumber = u.PhoneNumber,
                    IdRole = u.IdRole,
                    AccountStatus = u.AccountStatus,
                    AvatarUrl = u.AvatarUrl,
                    SocialLogin = u.SocialLogin,
                    CreatedAt = u.CreatedAt,
                    UpdatedAt = u.UpdatedAt,
                    Gender = u.Gender,
                    Address = u.Address,
                    Role = u.Role != null
                        ? new Role
                        {
                            IdRole = u.Role.IdRole,
                            RoleName = u.Role.RoleName,
                            Description = u.Role.Description
                        }
                        : new Role
                        {
                            IdRole = "",
                            RoleName = "",
                            Description = ""
                        }
                })
                .ToListAsync();

            return Ok(users);
        }

        // GET: api/user/{id}
        [HttpGet("{id}")]
        public async Task<ActionResult<UserDto>> GetUser(string id)
        {
            var user = await _context.Users
                .Include(u => u.Role)
                .FirstOrDefaultAsync(u => u.IdUser == id);

            if (user == null)
            {
                return NotFound(new { message = "User not found." });
            }

            var userDto = new UserDto
            {
                IdUser = user.IdUser,
                UserName = user.UserName,
                Email = user.Email,
                PhoneNumber = user.PhoneNumber ?? string.Empty,
                Password = user.Password,
                IdRole = user.IdRole,
                AccountStatus = user.AccountStatus,
                AvatarUrl = user.AvatarUrl,
                SocialLogin = user.SocialLogin,
                CreatedAt = user.CreatedAt,
                UpdatedAt = user.UpdatedAt,
                Gender = user.Gender,
                Address = user.Address,
                DateOfBirth = user.DateOfBirth,
                Role = user.Role != null
                    ? new Role
                    {
                        IdRole = user.Role.IdRole,
                        RoleName = user.Role.RoleName,
                        Description = user.Role.Description
                    }
                    : new Role
                    {
                        IdRole = "",
                        RoleName = "",
                        Description = ""
                    }
            };

            return Ok(userDto);
        }

        // POST: api/user
        [HttpPost]
        public async Task<ActionResult<UserDto>> CreateUser(CreateUserDto dto)
        {
            var user = new User
            {
                IdUser = dto.IdUser,
                UserName = dto.UserName,
                Email = dto.Email,
                PhoneNumber = dto.PhoneNumber ?? "",
                Password = dto.Password,
                IdRole = dto.IdRole,
                AccountStatus = "active",
                AvatarUrl = dto.AvatarUrl,
                SocialLogin = dto.SocialLogin,
                CreatedAt = DateTime.Now,
                UpdatedAt = DateTime.Now,
                Gender = "other",
                Address = null,
                DateOfBirth = null
            };

            _context.Users.Add(user);
            await _context.SaveChangesAsync();

            var role = await _context.Roles.FindAsync(user.IdRole);

            var createdUserDto = new UserDto
            {
                IdUser = user.IdUser,
                UserName = user.UserName,
                Email = user.Email,
                PhoneNumber = user.PhoneNumber,
                IdRole = user.IdRole,
                AccountStatus = user.AccountStatus,
                AvatarUrl = user.AvatarUrl,
                SocialLogin = user.SocialLogin,
                CreatedAt = user.CreatedAt,
                UpdatedAt = user.UpdatedAt,
                Role = role != null
                    ? new Role
                    {
                        IdRole = role.IdRole,
                        RoleName = role.RoleName,
                        Description = role.Description
                    }
                    : new Role
                    {
                        IdRole = "",
                        RoleName = "",
                        Description = ""
                    }
            };

            return CreatedAtAction(nameof(GetUser), new { id = user.IdUser }, createdUserDto);
        }

        // PUT: api/user/{id}
        [HttpPut("{id}")]
        public async Task<IActionResult> UpdateUser(string id, UpdateUserDto dto)
        {
            var user = await _context.Users.FindAsync(id);

            if (user == null)
            {
                return NotFound(new { message = "User not found." });
            }

            // Update fields
            if (!string.IsNullOrEmpty(dto.UserName))
                user.UserName = dto.UserName;
            if (!string.IsNullOrEmpty(dto.Email))
                user.Email = dto.Email;
            if (dto.PhoneNumber != null)
                user.PhoneNumber = dto.PhoneNumber;
            if (dto.Address != null)
                user.Address = dto.Address;
            if (dto.DateOfBirth.HasValue)
                user.DateOfBirth = dto.DateOfBirth;
            if (!string.IsNullOrEmpty(dto.Gender))
                user.Gender = dto.Gender;
            if (dto.AvatarUrl != null)
                user.AvatarUrl = dto.AvatarUrl;
            
            // IMPORTANT: Update AccountStatus if provided
            if (!string.IsNullOrEmpty(dto.AccountStatus))
            {
                user.AccountStatus = dto.AccountStatus;
            }
            
            user.UpdatedAt = DateTime.Now;

            _context.Users.Update(user);
            await _context.SaveChangesAsync();

            return NoContent();
        }

        // DELETE: api/user/{id}
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteUser(string id)
        {
            var user = await _context.Users.FindAsync(id);

            if (user == null)
            {
                return NotFound(new { message = "User not found." });
            }

            _context.Users.Remove(user);
            await _context.SaveChangesAsync();

            return NoContent();
        }

        // PUT: api/user/{id}/change-password
        [HttpPut("{id}/change-password")]
        public async Task<IActionResult> ChangePassword(string id, [FromBody] ChangePasswordDto dto)
        {
            if (dto == null || string.IsNullOrWhiteSpace(dto.OldPassword) || 
                string.IsNullOrWhiteSpace(dto.NewPassword) || string.IsNullOrWhiteSpace(dto.ConfirmPassword))
            {
                return BadRequest(new { message = "Thiếu thông tin bắt buộc" });
            }

            if (dto.NewPassword != dto.ConfirmPassword)
            {
                return BadRequest(new { message = "Mật khẩu mới và xác nhận mật khẩu không khớp" });
            }

            // Validate password format
            if (!System.Text.RegularExpressions.Regex.IsMatch(dto.NewPassword, @"^(?=.*[#@$%&]).{8,}$"))
            {
                return BadRequest(new { message = "Mật khẩu phải có ít nhất 8 ký tự và chứa ít nhất một ký tự đặc biệt (#@$%&)" });
            }

            var user = await _context.Users.FindAsync(id);
            if (user == null)
            {
                return NotFound(new { message = "Không tìm thấy người dùng" });
            }

            // Verify old password
            if (!BCrypt.Net.BCrypt.Verify(dto.OldPassword, user.Password))
            {
                return BadRequest(new { message = "Mật khẩu cũ không đúng" });
            }

            // Update password
            user.Password = BCrypt.Net.BCrypt.HashPassword(dto.NewPassword);
            user.UpdatedAt = DateTime.Now;

            _context.Users.Update(user);
            await _context.SaveChangesAsync();

            return Ok(new { message = "Đổi mật khẩu thành công" });
        }

        // PUT: api/user/{id}/reset-password
        [HttpPut("{id}/reset-password")]
        public async Task<IActionResult> ResetPassword(string id, [FromBody] ResetPasswordDto dto)
        {
            if (dto == null || string.IsNullOrWhiteSpace(dto.NewPassword))
            {
                return BadRequest(new { message = "Mật khẩu mới là bắt buộc" });
            }

            // Validate password format
            if (!System.Text.RegularExpressions.Regex.IsMatch(dto.NewPassword, @"^(?=.*[#@$%&]).{8,}$"))
            {
                return BadRequest(new { message = "Mật khẩu phải có ít nhất 8 ký tự và chứa ít nhất một ký tự đặc biệt (#@$%&)" });
            }

            var user = await _context.Users.FindAsync(id);
            if (user == null)
            {
                return NotFound(new { message = "Không tìm thấy người dùng" });
            }

            // Reset password (admin action, no old password required)
            user.Password = BCrypt.Net.BCrypt.HashPassword(dto.NewPassword);
            user.UpdatedAt = DateTime.Now;

            _context.Users.Update(user);
            await _context.SaveChangesAsync();

            return Ok(new { message = "Đặt lại mật khẩu thành công" });
        }

        // PATCH: api/user/{id}/status
        [HttpPatch("{id}/status")]
        public async Task<IActionResult> UpdateStatus(string id, [FromBody] UpdateStatusDto dto)
        {
            if (dto == null || string.IsNullOrWhiteSpace(dto.Status))
            {
                return BadRequest(new { message = "accountStatus is required." });
            }

            // Normalize status: trim whitespace and convert to lowercase
            var normalizedStatus = dto.Status.Trim().ToLower();
            
            // Get all distinct accountStatus values currently in database to determine valid values
            var existingStatuses = await _context.Users
                .Where(u => !string.IsNullOrEmpty(u.AccountStatus))
                .Select(u => u.AccountStatus)
                .Distinct()
                .ToListAsync();
                        
            // Check if the normalized status matches any existing status (case-insensitive)
            var matchingStatus = existingStatuses.FirstOrDefault(s => s?.ToLower() == normalizedStatus);
            
            // If no match found, try common status values that are used in the codebase
            if (matchingStatus == null)
            {
                // Based on codebase, only "active" and "pending" are used
                // Database might only accept these values
                var commonStatuses = new[] { "active", "pending" };
                if (commonStatuses.Contains(normalizedStatus))
                {
                    // Find the exact case format from database
                    matchingStatus = existingStatuses.FirstOrDefault(s => 
                        s?.ToLower() == normalizedStatus) ?? normalizedStatus;
                }
                else
                {
                    return BadRequest(new { 
                        message = $"Invalid status value. Available values in database: {string.Join(", ", existingStatuses.Distinct())}",
                        attemptedValue = normalizedStatus
                    });
                }
            }
            
            // Use the exact case format from database
            var finalStatus = matchingStatus ?? normalizedStatus;

            var user = await _context.Users.FindAsync(id);
            if (user == null)
            {
                return NotFound(new { message = "User not found." });
            }
            // Check if status is actually changing
            if (user.AccountStatus?.ToLower() == finalStatus.ToLower())
            {
                return NoContent();
            }

            // Use final status
            try
            {
                // Method 1: Try using ExecuteSqlRaw for direct database update
                // This bypasses EF Core tracking and may work better with constraints
                var rowsAffected = await _context.Database.ExecuteSqlRawAsync(
                    "UPDATE users SET accountStatus = {0}, updatedAt = {1} WHERE idUser = {2}",
                    finalStatus, DateTime.Now, id);

                if (rowsAffected == 0)
                {
                    return NotFound(new { message = "User not found." });
                }

                // Verify the update
                await _context.Entry(user).ReloadAsync();
            }
            catch (Exception ex)
            {
                // Fallback: Try entity update method
                try
                {
                    user.AccountStatus = finalStatus;
                    user.UpdatedAt = DateTime.Now;
                    
                    _context.Entry(user).Property(u => u.AccountStatus).IsModified = true;
                    _context.Entry(user).Property(u => u.UpdatedAt).IsModified = true;
                    await _context.SaveChangesAsync();
                    
                }
                catch (Exception ex2)
                {
                    // Try to get more details from inner exception
                    var innerEx = ex2.InnerException;
                    while (innerEx != null)
                    {
                        innerEx = innerEx.InnerException;
                    }
                    
                    return StatusCode(500, new { 
                        message = "Error updating status. " + ex2.Message,
                        innerException = ex2.InnerException?.Message,
                        details = "Check console logs for more information. Status value attempted: " + finalStatus
                    });
                }
            }

            return NoContent();
        }
    }
}
