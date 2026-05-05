using System.Security.Cryptography;
using System.Text;
using AI_Turtor.Data;
using AI_Turtor.Models;
using Microsoft.EntityFrameworkCore;

namespace AI_Turtor.Services
{
    public interface IAuthService
    {
        Task<(bool success, string message, User? user)> RegisterAsync(string username, string email, string password);
        Task<(bool success, string message, User? user)> LoginAsync(string email, string password);
        string GenerateJwtToken(User user);
    }

    public class AuthService : IAuthService
    {
        private readonly ApplicationDbContext _context;
        private readonly IConfiguration _configuration;

        public AuthService(ApplicationDbContext context, IConfiguration configuration)
        {
            _context = context;
            _configuration = configuration;
        }

        public async Task<(bool success, string message, User? user)> RegisterAsync(string username, string email, string password)
        {
            if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(email) || string.IsNullOrEmpty(password))
                return (false, "Username, email, and password are required", null);

            if (await _context.Users.AnyAsync(u => u.Email == email))
                return (false, "Email already exists", null);

            if (await _context.Users.AnyAsync(u => u.Username == username))
                return (false, "Username already exists", null);

            var user = new User
            {
                Username = username,
                Email = email,
                PasswordHash = HashPassword(password),
                CreatedAt = DateTime.UtcNow
            };

            _context.Users.Add(user);
            await _context.SaveChangesAsync();

            return (true, "Registration successful", user);
        }

        public async Task<(bool success, string message, User? user)> LoginAsync(string email, string password)
        {
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Email == email);
            if (user == null || !VerifyPassword(password, user.PasswordHash))
                return (false, "Email hoặc mật khẩu không chính xác", null);

            if (user.IsBanned)
                return (false, "Tài khoản của bạn đã bị khóa bởi Quản trị viên", null);

            // Kiểm tra và thu hồi quyền UserActive nếu hết hạn
            if (user.Role == "UserActive" && user.ActiveRoleExpiration.HasValue && user.ActiveRoleExpiration.Value < DateTime.UtcNow)
            {
                user.Role = "Basic";
                user.ActiveRoleExpiration = null;
                await _context.SaveChangesAsync();
            }

            return (true, "Đăng nhập thành công", user);
        }

        public string GenerateJwtToken(User user)
        {
            // Simplified JWT generation - in production use proper JWT library
            var jwtSecret = _configuration["JwtSettings:Secret"] ?? "your-secret-key-change-this-in-production";
            var tokenHandler = new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler();
            var key = Encoding.ASCII.GetBytes(jwtSecret);

            var claims = new List<System.Security.Claims.Claim>
            {
                new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.NameIdentifier, user.UserId.ToString()),
                new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.Name, user.Username),
                new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.Email, user.Email)
            };

            var tokenDescriptor = new Microsoft.IdentityModel.Tokens.SecurityTokenDescriptor
            {
                Subject = new System.Security.Claims.ClaimsIdentity(claims),
                Expires = DateTime.UtcNow.AddDays(7),
                SigningCredentials = new Microsoft.IdentityModel.Tokens.SigningCredentials(
                    new Microsoft.IdentityModel.Tokens.SymmetricSecurityKey(key),
                    Microsoft.IdentityModel.Tokens.SecurityAlgorithms.HmacSha256Signature)
            };

            var token = tokenHandler.CreateToken(tokenDescriptor);
            return tokenHandler.WriteToken(token);
        }

        private static string HashPassword(string password)
        {
            using (var sha256 = SHA256.Create())
            {
                var hashedBytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(password));
                return Convert.ToBase64String(hashedBytes);
            }
        }

        private static bool VerifyPassword(string password, string hash)
        {
            var hashOfInput = HashPassword(password);
            return hashOfInput == hash;
        }
    }
}
