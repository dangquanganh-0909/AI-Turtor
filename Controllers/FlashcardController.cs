using AI_Turtor.Data;
using AI_Turtor.Models;
using AI_Turtor.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AI_Turtor.Controllers
{
    public class FlashcardController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly FlashcardService _flashcardService;
        private readonly GamificationService _gamificationService;
        private readonly IAiService _aiService;

        public FlashcardController(
            ApplicationDbContext context,
            FlashcardService flashcardService,
            GamificationService gamificationService,
            IAiService aiService)
        {
            _context = context;
            _flashcardService = flashcardService;
            _gamificationService = gamificationService;
            _aiService = aiService;
        }

        private int? GetUserId()
        {
            var s = HttpContext.Session.GetString("UserId");
            return int.TryParse(s, out int id) ? id : null;
        }

        // GET: /Flashcard
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var userId = GetUserId();
            if (userId == null) return RedirectToAction("Login", "Auth");

            var cards = await _context.Flashcards
                .Where(f => f.UserId == userId)
                .OrderByDescending(f => f.CreatedAt)
                .ToListAsync();

            var dueCount = cards.Count(f => f.NextReviewDate <= DateTime.UtcNow);
            ViewBag.DueCount = dueCount;

            var documents = await _context.Documents
                .Where(d => d.UserId == userId)
                .ToListAsync();
            ViewBag.Documents = documents;

            return View(cards);
        }

        // POST: /Flashcard/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(string front, string back, int? documentId)
        {
            var userId = GetUserId();
            if (userId == null) return RedirectToAction("Login", "Auth");

            if (!string.IsNullOrWhiteSpace(front) && !string.IsNullOrWhiteSpace(back))
            {
                _context.Flashcards.Add(new Flashcard
                {
                    UserId = userId.Value,
                    DocumentId = documentId,
                    Front = front.Trim(),
                    Back = back.Trim()
                });
                await _context.SaveChangesAsync();
                await _gamificationService.CheckAndAwardBadgesAsync(userId.Value);
                TempData["SuccessMessage"] = "Đã thêm flashcard mới!";
            }
            return RedirectToAction("Index");
        }

        // POST: /Flashcard/GenerateFromDocument
        [HttpPost]
        public async Task<IActionResult> GenerateFromDocument(int documentId)
        {
            var userId = GetUserId();
            if (userId == null) return RedirectToAction("Login", "Auth");

            var document = await _context.Documents.FindAsync(documentId);
            if (document == null || document.UserId != userId)
                return NotFound();

            // Lấy nội dung document từ chunks
            var chunks = await _context.DocumentChunks
                .Where(c => c.DocumentId == documentId)
                .Take(5)
                .ToListAsync();

            if (!chunks.Any())
            {
                TempData["ErrorMessage"] = "Tài liệu chưa có nội dung để tạo flashcard.";
                return RedirectToAction("Index");
            }

            var prompt = $@"Dựa vào nội dung sau, hãy tạo 8 cặp flashcard quan trọng nhất.
Mỗi cặp trả về theo định dạng: Khái niệm / thuật ngữ | Định nghĩa / giải thích ngắn gọn
(Mỗi cặp trên một dòng, dùng dấu | để phân cách, không đánh số)

Nội dung tài liệu:
{string.Join("\n", chunks.Select(c => c.Content)).Substring(0, Math.Min(string.Join("\n", chunks.Select(c => c.Content)).Length, 3000))}";

            try
            {
                var aiResponse = await _aiService.AskQuestionAsync(prompt, chunks);
                var pairs = _flashcardService.ParseAiFlashcards(aiResponse);

                int added = 0;
                foreach (var (front, back) in pairs)
                {
                    _context.Flashcards.Add(new Flashcard
                    {
                        UserId = userId.Value,
                        DocumentId = documentId,
                        Front = front,
                        Back = back
                    });
                    added++;
                }

                await _context.SaveChangesAsync();
                await _gamificationService.CheckAndAwardBadgesAsync(userId.Value);
                TempData["SuccessMessage"] = $"AI đã tạo {added} flashcard từ tài liệu!";
            }
            catch
            {
                TempData["ErrorMessage"] = "Có lỗi khi tạo flashcard bằng AI. Vui lòng thử lại.";
            }

            return RedirectToAction("Index");
        }

        // GET: /Flashcard/Study
        [HttpGet]
        public async Task<IActionResult> Study()
        {
            var userId = GetUserId();
            if (userId == null) return RedirectToAction("Login", "Auth");

            var dueCards = await _flashcardService.GetDueCardsAsync(userId.Value);
            if (!dueCards.Any())
            {
                TempData["SuccessMessage"] = "Bạn đã ôn hết thẻ cho hôm nay! 🎉 Quay lại sau nhé.";
                return RedirectToAction("Index");
            }

            ViewBag.TotalDue = dueCards.Count;
            return View(dueCards.First());
        }

        // POST: /Flashcard/Rate
        [HttpPost]
        public async Task<IActionResult> Rate(int flashcardId, int rating)
        {
            var userId = GetUserId();
            if (userId == null) return Json(new { success = false });

            await _flashcardService.RateCardAsync(flashcardId, userId.Value, rating);
            await _gamificationService.UpdateStreakAsync(userId.Value, 5); // 5 XP mỗi lần ôn

            // Kiểm tra còn thẻ nào cần ôn không
            var remaining = await _flashcardService.GetDueCardsAsync(userId.Value);
            return Json(new { success = true, remainingCount = remaining.Count });
        }

        // POST: /Flashcard/Delete
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int flashcardId)
        {
            var userId = GetUserId();
            if (userId == null) return RedirectToAction("Login", "Auth");

            var card = await _context.Flashcards
                .FirstOrDefaultAsync(f => f.FlashcardId == flashcardId && f.UserId == userId);
            if (card != null)
            {
                _context.Flashcards.Remove(card);
                await _context.SaveChangesAsync();
            }
            return RedirectToAction("Index");
        }
    }
}
