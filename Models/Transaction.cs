using System.ComponentModel.DataAnnotations;

namespace AI_Turtor.Models
{
    public enum TransactionType
    {
        Deposit, // Nạp tiền (Admin hoặc Chuyển khoản)
        Payment  // Thanh toán (Mua gói)
    }

    public enum TransactionStatus
    {
        Pending,
        Completed,
        Failed
    }

    public class Transaction
    {
        [Key]
        public int TransactionId { get; set; }
        
        [Required]
        public int UserId { get; set; }
        
        [Required]
        public decimal Amount { get; set; }
        
        [Required]
        public TransactionType Type { get; set; }
        
        public string? PlanName { get; set; } // Nếu là thanh toán gói (VD: "Gói 1 Tháng")
        
        [Required]
        public TransactionStatus Status { get; set; } = TransactionStatus.Pending;
        
        [Required]
        [StringLength(50)]
        public string TransactionCode { get; set; } = string.Empty; // Mã duy nhất định danh giao dịch
        
        public string? Description { get; set; }
        
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? CompletedAt { get; set; }

        // Navigation property
        public User User { get; set; } = null!;
    }
}
