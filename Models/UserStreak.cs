namespace AI_Turtor.Models
{
    public class UserStreak
    {
        public int StreakId { get; set; }
        public int UserId { get; set; }

        public int CurrentStreak { get; set; } = 0;    // Chuỗi hiện tại (ngày)
        public int LongestStreak { get; set; } = 0;    // Chuỗi dài nhất
        public int TotalXp { get; set; } = 0;          // Tổng điểm kinh nghiệm
        public DateTime? LastActivityDate { get; set; } // Ngày hoạt động cuối (UTC)

        // Navigation
        public User? User { get; set; }
    }
}
