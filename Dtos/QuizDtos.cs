namespace AI_Turtor.Dtos
{
    public class QuestionDto
    {
        public int QuestionId { get; set; }
        public string Content { get; set; } = string.Empty;
        public string OptionA { get; set; } = string.Empty;
        public string OptionB { get; set; } = string.Empty;
        public string OptionC { get; set; } = string.Empty;
        public string OptionD { get; set; } = string.Empty;
    }

    public class QuizDto
    {
        public int QuizId { get; set; }
        public string Title { get; set; } = string.Empty;
        public DateTime CreatedDate { get; set; }
        public List<QuestionDto> Questions { get; set; } = new();
    }

    public class QuizGenerateRequest
    {
        public int DocumentId { get; set; }
        public string Title { get; set; } = string.Empty;
        public int NumberOfQuestions { get; set; } = 5;
    }

    public class QuizGenerateResponse
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public QuizDto? Quiz { get; set; }
    }

    public class QuizSubmitRequest
    {
        public int QuizId { get; set; }
        public Dictionary<int, string> Answers { get; set; } = new(); // QuestionId -> Answer (A,B,C,D)
    }

    public class QuizResultDto
    {
        public int ResultId { get; set; }
        public int Score { get; set; }
        public int TotalQuestions { get; set; }
        public float Percentage { get; set; }
        public DateTime CompletedDate { get; set; }
    }
}
