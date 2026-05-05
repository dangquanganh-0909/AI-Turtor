using AI_Turtor.Data;
using AI_Turtor.Models;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;
using System.Text;

namespace AI_Turtor.Services
{
    public interface IRagService
    {
        Task<string> GenerateEmbeddingAsync(string text);
        Task<List<DocumentChunk>> FindRelevantChunksAsync(string query, int documentId, int topK = 5);
        Task<bool> ChunkAndEmbedDocumentAsync(int documentId, string text, int chunkSize = 500);
    }

    public class RagService : IRagService
    {
        private readonly ApplicationDbContext _context;
        private readonly IConfiguration _configuration;
        private readonly HttpClient _httpClient;
        private readonly ILogger<RagService> _logger;

        public RagService(ApplicationDbContext context, IConfiguration configuration, ILogger<RagService> logger)
        {
            _context = context;
            _configuration = configuration;
            _httpClient = new HttpClient();
            _logger = logger;
        }

        public async Task<string> GenerateEmbeddingAsync(string text)
        {
            try
            {
                if (string.IsNullOrEmpty(text))
                    return string.Empty;

                var apiKey = _configuration["GoogleAI:ApiKey"];
                if (string.IsNullOrEmpty(apiKey))
                {
                    _logger.LogWarning("GoogleAI:ApiKey is not configured");
                    return string.Empty;
                }

                var url = $"https://generativelanguage.googleapis.com/v1beta/models/text-embedding-004:embedContent?key={apiKey}";

                var requestBody = new
                {
                    model = "models/text-embedding-004",
                    content = new
                    {
                        parts = new[] { new { text = text } }
                    }
                };

                var content = new StringContent(
                    JsonConvert.SerializeObject(requestBody),
                    Encoding.UTF8,
                    "application/json");

                var response = await _httpClient.PostAsync(url, content);

                if (!response.IsSuccessStatusCode)
                {
                    var errorContent = await response.Content.ReadAsStringAsync();
                    _logger.LogWarning($"Embedding API error. Status: {response.StatusCode}. Content: {errorContent}");
                    return string.Empty;
                }

                var responseContent = await response.Content.ReadAsStringAsync();
                var jsonResponse = JsonConvert.DeserializeObject<dynamic>(responseContent);

                if (jsonResponse?.embedding?.values != null)
                {
                    // Chuyển mảng float thành chuỗi phân tách bằng dấu phẩy
                    var values = jsonResponse.embedding.values.ToObject<List<float>>();
                    return string.Join(",", values);
                }

                _logger.LogWarning("No embedding values in API response");
                return string.Empty;
            }
            catch (Exception ex)
            {
                _logger.LogError($"GenerateEmbeddingAsync error: {ex.Message}");
                return string.Empty;
            }
        }

        private float CalculateCosineSimilarity(float[] vectorA, float[] vectorB)
        {
            if (vectorA.Length != vectorB.Length) return 0;

            float dotProduct = 0;
            float magnitudeA = 0;
            float magnitudeB = 0;

            for (int i = 0; i < vectorA.Length; i++)
            {
                dotProduct += vectorA[i] * vectorB[i];
                magnitudeA += vectorA[i] * vectorA[i];
                magnitudeB += vectorB[i] * vectorB[i];
            }

            magnitudeA = (float)Math.Sqrt(magnitudeA);
            magnitudeB = (float)Math.Sqrt(magnitudeB);

            if (magnitudeA == 0 || magnitudeB == 0) return 0;

            return dotProduct / (magnitudeA * magnitudeB);
        }

