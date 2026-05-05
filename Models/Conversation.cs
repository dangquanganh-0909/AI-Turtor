namespace AI_Turtor.Models
{
    public class Conversation
    {
        public int ConversationId { get; set; }
        public int UserId { get; set; }
        public int? DocumentId { get; set; }  // Link to the primary document if this conversation is about a document
        public string Title { get; set; } = "Cuộc trò chuyện mới";
        public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedDate { get; set; } = DateTime.UtcNow;

        // Navigation properties
        public User? User { get; set; }
        public Document? Document { get; set; }
        public ICollection<ChatHistory> Messages { get; set; } = new List<ChatHistory>();
    }
}
