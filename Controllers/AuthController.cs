using AI_Turtor.Services;
using Microsoft.AspNetCore.Mvc;

namespace AI_Turtor.Controllers
{
    public class AuthController : Controller
    {
        private readonly IAuthService _authService;

        public AuthController(IAuthService authService)
        {
            _authService = authService;
        }

        [HttpGet]
        public IActionResult Login()
        {
            return View();
        }

        [HttpPost]
        public async Task<IActionResult> Login(string email, string password)
        {
            var (success, message, user) = await _authService.LoginAsync(email, password);

            if (!success)
            {
                ModelState.AddModelError("", message);
                return View();
            }

            var token = _authService.GenerateJwtToken(user!);
            HttpContext.Session.SetString("AuthToken", token);
            if (user != null)
            {
                HttpContext.Session.SetString("UserId", user.UserId.ToString());
                HttpContext.Session.SetString("Role", user.Role);
                if (!string.IsNullOrEmpty(user.AvatarUrl))
                {
                    HttpContext.Session.SetString("AvatarUrl", user.AvatarUrl);
                }
                if (!string.IsNullOrEmpty(user.Username))
                {
                    HttpContext.Session.SetString("Username", user.Username);
                }
            }
            TempData["SuccessMessage"] = "Đăng nhập thành công!";
            
            return RedirectToAction("Index", "Home");
        }

        [HttpGet]
        public IActionResult Register()
        {
            return View();
        }

        [HttpPost]
        public async Task<IActionResult> Register(string fullName, string email, string password, string confirmPassword)
        {
            if (string.IsNullOrEmpty(fullName) || string.IsNullOrEmpty(email) || string.IsNullOrEmpty(password))
            {
                ModelState.AddModelError("", "Tất cả các trường đều bắt buộc");
                return View();
            }

            if (password != confirmPassword)
            {
                ModelState.AddModelError("", "Mật khẩu không khớp");
                return View();
            }

            var (success, message, user) = await _authService.RegisterAsync(fullName, email, password);

            if (!success)
            {
                ModelState.AddModelError("", message);
                return View();
            }

            TempData["SuccessMessage"] = "Đăng ký thành công! Vui lòng đăng nhập.";
            return RedirectToAction("Login");
        }

        [HttpGet]
        public IActionResult Logout()
        {
            HttpContext.Session.Remove("AuthToken");
            HttpContext.Session.Remove("UserId");
            return RedirectToAction("Index", "Home");
        }
    }
}
