namespace AI_Turtor.Dtos
{
    public class ChatRequest
    {
        public string Question { get; set; } = string.Empty;
        public int? DocumentId { get; set; }
    }

    public class ChatResponse
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public string? Answer { get; set; }
        public int? ChatHistoryId { get; set; }
    }

    public class ChatHistoryDto
    {
        public int ChatId { get; set; }
        public string Question { get; set; } = string.Empty;
        public string Answer { get; set; } = string.Empty;
        public DateTime CreatedDate { get; set; }
    }
}
