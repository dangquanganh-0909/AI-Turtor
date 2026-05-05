namespace AI_Turtor.Models
{
    public class FlashcardReview
    {
        public int ReviewId { get; set; }
        public int FlashcardId { get; set; }
        public int UserId { get; set; }

        /// <summary>Rating: 0=Quên, 1=Rất Khó, 2=Khó, 3=Ổn, 4=Dễ, 5=Rất Dễ</summary>
        public int Rating { get; set; }
        public DateTime ReviewedAt { get; set; } = DateTime.UtcNow;

        // Navigation
        public Flashcard? Flashcard { get; set; }
        public User? User { get; set; }
    }
}
