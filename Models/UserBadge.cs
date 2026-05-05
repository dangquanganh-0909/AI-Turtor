namespace AI_Turtor.Models
{
    public class UserBadge
    {
        public int BadgeId { get; set; }
        public int UserId { get; set; }

        /// <summary>Mã huy hiệu: first_quiz, perfect_score, streak_3, streak_7, streak_30, flashcard_10, quiz_master</summary>
        public string BadgeCode { get; set; } = string.Empty;
        public DateTime EarnedAt { get; set; } = DateTime.UtcNow;

        // Navigation
        public User? User { get; set; }
    }
}
