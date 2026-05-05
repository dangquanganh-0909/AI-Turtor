using AI_Turtor.Data;
using Microsoft.AspNetCore.Mvc;
using System.Text;
using Microsoft.AspNetCore.Http;
using System.IO;
using System.Security.Cryptography;

namespace AI_Turtor.Controllers
{
    public class SettingsController : Controller
    {
        private readonly ApplicationDbContext _context;

        public SettingsController(ApplicationDbContext context)
        {
            _context = context;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var userIdStr = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(userIdStr) || !int.TryParse(userIdStr, out int userId))
            {
                return RedirectToAction("Login", "Auth");
            }

            var user = await _context.Users.FindAsync(userId);
            if (user == null) return NotFound();

            return View(user);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateProfile(string username)
        {
            var userIdStr = HttpContext.Session.GetString("UserId");
            if (int.TryParse(userIdStr, out int userId))
            {
                var user = await _context.Users.FindAsync(userId);
                if (user != null && !string.IsNullOrWhiteSpace(username))
                {
                    user.Username = username;
                    await _context.SaveChangesAsync();
                    HttpContext.Session.SetString("Username", username);
                    TempData["SuccessMessage"] = "Cập nhật tên hiển thị thành công!";
                }
            }
            return RedirectToAction("Index");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateAvatar(IFormFile avatar)
        {
            if (avatar == null || avatar.Length == 0)
            {
                TempData["ErrorMessage"] = "Vui lòng chọn một file ảnh.";
                return RedirectToAction("Index");
            }

            var allowedExtensions = new[] { ".jpg", ".jpeg", ".png", ".webp" };
            var extension = Path.GetExtension(avatar.FileName).ToLower();
            if (!allowedExtensions.Contains(extension))
            {
                TempData["ErrorMessage"] = "Định dạng file không hỗ trợ. Vui lòng chọn JPG, PNG hoặc WEBP.";
                return RedirectToAction("Index");
            }

            if (avatar.Length > 2 * 1024 * 1024) // 2MB
            {
                TempData["ErrorMessage"] = "Dung lượng ảnh quá lớn (tối đa 2MB).";
                return RedirectToAction("Index");
            }

            var userIdStr = HttpContext.Session.GetString("UserId");
            if (int.TryParse(userIdStr, out int userId))
            {
                var user = await _context.Users.FindAsync(userId);
                if (user != null)
                {
                    var fileName = $"{userId}_{DateTime.UtcNow.Ticks}{extension}";
                    var folderPath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "uploads", "avatars");
                    
                    if (!Directory.Exists(folderPath))
                    {
                        Directory.CreateDirectory(folderPath);
                    }

                    var filePath = Path.Combine(folderPath, fileName);
                    using (var stream = new FileStream(filePath, FileMode.Create))
                    {
                        await avatar.CopyToAsync(stream);
                    }

                    // Xóa ảnh cũ
                    if (!string.IsNullOrEmpty(user.AvatarUrl))
                    {
                        var oldPath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", user.AvatarUrl.TrimStart('/'));
                        if (System.IO.File.Exists(oldPath))
                        {
                            try { System.IO.File.Delete(oldPath); } catch {}
                        }
                    }

                    user.AvatarUrl = "/uploads/avatars/" + fileName;
                    await _context.SaveChangesAsync();
                    
                    TempData["SuccessMessage"] = "Cập nhật ảnh đại diện thành công!";
                    HttpContext.Session.SetString("AvatarUrl", user.AvatarUrl);
                }
            }

            return RedirectToAction("Index");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangePassword(string currentPassword, string newPassword, string confirmPassword)
        {
            if (newPassword != confirmPassword)
            {
                TempData["ErrorMessage"] = "Mật khẩu xác nhận không khớp!";
                return RedirectToAction("Index");
            }

            var userIdStr = HttpContext.Session.GetString("UserId");
            if (int.TryParse(userIdStr, out int userId))
            {
                var user = await _context.Users.FindAsync(userId);
                if (user != null)
                {
                    if (HashPassword(currentPassword) != user.PasswordHash)
                    {
                        TempData["ErrorMessage"] = "Mật khẩu hiện tại không đúng!";
                        return RedirectToAction("Index");
                    }

                    user.PasswordHash = HashPassword(newPassword);
                    await _context.SaveChangesAsync();
                    TempData["SuccessMessage"] = "Đổi mật khẩu thành công!";
                }
            }
            return RedirectToAction("Index");
        }

        [HttpPost]
        public IActionResult SetTheme(string themeStr)
        {
            // Set cookie for 1 year
            HttpContext.Response.Cookies.Append("theme", themeStr, new CookieOptions { 
                Expires = DateTime.UtcNow.AddYears(1),
                Path = "/" 
            });
            return Json(new { success = true });
        }

        private static string HashPassword(string password)
        {
            using (var sha256 = SHA256.Create())
            {
                var hashedBytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(password));
                return Convert.ToBase64String(hashedBytes);
            }
        }
    }
}
