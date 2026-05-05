namespace AI_Turtor.Dtos
{
    public class DocumentDto
    {
        public int DocumentId { get; set; }
        public string FileName { get; set; } = string.Empty;
        public DateTime UploadDate { get; set; }
    }

    public class DocumentUploadResponse
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public DocumentDto? Document { get; set; }
    }
}