        public async Task<List<DocumentChunk>> FindRelevantChunksAsync(string query, int documentId, int topK = 5)
        {
            try
            {
                var queryEmbeddingStr = await GenerateEmbeddingAsync(query);
                if (string.IsNullOrEmpty(queryEmbeddingStr))
                {
                    _logger.LogWarning($"Failed to generate embedding for query: {query}");
                    return new List<DocumentChunk>();
                }

                var queryVector = queryEmbeddingStr.Split(',').Select(float.Parse).ToArray();

                var allChunks = await _context.DocumentChunks
                    .Where(dc => dc.DocumentId == documentId && dc.Embedding != null)
                    .ToListAsync();

                _logger.LogInformation($"Found {allChunks.Count} chunks for document {documentId}");

                // Tính Cosine Similarity in-memory
                var chunkScores = new List<(DocumentChunk Chunk, float Score)>();

                foreach (var chunk in allChunks)
                {
                    if (string.IsNullOrEmpty(chunk.Embedding)) 
                    {
                        _logger.LogDebug($"Skipping chunk {chunk.DocumentChunkId} due to empty embedding");
                        continue;
                    }

                    var chunkVector = chunk.Embedding.Split(',').Select(float.Parse).ToArray();
                    var score = CalculateCosineSimilarity(queryVector, chunkVector);
                    chunkScores.Add((chunk, score));
                }

                // Sắp xếp giảm dần theo điểm số (score) và lấy Top K
                var topChunks = chunkScores
                    .OrderByDescending(x => x.Score)
                    .Take(topK)
                    .Select(x => x.Chunk)
                    .ToList();

                _logger.LogInformation($"Returning {topChunks.Count} relevant chunks for query");
                return topChunks;
            }
            catch (Exception ex)
            {
                _logger.LogError($"FindRelevantChunksAsync error: {ex.Message}");
                return new List<DocumentChunk>();
            }
        }

        public async Task<bool> ChunkAndEmbedDocumentAsync(int documentId, string text, int chunkSize = 500)
        {
            try
            {
                _logger.LogInformation($"Starting ChunkAndEmbedDocumentAsync for document {documentId}. Text length: {text.Length}");

                var words = text.Split(new[] { ' ', '\n', '\r', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                _logger.LogInformation($"Text split into {words.Length} words");

                var chunks = new List<DocumentChunk>();
                var currentChunk = new StringBuilder();
                int wordCount = 0;

                foreach (var word in words)
                {
                    currentChunk.Append(word + " ");
                    wordCount++;

                    if (wordCount >= chunkSize)
                    {
                        var chunkContent = currentChunk.ToString().Trim();
                        if (!string.IsNullOrEmpty(chunkContent))
                        {
                            var embedding = await GenerateEmbeddingAsync(chunkContent);
                            chunks.Add(new DocumentChunk
                            {
                                DocumentChunkId = 0, // Required member, will be set by the database if identity/auto-increment
                                DocumentId = documentId,
                                Content = chunkContent,
                                Embedding = embedding
                            });
                        }
                        currentChunk.Clear();
                        wordCount = 0;
                    }
                }

                // Add remaining chunk
                if (currentChunk.Length > 0)
                {
                    var chunkContent = currentChunk.ToString().Trim();
                    if (!string.IsNullOrEmpty(chunkContent))
                    {
                        var embedding = await GenerateEmbeddingAsync(chunkContent);
                        chunks.Add(new DocumentChunk
                        {
                            DocumentChunkId = 0, // Required member, will be set by the database if identity/auto-increment
                            DocumentId = documentId,
                            Content = chunkContent,
                            Embedding = embedding
                        });
                    }
                }

                if (chunks.Count > 0)
                {
                    _logger.LogInformation($"Saving {chunks.Count} chunks for document {documentId}");
                    _context.DocumentChunks.AddRange(chunks);
                    await _context.SaveChangesAsync();
                    _logger.LogInformation($"Chunks saved successfully");
                }
                else
                {
                    _logger.LogWarning($"No chunks created for document {documentId}");
                }
                
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError($"ChunkAndEmbedDocumentAsync error: {ex.Message}\n{ex.StackTrace}");
                return false;
            }
        }
    }
}
