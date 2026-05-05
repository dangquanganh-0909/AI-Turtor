namespace AI_Turtor.Models
{
    public class User
    {
        public int UserId { get; set; }
        public string Username { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string PasswordHash { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public string Role { get; set; } = "Basic";
        public DateTime? ActiveRoleExpiration { get; set; } // Hạn dùng cho thẻ UserActive
        public bool IsBanned { get; set; } = false;
        public decimal Balance { get; set; } = 0; // Số dư tài khoản
        public string? AvatarUrl { get; set; } // Phụ trách ảnh đại diện

        // Navigation properties
        public ICollection<Document> Documents { get; set; } = new List<Document>();
        public ICollection<ChatHistory> ChatHistories { get; set; } = new List<ChatHistory>();
        public ICollection<QuizResult> QuizResults { get; set; } = new List<QuizResult>();
        public ICollection<Conversation> Conversations { get; set; } = new List<Conversation>();
        public ICollection<Transaction> Transactions { get; set; } = new List<Transaction>();
    }
}
