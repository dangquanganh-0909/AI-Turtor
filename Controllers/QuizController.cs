using AI_Turtor.Data;
using AI_Turtor.Models;
using AI_Turtor.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AI_Turtor.Controllers
{
    public class QuizController : Controller
    {
        private readonly IAiService _aiService;
        private readonly IDocumentService _documentService;
        private readonly ApplicationDbContext _context;
        private readonly GamificationService _gamificationService;

        public QuizController(IAiService aiService, IDocumentService documentService, ApplicationDbContext context, GamificationService gamificationService)
        {
            _aiService = aiService;
            _documentService = documentService;
            _context = context;
            _gamificationService = gamificationService;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var token = HttpContext.Session.GetString("AuthToken");
            if (string.IsNullOrEmpty(token))
            {
                return RedirectToAction("Login", "Auth");
            }

            var userIdStr = HttpContext.Session.GetString("UserId");
            if (int.TryParse(userIdStr, out int userId))
            {
                var quizzes = await _context.Quizzes
                    .Where(q => q.UserId == userId)
                    .ToListAsync();
                    
                var quizIds = quizzes.Select(q => q.QuizId).ToList();
                var quizResults = await _context.QuizResults
                    .Where(r => quizIds.Contains(r.QuizId))
                    .OrderByDescending(r => r.CompletedDate)
                    .ToListAsync();
                    
                ViewBag.QuizResults = quizResults;

                return View(quizzes);
            }

            return View(new List<Quiz>());
        }

        [HttpPost]
        [IgnoreAntiforgeryToken]
        public async Task<IActionResult> GenerateQuiz(int documentId, int numberOfQuestions = 10, string chapterName = "")
        {
            var token = HttpContext.Session.GetString("AuthToken");
            if (string.IsNullOrEmpty(token))
            {
                return Unauthorized();
            }

            var userIdStr = HttpContext.Session.GetString("UserId");
            if (!int.TryParse(userIdStr, out int userId))
            {
                return BadRequest(new { success = false, message = "User not found" });
            }

            var role = HttpContext.Session.GetString("Role") ?? "Basic";
            if (role == "Basic" && numberOfQuestions > 10)
            {
                return BadRequest(new { success = false, message = "Tài khoản Basic chỉ được tạo tối đa 10 câu hỏi. Vui lòng nâng cấp User Active." });
            }
            if (numberOfQuestions > 30) numberOfQuestions = 30;

            try
            {
                // Get document chunks
                var chunks = await _documentService.GetDocumentChunksAsync(documentId);
                if (!chunks.Any())
                {
                    return BadRequest(new { success = false, message = "No content in document" });
                }

                // Combine chunk content (giới hạn 15000 ký tự để tránh lỗi token limit)
                var documentContent = string.Join("\n", chunks.Select(c => c.Content));
                if (documentContent.Length > 15000)
                    documentContent = documentContent.Substring(0, 15000);

                // Generate questions using AI
                var questions = await _aiService.GenerateQuizQuestionsAsync(documentContent, numberOfQuestions, chapterName);

                // Lấy thông tin document để dùng tên file làm tiêu đề
                var document = await _context.Documents.FindAsync(documentId);
                
                string chapterSuffix = !string.IsNullOrEmpty(chapterName) && chapterName != "Toàn bộ tài liệu" 
                    ? $" - {chapterName}" 
                    : "";

                var quizTitle = document != null
                    ? $"{document.FileName}{chapterSuffix}"
                    : $"Tài Liệu {documentId}{chapterSuffix}";

                // Create quiz in database
                var quiz = new Quiz
                {
                    Title = quizTitle,
                    DocumentId = documentId,
                    UserId = userId,
                    CreatedDate = DateTime.UtcNow,
                    Questions = new List<Question>()
                };

                if (questions != null)
                {
                    foreach (var q in questions)
                    {
                        quiz.Questions.Add(new Question
                        {
                            Content = q.Content,
                            OptionA = q.OptionA,
                            OptionB = q.OptionB,
                            OptionC = q.OptionC,
                            OptionD = q.OptionD,
                            CorrectAnswer = q.CorrectAnswer
                        });
                    }
                }

                _context.Quizzes.Add(quiz);
                await _context.SaveChangesAsync();

                return Json(new { success = true, message = "Bài kiểm tra đã được tạo!", quizId = quiz.QuizId });
            }
            catch (Exception ex)
            {
                return BadRequest(new { success = false, message = ex.Message });
            }
        }

        [HttpGet]
        public async Task<IActionResult> Take(int id)
        {
            var token = HttpContext.Session.GetString("AuthToken");
            if (string.IsNullOrEmpty(token))
            {
                return RedirectToAction("Login", "Auth");
            }

            var userIdStr = HttpContext.Session.GetString("UserId");
            if (!int.TryParse(userIdStr, out int userId))
            {
                return RedirectToAction("Login", "Auth");
            }

            var quiz = await _context.Quizzes
                .Include(q => q.Questions)
                .FirstOrDefaultAsync(q => q.QuizId == id && q.UserId == userId);

            if (quiz == null || !quiz.Questions.Any())
            {
                return RedirectToAction("Index");
            }

            return View(quiz);
        }

        [HttpPost]
        [IgnoreAntiforgeryToken]
        public async Task<IActionResult> SubmitQuiz(int quizId, Dictionary<int, string> answers)
        {
            var token = HttpContext.Session.GetString("AuthToken");
            if (string.IsNullOrEmpty(token))
            {
                return Unauthorized();
            }

            var userIdStr = HttpContext.Session.GetString("UserId");
            if (!int.TryParse(userIdStr, out int userId))
            {
                return Unauthorized();
            }

            try
            {
                var quiz = await _context.Quizzes.Include(q => q.Questions)
                    .FirstOrDefaultAsync(q => q.QuizId == quizId);

                if (quiz == null)
                {
                    return NotFound();
                }

                int correctCount = 0;
                foreach (var answer in answers)
                {
                    var question = quiz.Questions.FirstOrDefault(q => q.QuestionId == answer.Key);
                    if (question?.CorrectAnswer == answer.Value)
                    {
                        correctCount++;
                    }
                }

                int totalQuestions = quiz.Questions.Count;
                var result = new QuizResult
                {
                    QuizId = quizId,
                    UserId = userId,
                    TotalQuestions = totalQuestions,
                    Score = totalQuestions > 0 ? (correctCount * 100) / totalQuestions : 0,
                    CompletedDate = DateTime.UtcNow
                };

                _context.QuizResults.Add(result);
                await _context.SaveChangesAsync();

                // Cập nhật Streak và kiểm tra Badge sau khi nộp bài
                await _gamificationService.UpdateStreakAsync(userId, xpGain: result.Score >= 80 ? 20 : 10);

                return Json(new { success = true, score = result.Score, correct = correctCount, total = totalQuestions });
            }
            catch (Exception ex)
            {
                return BadRequest(new { success = false, message = ex.Message });
            }
        }
    }
}
