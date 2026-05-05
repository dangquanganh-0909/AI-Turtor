namespace AI_Turtor.Models
{
    public class DocumentChunk
    {
        public required int DocumentChunkId { get; set; }
        public int DocumentId { get; set; }
        public string Content { get; set; } = string.Empty;
        public string? Embedding { get; set; } // JSON array of floats stored as string

        // Navigation properties
        public Document? Document { get; set; }
    }
}
