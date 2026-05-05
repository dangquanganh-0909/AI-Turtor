using AI_Turtor.Data;
using AI_Turtor.Models;
using Microsoft.EntityFrameworkCore;

namespace AI_Turtor.Services
{
    public class FlashcardService
    {
        private readonly ApplicationDbContext _context;

        public FlashcardService(ApplicationDbContext context)
        {
            _context = context;
        }

        /// <summary>Lấy danh sách thẻ đến hạn ôn tập hôm nay cho user.</summary>
        public async Task<List<Flashcard>> GetDueCardsAsync(int userId)
        {
            var now = DateTime.UtcNow;
            return await _context.Flashcards
                .Where(f => f.UserId == userId && f.NextReviewDate <= now)
                .OrderBy(f => f.NextReviewDate)
                .ToListAsync();
        }

        /// <summary>
        /// Cập nhật lịch ôn tập theo thuật toán SM-2.
        /// Rating: 0=Quên, 1=Rất Khó, 2=Khó, 3=Ổn, 4=Dễ, 5=Rất Dễ
        /// </summary>
        public async Task RateCardAsync(int flashcardId, int userId, int rating)
        {
            var card = await _context.Flashcards
                .FirstOrDefaultAsync(f => f.FlashcardId == flashcardId && f.UserId == userId);
            if (card == null) return;

            // SM-2 Algorithm
            if (rating >= 3)
            {
                // Trả lời đúng
                card.Interval = card.ReviewCount switch
                {
                    0 => 1,
                    1 => 6,
                    _ => (int)Math.Round(card.Interval * card.EaseFactor)
                };

                // Điều chỉnh EaseFactor (0.1 <= EF change)
                card.EaseFactor = Math.Max(1.3, 
                    card.EaseFactor + 0.1 - (5 - rating) * (0.08 + (5 - rating) * 0.02));
            }
            else
            {
                // Trả lời sai — reset về ngày mai
                card.Interval = 1;
                card.EaseFactor = Math.Max(1.3, card.EaseFactor - 0.2);
            }

            card.ReviewCount++;
            card.NextReviewDate = DateTime.UtcNow.AddDays(card.Interval);

            // Ghi lịch sử review
            _context.FlashcardReviews.Add(new FlashcardReview
            {
                FlashcardId = flashcardId,
                UserId = userId,
                Rating = rating,
                ReviewedAt = DateTime.UtcNow
            });

            await _context.SaveChangesAsync();
        }

        /// <summary>Tạo flashcards tự động từ nội dung document bằng AI.</summary>
        public List<(string Front, string Back)> ParseAiFlashcards(string aiResponse)
        {
            var result = new List<(string, string)>();
            var lines = aiResponse.Split('\n', StringSplitOptions.RemoveEmptyEntries);

            foreach (var line in lines)
            {
                // Format AI: "Q: câu hỏi | A: đáp án" hoặc "Khái niệm | Định nghĩa"
                var parts = line.Split('|');
                if (parts.Length >= 2)
                {
                    var front = parts[0].Replace("Q:", "").Replace("Câu hỏi:", "").Trim();
                    var back = parts[1].Replace("A:", "").Replace("Đáp án:", "").Trim();
                    if (!string.IsNullOrEmpty(front) && !string.IsNullOrEmpty(back))
                        result.Add((front, back));
                }
            }
            return result;
        }
    }
}
