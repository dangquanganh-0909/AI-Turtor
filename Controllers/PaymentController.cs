using AI_Turtor.Data;
using AI_Turtor.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AI_Turtor.Controllers
{
    public class PaymentController : Controller
    {
        private readonly ApplicationDbContext _context;

        public PaymentController(ApplicationDbContext context)
        {
            _context = context;
        }

        private int? GetCurrentUserId()
        {
            var userIdStr = HttpContext.Session.GetString("UserId");
            if (int.TryParse(userIdStr, out int userId)) return userId;
            return null;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var userId = GetCurrentUserId();
            if (userId == null) return RedirectToAction("Login", "Auth");

            var user = await _context.Users.FindAsync(userId);
            return View(user);
        }

        [HttpPost]
        public async Task<IActionResult> CreateTransaction(int months, decimal amount, string planName)
        {
            var userId = GetCurrentUserId();
            if (userId == null) return Unauthorized();

            var transactionCode = "PAY_" + DateTime.UtcNow.Ticks + "_" + userId;
            
            var transaction = new Transaction
            {
                UserId = userId.Value,
                Amount = amount,
                Type = TransactionType.Payment,
                Status = TransactionStatus.Pending,
                PlanName = planName,
                TransactionCode = transactionCode,
                Description = $"Nâng cấp tài khoản {planName}",
                CreatedAt = DateTime.UtcNow
            };

            await _context.Transactions.AddAsync(transaction);
            await _context.SaveChangesAsync();

            return RedirectToAction("Checkout", new { id = transaction.TransactionId });
        }

        [HttpGet]
        public async Task<IActionResult> Checkout(int id)
        {
            var userId = GetCurrentUserId();
            if (userId == null) return RedirectToAction("Login", "Auth");

            var transaction = await _context.Transactions
                .Include(t => t.User)
                .FirstOrDefaultAsync(t => t.TransactionId == id && t.UserId == userId);

            if (transaction == null) return NotFound();
            if (transaction.Status != TransactionStatus.Pending) return RedirectToAction("Index");

            return View(transaction);
        }

        [HttpPost]
        public async Task<IActionResult> PayWithBalance(int months, decimal amount, string planName)
        {
            var userId = GetCurrentUserId();
            if (userId == null) return Unauthorized();

            var user = await _context.Users.FindAsync(userId);
            if (user == null) return NotFound();

            if (user.Balance < amount)
            {
                return Json(new { success = false, message = "Số dư không đủ. Vui lòng nạp thêm." });
            }

            // Deduct balance
            user.Balance -= amount;

            // Upgrade role
            user.Role = "UserActive";
            var currentExp = user.ActiveRoleExpiration ?? DateTime.UtcNow;
            if (currentExp < DateTime.UtcNow) currentExp = DateTime.UtcNow;
            user.ActiveRoleExpiration = currentExp.AddMonths(months);

            // Record transaction
            var transaction = new Transaction
            {
                UserId = user.UserId,
                Amount = amount,
                Type = TransactionType.Payment,
                Status = TransactionStatus.Completed,
                PlanName = planName,
                TransactionCode = "BAL_PAY_" + DateTime.UtcNow.Ticks,
                Description = $"Thanh toán gói {planName} bằng số dư",
                CreatedAt = DateTime.UtcNow,
                CompletedAt = DateTime.UtcNow
            };

            await _context.Transactions.AddAsync(transaction);
            await _context.SaveChangesAsync();

            // Update session if needed
            HttpContext.Session.SetString("Role", "UserActive");

            return Json(new { success = true, message = "Nâng cấp tài khoản thành công!" });
        }

        [HttpPost]
        public async Task<IActionResult> ConfirmPayment(int id)
        {
            // MOCK: In a real app, this would be triggered by a Webhook or IPN
            var userId = GetCurrentUserId();
            if (userId == null) return Unauthorized();

            var transaction = await _context.Transactions
                .Include(t => t.User)
                .FirstOrDefaultAsync(t => t.TransactionId == id && t.UserId == userId);

            if (transaction == null) return NotFound();
            if (transaction.Status != TransactionStatus.Pending) return BadRequest();

            // Process success
            transaction.Status = TransactionStatus.Completed;
            transaction.CompletedAt = DateTime.UtcNow;

            var user = transaction.User;
            user.Role = "UserActive";
            
            int months = 1;
            if (transaction.PlanName.Contains("3")) months = 3;
            else if (transaction.PlanName.Contains("6")) months = 6;

            var currentExp = user.ActiveRoleExpiration ?? DateTime.UtcNow;
            if (currentExp < DateTime.UtcNow) currentExp = DateTime.UtcNow;
            user.ActiveRoleExpiration = currentExp.AddMonths(months);

            await _context.SaveChangesAsync();
            HttpContext.Session.SetString("Role", "UserActive");

            return Json(new { success = true });
        }
    }
}
