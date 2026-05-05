using AI_Turtor.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AI_Turtor.Controllers
{
    public class LeaderboardViewModel
    {
        public int UserId { get; set; }
        public string Username { get; set; } = string.Empty;
        public double AverageScore { get; set; }
        public int TotalLearningTimeMinutes { get; set; }
        public int CurrentStreakDays { get; set; }
        public int QuizzesCompleted { get; set; }
        public string? AvatarUrl { get; set; }
    }

    public class LeaderboardController : Controller
    {
        private readonly ApplicationDbContext _context;

        public LeaderboardController(ApplicationDbContext context)
        {
            _context = context;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            // Get all active users (exclude banned and Admin itself if possible, but keep simple for now)
            var users = await _context.Users
                .Where(u => !u.IsBanned && u.Role != "Admin")
                .Include(u => u.QuizResults)
                .Include(u => u.Conversations)
                .Include(u => u.Documents)
                .ToListAsync();

            var leaderboardInfo = new List<LeaderboardViewModel>();

            var allChats = await _context.ChatHistories.ToListAsync(); // load into memory to count quickly

            foreach (var user in users)
            {
                var userResults = user.QuizResults;
                double avgScore = userResults.Any() ? userResults.Average(r => r.Score) : 0;
                
                // Estimate learning time: 3 mins per chat message, 15 mins per quiz, 10 mins per doc
                var userChatIds = user.Conversations.Select(c => c.ConversationId).ToList();
                int chatVolume = allChats.Count(ch => userChatIds.Contains(ch.ConversationId));
                
                int totalLearningTimeMins = (chatVolume * 3) + (userResults.Count * 15) + (user.Documents.Count * 10);

                // Compile all activity dates to find streak
                var activityDates = new List<DateTime>();
                activityDates.AddRange(user.Documents.Select(d => d.UploadDate.Date));
                activityDates.AddRange(user.QuizResults.Select(r => r.CompletedDate.Date));
                activityDates.AddRange(user.Conversations.Select(c => c.CreatedDate.Date));
                
                var distinctDates = activityDates.Distinct().OrderByDescending(d => d).ToList();
                int currentStreak = 0;
                var checkDate = DateTime.UtcNow.Date;

                foreach (var date in distinctDates)
                {
                    if (date == checkDate)
                    {
                        currentStreak++;
                        checkDate = checkDate.AddDays(-1);
                    }
                    else if (date < checkDate)
                    {
                        break;
                    }
                }
                
                // Allow missing today
                if (currentStreak == 0 && distinctDates.Contains(DateTime.UtcNow.AddDays(-1).Date))
                {
                    currentStreak = 1;
                    checkDate = DateTime.UtcNow.AddDays(-2).Date;
                    foreach (var date in distinctDates.Skip(1))
                    {
                        if (date == checkDate)
                        {
                            currentStreak++;
                            checkDate = checkDate.AddDays(-1);
                        }
                        else break;
                    }
                }

                leaderboardInfo.Add(new LeaderboardViewModel
                {
                    UserId = user.UserId,
                    Username = user.Username,
                    AverageScore = Math.Round(avgScore, 1),
                    TotalLearningTimeMinutes = totalLearningTimeMins,
                    QuizzesCompleted = userResults.Count,
                    CurrentStreakDays = currentStreak,
                    AvatarUrl = user.AvatarUrl
                });
            }

            return View(leaderboardInfo);
        }
    }
}
