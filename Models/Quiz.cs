namespace AI_Turtor.Models
{
    public class Quiz
    {
        public int QuizId { get; set; }
        public int DocumentId { get; set; }
        public int UserId { get; set; }
        public string Title { get; set; } = string.Empty;
        public DateTime CreatedDate { get; set; } = DateTime.UtcNow;

        // Navigation properties
        public Document? Document { get; set; }
        public User? User { get; set; }
        public ICollection<Question> Questions { get; set; } = new List<Question>();
        public ICollection<QuizResult> Results { get; set; } = new List<QuizResult>();
    }
}
