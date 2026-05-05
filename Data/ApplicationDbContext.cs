using Microsoft.EntityFrameworkCore;
using AI_Turtor.Models;

namespace AI_Turtor.Data
{
    public class ApplicationDbContext : DbContext
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options)
        {
        }

        public DbSet<User> Users { get; set; } = null!;
        public DbSet<Document> Documents { get; set; } = null!;
        public DbSet<DocumentChunk> DocumentChunks { get; set; } = null!;
        public DbSet<ChatHistory> ChatHistories { get; set; } = null!;
        public DbSet<Quiz> Quizzes { get; set; } = null!;
        public DbSet<Question> Questions { get; set; } = null!;
        public DbSet<QuizResult> QuizResults { get; set; } = null!;
        public DbSet<Conversation> Conversations { get; set; } = null!;
        public DbSet<Flashcard> Flashcards { get; set; } = null!;
        public DbSet<FlashcardReview> FlashcardReviews { get; set; } = null!;
        public DbSet<UserStreak> UserStreaks { get; set; } = null!;
        public DbSet<UserBadge> UserBadges { get; set; } = null!;
        public DbSet<Transaction> Transactions { get; set; } = null!;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // User configuration
            modelBuilder.Entity<User>()
                .HasKey(u => u.UserId);
            modelBuilder.Entity<User>()
                .HasIndex(u => u.Email)
                .IsUnique();
            modelBuilder.Entity<User>()
                .HasIndex(u => u.Username)
                .IsUnique();

            // Seed Admin User
            // Base64 SHA256 of "admin123" is "JGl25bVBBBW96Qi9Te4V37Fnqchz/Eu4qB9vKrRIqRg="
            modelBuilder.Entity<User>().HasData(new User
            {
                UserId = 999,
                Username = "admin",
                Email = "admin@gmail.com",
                PasswordHash = "JGl25bVBBBW96Qi9Te4V37Fnqchz/Eu4qB9vKrRIqRg=", // admin123
                Role = "Admin",
                IsBanned = false,
                CreatedAt = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc)
            });

            // Conversation configuration
            modelBuilder.Entity<Conversation>()
                .HasKey(c => c.ConversationId);
            modelBuilder.Entity<Conversation>()
                .HasOne(c => c.User)
                .WithMany(u => u.Conversations)
                .HasForeignKey(c => c.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            // ChatHistory configuration
            modelBuilder.Entity<ChatHistory>()
                .HasKey(ch => ch.ChatId);
            modelBuilder.Entity<ChatHistory>()
                .HasOne(ch => ch.Conversation)
                .WithMany(c => c.Messages)
                .HasForeignKey(ch => ch.ConversationId)
                .OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<ChatHistory>()
                .HasOne(ch => ch.User)
                .WithMany(u => u.ChatHistories)
                .HasForeignKey(ch => ch.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            // Document configuration
            modelBuilder.Entity<Document>()
                .HasKey(d => d.DocumentId);
            modelBuilder.Entity<Document>()
                .HasOne(d => d.User)
                .WithMany(u => u.Documents)
                .HasForeignKey(d => d.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            // DocumentChunk configuration
            modelBuilder.Entity<DocumentChunk>()
                .HasKey(dc => dc.DocumentChunkId);
            modelBuilder.Entity<DocumentChunk>()
                .HasOne(dc => dc.Document)
                .WithMany(d => d.Chunks)
                .HasForeignKey(dc => dc.DocumentId)
                .OnDelete(DeleteBehavior.Cascade);

            // ChatHistory configuration
            modelBuilder.Entity<ChatHistory>()
                .HasKey(ch => ch.ChatId);
            modelBuilder.Entity<ChatHistory>()
                .HasOne(ch => ch.User)
                .WithMany(u => u.ChatHistories)
                .HasForeignKey(ch => ch.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<ChatHistory>()
                .HasOne(ch => ch.Document)
                .WithMany()
                .HasForeignKey(ch => ch.DocumentId)
                .OnDelete(DeleteBehavior.SetNull);

            // Quiz configuration
            modelBuilder.Entity<Quiz>()
                .HasKey(q => q.QuizId);
            modelBuilder.Entity<Quiz>()
                .HasOne(q => q.Document)
                .WithMany(d => d.Quizzes)
                .HasForeignKey(q => q.DocumentId)
                .OnDelete(DeleteBehavior.Cascade);

            // Conversation -> Document: SetNull khi xóa document
            modelBuilder.Entity<Conversation>()
                .HasOne(c => c.Document)
                .WithMany(d => d.Conversations)
                .HasForeignKey(c => c.DocumentId)
                .OnDelete(DeleteBehavior.SetNull);

            // Question configuration
            modelBuilder.Entity<Question>()
                .HasKey(q => q.QuestionId);
            modelBuilder.Entity<Question>()
                .HasOne(q => q.Quiz)
                .WithMany(q => q.Questions)
                .HasForeignKey(q => q.QuizId)
                .OnDelete(DeleteBehavior.Cascade);

            // QuizResult configuration
            modelBuilder.Entity<QuizResult>()
                .HasKey(qr => qr.ResultId);
            modelBuilder.Entity<QuizResult>()
                .HasOne(qr => qr.User)
                .WithMany(u => u.QuizResults)
                .HasForeignKey(qr => qr.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<QuizResult>()
                .HasOne(qr => qr.Quiz)
                .WithMany(q => q.Results)
                .HasForeignKey(qr => qr.QuizId)
                .OnDelete(DeleteBehavior.Cascade);

            // Flashcard configuration
            modelBuilder.Entity<Flashcard>()
                .HasKey(f => f.FlashcardId);
            modelBuilder.Entity<Flashcard>()
                .HasOne(f => f.User)
                .WithMany()
                .HasForeignKey(f => f.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<Flashcard>()
                .HasOne(f => f.Document)
                .WithMany()
                .HasForeignKey(f => f.DocumentId)
                .OnDelete(DeleteBehavior.SetNull);

            // FlashcardReview configuration
            modelBuilder.Entity<FlashcardReview>()
                .HasKey(fr => fr.ReviewId);
            modelBuilder.Entity<FlashcardReview>()
                .HasOne(fr => fr.Flashcard)
                .WithMany(f => f.Reviews)
                .HasForeignKey(fr => fr.FlashcardId)
                .OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<FlashcardReview>()
                .HasOne(fr => fr.User)
                .WithMany()
                .HasForeignKey(fr => fr.UserId)
                .OnDelete(DeleteBehavior.NoAction);

            // UserStreak configuration
            modelBuilder.Entity<UserStreak>()
                .HasKey(s => s.StreakId);
            modelBuilder.Entity<UserStreak>()
                .HasOne(s => s.User)
                .WithMany()
                .HasForeignKey(s => s.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<UserStreak>()
                .HasIndex(s => s.UserId)
                .IsUnique(); // 1 user = 1 streak record

            // UserBadge configuration
            modelBuilder.Entity<UserBadge>()
                .HasKey(b => b.BadgeId);
            modelBuilder.Entity<UserBadge>()
                .HasOne(b => b.User)
                .WithMany()
                .HasForeignKey(b => b.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            // Transaction configuration
            modelBuilder.Entity<Transaction>()
                .HasKey(t => t.TransactionId);
            modelBuilder.Entity<Transaction>()
                .HasOne(t => t.User)
                .WithMany(u => u.Transactions)
                .HasForeignKey(t => t.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
