namespace AI_Turtor.Models
{
    public class ChatHistory
    {
        public int ChatId { get; set; }
        public int UserId { get; set; }
        public int ConversationId { get; set; }
        public int? DocumentId { get; set; }
        public string Question { get; set; } = string.Empty;
        public string Answer { get; set; } = string.Empty;
        public DateTime CreatedDate { get; set; } = DateTime.UtcNow;

        // Navigation properties
        public User? User { get; set; }
        public Conversation? Conversation { get; set; }
        public Document? Document { get; set; }
    }
}
