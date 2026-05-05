using AI_Turtor.Data;
using AI_Turtor.Models;
using AI_Turtor.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AI_Turtor.Controllers
{
    public class AdminController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly IDocumentService _documentService;

        public AdminController(ApplicationDbContext context, IDocumentService documentService)
        {
            _context = context;
            _documentService = documentService;
        }

        private bool IsAdmin()
        {
            return HttpContext.Session.GetString("Role") == "Admin";
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            if (!IsAdmin()) return RedirectToAction("Index", "Home");

            ViewBag.TotalUsers = await _context.Users.CountAsync();
            ViewBag.TotalDocuments = await _context.Documents.CountAsync();
            ViewBag.TotalQuizzes = await _context.Quizzes.CountAsync();
            ViewBag.TotalChats = await _context.Conversations.CountAsync();

            return View();
        }

        [HttpGet]
        public async Task<IActionResult> Users()
        {
            if (!IsAdmin()) return RedirectToAction("Index", "Home");

            var users = await _context.Users
                .OrderByDescending(u => u.CreatedAt)
                .Select(u => new
                {
                    u.UserId,
                    u.Username,
                    u.Email,
                    u.Role,
                    u.IsBanned,
                    u.CreatedAt,
                    u.ActiveRoleExpiration,
                    u.Balance,
                    TotalDocs = u.Documents.Count,
                    TotalChats = u.Conversations.Count
                })
                .ToListAsync();

            return View(users);
        }

        [HttpPost]
        [IgnoreAntiforgeryToken]
        public async Task<IActionResult> UpdateRole(int userId, string roleStr, int? months)
        {
            if (!IsAdmin()) return Unauthorized();

            var user = await _context.Users.FindAsync(userId);
            if (user == null) return NotFound(new { success = false, message = "Không tìm thấy user" });

            if (user.UserId == 999) return BadRequest(new { success = false, message = "Không thể sửa đổi Admin hệ thống" });

            if (roleStr == "Admin") return BadRequest(new { success = false, message = "Không có quyền cấp phát chức vụ Admin cho tài khoản khác" });

            user.Role = roleStr;
            
            if (roleStr == "UserActive" && months.HasValue) 
            {
                user.ActiveRoleExpiration = DateTime.UtcNow.AddMonths(months.Value);
            }
            else 
            {
                user.ActiveRoleExpiration = null;
            }

            await _context.SaveChangesAsync();
            return Json(new { success = true });
        }

        [HttpPost]
        [IgnoreAntiforgeryToken]
        public async Task<IActionResult> ToggleBan(int userId)
        {
            if (!IsAdmin()) return Unauthorized();

            var user = await _context.Users.FindAsync(userId);
            if (user == null) return NotFound(new { success = false, message = "Không tìm thấy user" });

            if (user.UserId == 999) return BadRequest(new { success = false, message = "Không thể khoá Admin hệ thống" });

            user.IsBanned = !user.IsBanned;
            await _context.SaveChangesAsync();
            return Json(new { success = true, isBanned = user.IsBanned });
        }

        [HttpPost]
        [IgnoreAntiforgeryToken]
        public async Task<IActionResult> AddBalance(int userId, decimal amount)
        {
            if (!IsAdmin()) return Unauthorized();
            if (amount <= 0) return BadRequest(new { success = false, message = "Số tiền phải lớn hơn 0" });

            var user = await _context.Users.FindAsync(userId);
            if (user == null) return NotFound(new { success = false, message = "Không tìm thấy user" });

            user.Balance += amount;

            // Log transaction
            var transaction = new Transaction
            {
                UserId = user.UserId,
                Amount = amount,
                Type = TransactionType.Deposit,
                Status = TransactionStatus.Completed,
                TransactionCode = "ADMIN_DEPOSIT_" + DateTime.UtcNow.Ticks,
                Description = $"Admin nạp tiền thủ công",
                CompletedAt = DateTime.UtcNow
            };

            await _context.Transactions.AddAsync(transaction);
            await _context.SaveChangesAsync();

            return Json(new { success = true, newBalance = user.Balance });
        }

        [HttpGet]
        public async Task<IActionResult> Documents()
        {
            if (!IsAdmin()) return RedirectToAction("Index", "Home");

            var documents = await _context.Documents
                .Include(d => d.User)
                .OrderByDescending(d => d.UploadDate)
                .ToListAsync();

            return View(documents);
        }

        [HttpPost]
        [IgnoreAntiforgeryToken]
        public async Task<IActionResult> DeleteDocument(int documentId)
        {
            if (!IsAdmin()) return Unauthorized();

            var document = await _context.Documents.FindAsync(documentId);
            if (document == null) return NotFound(new { success = false, message = "Không tìm thấy tài liệu" });

            try
            {
                var (success, message) = await _documentService.DeleteDocumentAsync(documentId, document.UserId);
                if (success) return Json(new { success = true });
                return BadRequest(new { success = false, message });
            }
            catch (Exception ex)
            {
                return BadRequest(new { success = false, message = ex.Message });
            }
        }
    }
}
