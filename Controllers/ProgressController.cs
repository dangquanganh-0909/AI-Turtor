using AI_Turtor.Data;
using AI_Turtor.Models;
using AI_Turtor.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AI_Turtor.Controllers
{
    public class ProgressViewModel
    {
        public int TotalLearningTimeHours { get; set; }
        public int QuizzesCompleted { get; set; }
        public double AverageScore { get; set; }
        public int DocumentsUploaded { get; set; }
        public int CurrentStreakDays { get; set; }
        public int TotalXp { get; set; }
        public List<UserBadge> Badges { get; set; } = new List<UserBadge>();
        public List<ActivityItem> RecentActivities { get; set; } = new List<ActivityItem>();
    }

    public class ActivityItem
    {
        public string Title { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public DateTime Date { get; set; }
        public string IconClass { get; set; } = string.Empty;
        public string ColorClass { get; set; } = string.Empty;
    }

    public class ProgressController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly GamificationService _gamificationService;

        public ProgressController(ApplicationDbContext context, GamificationService gamificationService)
        {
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
            if (!int.TryParse(userIdStr, out int userId))
            {
                return RedirectToAction("Login", "Auth");
            }

            var vm = new ProgressViewModel();

            // Fetch generic data
            var userDocs = await _context.Documents.Where(d => d.UserId == userId).ToListAsync();
            var userQuizzes = await _context.Quizzes.Where(q => q.UserId == userId).ToListAsync();
            var quizIds = userQuizzes.Select(q => q.QuizId).ToList();
            var quizResults = await _context.QuizResults.Where(r => quizIds.Contains(r.QuizId)).ToListAsync();
            var userChats = await _context.Conversations.Where(c => c.UserId == userId).ToListAsync();

            vm.DocumentsUploaded = userDocs.Count;
            vm.QuizzesCompleted = quizResults.Count;
            vm.AverageScore = quizResults.Any() ? quizResults.Average(r => r.Score) : 0;
            
            // Mock learning time based on activity volume
            int chatVolume = await _context.ChatHistories.Where(c => userChats.Select(x => x.ConversationId).Contains(c.ConversationId)).CountAsync();
            vm.TotalLearningTimeHours = (chatVolume * 3 + vm.QuizzesCompleted * 15 + vm.DocumentsUploaded * 10) / 60; 

            // Get Gamification Data
            var (userStreak, userBadges) = await _gamificationService.GetUserStatsAsync(userId);
            vm.CurrentStreakDays = userStreak?.CurrentStreak ?? 0;
            vm.TotalXp = userStreak?.TotalXp ?? 0;
            vm.Badges = userBadges;

            // Generate timeline
            var activities = new List<ActivityItem>();

            foreach (var doc in userDocs)
            {
                activities.Add(new ActivityItem { Title = "Tải lên tài liệu", Description = doc.FileName, Date = doc.UploadDate, IconClass = "bi-file-earmark-arrow-up", ColorClass = "primary" });
            }

            foreach (var qr in quizResults)
            {
                var q = userQuizzes.FirstOrDefault(x => x.QuizId == qr.QuizId);
                activities.Add(new ActivityItem { Title = "Hoàn thành bài kiểm tra", Description = $"{q?.Title} - Điểm: {qr.Score}%", Date = qr.CompletedDate, IconClass = "bi-check-circle", ColorClass = "success" });
            }

            foreach (var conv in userChats)
            {
                activities.Add(new ActivityItem { Title = "Trò chuyện với AI", Description = conv.Title, Date = conv.CreatedDate, IconClass = "bi-chat-dots", ColorClass = "info" });
            }

            vm.RecentActivities = activities.OrderByDescending(a => a.Date).Take(10).ToList();

            return View(vm);
        }
    }
}
