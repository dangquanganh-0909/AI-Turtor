using AI_Turtor.Data;
using AI_Turtor.Models;
using Microsoft.EntityFrameworkCore;

namespace AI_Turtor.Services
{
    public class GamificationService
    {
        private readonly ApplicationDbContext _context;

        public GamificationService(ApplicationDbContext context)
        {
            _context = context;
        }

        /// <summary>Gọi mỗi khi user học (làm quiz hoặc học flashcard). Cập nhật Streak và XP.</summary>
        public async Task UpdateStreakAsync(int userId, int xpGain = 10)
        {
            var streak = await _context.UserStreaks.FirstOrDefaultAsync(s => s.UserId == userId);
            if (streak == null)
            {
                streak = new UserStreak { UserId = userId };
                _context.UserStreaks.Add(streak);
            }

            var today = DateTime.UtcNow.Date;
            var lastDate = streak.LastActivityDate?.Date;

            if (lastDate == today) 
            {
                // Đã hoạt động hôm nay, chỉ cộng XP
            }
            else if (lastDate == today.AddDays(-1))
            {
                // Ngày liên tiếp → tăng streak
                streak.CurrentStreak++;
                if (streak.CurrentStreak > streak.LongestStreak)
                    streak.LongestStreak = streak.CurrentStreak;
            }
            else
            {
                // Gián đoạn → reset streak
                streak.CurrentStreak = 1;
            }

            streak.TotalXp += xpGain;
            streak.LastActivityDate = DateTime.UtcNow;

            await _context.SaveChangesAsync();

            // Kiểm tra và trao huy hiệu sau khi cập nhật
            await CheckAndAwardBadgesAsync(userId);
        }

        /// <summary>Kiểm tra điều kiện và trao huy hiệu chưa có.</summary>
        public async Task CheckAndAwardBadgesAsync(int userId)
        {
            var existingBadges = await _context.UserBadges
                .Where(b => b.UserId == userId)
                .Select(b => b.BadgeCode)
                .ToListAsync();

            var streak = await _context.UserStreaks.FirstOrDefaultAsync(s => s.UserId == userId);
            var quizCount = await _context.QuizResults.CountAsync(r => r.UserId == userId);
            var flashcardCount = await _context.Flashcards.CountAsync(f => f.UserId == userId);
            var perfectScoreExist = await _context.QuizResults
                .AnyAsync(r => r.UserId == userId && r.Score >= 99.9);

            var badgesToAward = new List<string>();

            if (quizCount >= 1 && !existingBadges.Contains("first_quiz"))
                badgesToAward.Add("first_quiz");

            if (perfectScoreExist && !existingBadges.Contains("perfect_score"))
                badgesToAward.Add("perfect_score");

            if (quizCount >= 10 && !existingBadges.Contains("quiz_master"))
                badgesToAward.Add("quiz_master");

            if (flashcardCount >= 10 && !existingBadges.Contains("flashcard_10"))
                badgesToAward.Add("flashcard_10");

            if (streak != null)
            {
                if (streak.CurrentStreak >= 3 && !existingBadges.Contains("streak_3"))
                    badgesToAward.Add("streak_3");
                if (streak.CurrentStreak >= 7 && !existingBadges.Contains("streak_7"))
                    badgesToAward.Add("streak_7");
                if (streak.CurrentStreak >= 30 && !existingBadges.Contains("streak_30"))
                    badgesToAward.Add("streak_30");
            }

            foreach (var code in badgesToAward)
            {
                _context.UserBadges.Add(new UserBadge { UserId = userId, BadgeCode = code });
            }

            if (badgesToAward.Count > 0)
                await _context.SaveChangesAsync();
        }

        /// <summary>Lấy tổng hợp thông tin gamification của user.</summary>
        public async Task<(UserStreak? streak, List<UserBadge> badges)> GetUserStatsAsync(int userId)
        {
            var streak = await _context.UserStreaks.FirstOrDefaultAsync(s => s.UserId == userId);
            var badges = await _context.UserBadges
                .Where(b => b.UserId == userId)
                .OrderBy(b => b.EarnedAt)
                .ToListAsync();

            return (streak, badges);
        }

        /// <summary>Tên và icon hiển thị cho từng badge code.</summary>
        public static (string Name, string Icon, string Color) GetBadgeInfo(string code) => code switch
        {
            "first_quiz"    => ("Bước Đầu", "bi-star-fill", "text-warning"),
            "perfect_score" => ("Hoàn Hảo", "bi-patch-check-fill", "text-success"),
            "streak_3"      => ("Chăm Chỉ", "bi-fire", "text-danger"),
            "streak_7"      => ("Kiên Trì", "bi-fire", "text-warning"),
            "streak_30"     => ("Huyền Thoại", "bi-trophy-fill", "text-warning"),
            "flashcard_10"  => ("Ghi Nhớ", "bi-card-heading", "text-info"),
            "quiz_master"   => ("Bậc Thầy", "bi-award-fill", "text-primary"),
            _               => ("Huy Hiệu", "bi-shield-check", "text-secondary")
        };
    }
}
