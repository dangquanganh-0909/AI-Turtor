namespace AI_Turtor.Models
{
    public class Flashcard
    {
        public int FlashcardId { get; set; }
        public int UserId { get; set; }
        public int? DocumentId { get; set; }

        public string Front { get; set; } = string.Empty; // Câu hỏi / Từ khóa
        public string Back { get; set; } = string.Empty;  // Đáp án / Định nghĩa

        // SM-2 Algorithm fields
        public double EaseFactor { get; set; } = 2.5;    // Độ dễ (2.5 mặc định)
        public int Interval { get; set; } = 1;            // Số ngày đến lần ôn tiếp
        public int ReviewCount { get; set; } = 0;
        public DateTime NextReviewDate { get; set; } = DateTime.UtcNow;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        // Navigation
        public User? User { get; set; }
        public Document? Document { get; set; }
        public ICollection<FlashcardReview> Reviews { get; set; } = new List<FlashcardReview>();
    }
}
