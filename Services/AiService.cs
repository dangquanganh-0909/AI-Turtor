using AI_Turtor.Data;
using AI_Turtor.Models;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;

namespace AI_Turtor.Services
{
    public class AiQuestionDto
    {
        [JsonProperty("content")]
        public string Content { get; set; } = string.Empty;
        
        [JsonProperty("optionA")]
        public string OptionA { get; set; } = string.Empty;
        
        [JsonProperty("optionB")]
        public string OptionB { get; set; } = string.Empty;
        
        [JsonProperty("optionC")]
        public string OptionC { get; set; } = string.Empty;
        
        [JsonProperty("optionD")]
        public string OptionD { get; set; } = string.Empty;
        
        [JsonProperty("correctAnswer")]
        public string CorrectAnswer { get; set; } = string.Empty;
    }

    public interface IAiService
    {
        Task<string> AskQuestionAsync(string question, List<DocumentChunk> context);
        Task<List<string>> ExtractChaptersAsync(string documentContent);
        Task<AiQuestionDto[]> GenerateQuizQuestionsAsync(string documentContent, int numberOfQuestions = 5, string chapterName = "");
        Task<string> SummarizeDocumentAsync(string documentContent);
    }

    public class AiService : IAiService
    {
        private readonly IConfiguration _configuration;
        private readonly HttpClient _httpClient;

        public AiService(IConfiguration configuration)
        {
            _configuration = configuration;
            _httpClient = new HttpClient();
        }

        public async Task<string> AskQuestionAsync(string question, List<DocumentChunk> context)
        {
            try
            {
                string prompt;
                if (context != null && context.Any())
                {
                    var contextText = string.Join("\n\n", context.Select(c => c.Content));
                    prompt = $@"Bạn là một gia sư AI thông minh, thân thiện và nhiệt tình. Dưới đây là tài liệu học tập của học sinh:

---
{contextText}
---

Câu hỏi: {question}

Hướng dẫn trả lời:
- Nếu câu hỏi liên quan đến nội dung tài liệu, hãy ưu tiên sử dụng thông tin từ tài liệu và trích dẫn rõ ràng.
- Nếu câu hỏi không liên quan đến tài liệu hoặc cần kiến thức bổ sung, hãy trả lời dựa trên kiến thức tổng quát của bạn.
- Trả lời bằng ngôn ngữ mà học sinh sử dụng (Tiếng Việt hoặc Tiếng Anh).
- Giải thích rõ ràng, dễ hiểu, phù hợp với học sinh.";
                }
                else
                {
                    prompt = $@"Bạn là một gia sư AI thông minh, thân thiện và nhiệt tình. Học sinh chưa tải lên tài liệu nào.

Câu hỏi: {question}

Hãy trả lời câu hỏi này dựa trên kiến thức của bạn với tư cách là một gia sư. Trả lời rõ ràng, dễ hiểu và hữu ích. Trả lời bằng ngôn ngữ mà học sinh sử dụng (Tiếng Việt hoặc Tiếng Anh).";
                }

                return await CallGeminiApiAsync(prompt);
            }
            catch (Exception ex)
            {
                return $"Lỗi: {ex.Message}";
            }
        }

        public async Task<List<string>> ExtractChaptersAsync(string documentContent)
        {
            try
            {
                var prompt = $@"Phân tích tài liệu dưới đây và trích xuất danh sách các Tên Chương, Đề mục lớn hoặc các Phần chính của tài liệu.
Chỉ trả về danh sách dưới dạng một mảng các chuỗi JSON hợp lệ (ví dụ: [""Chương 1: Mở đầu"", ""Chương 2: Cơ sở lý thuyết""]). Không giải thích thêm. Nếu tài liệu quá ngắn không có chương, hãy trả về [""Toàn bộ tài liệu""].

Document:
{documentContent}";

                var response = await CallGeminiApiAsync(prompt);
                
                try
                {
                    if (response.StartsWith("```json", StringComparison.OrdinalIgnoreCase))
                    {
                        response = response.Substring(7);
                        if (response.EndsWith("```")) response = response.Substring(0, response.Length - 3);
                    }
                    else if (response.StartsWith("```", StringComparison.OrdinalIgnoreCase))
                    {
                        response = response.Substring(3);
                        if (response.EndsWith("```")) response = response.Substring(0, response.Length - 3);
                    }
                    response = response.Trim();

                    var chapters = JsonConvert.DeserializeObject<List<string>>(response);
                    if (chapters == null || !chapters.Any())
                        return new List<string> { "Toàn bộ tài liệu" };
                        
                    return chapters;
                }
                catch
                {
                    return new List<string> { "Toàn bộ tài liệu" };
                }
            }
            catch (Exception ex)
            {
                return new List<string> { "Lỗi trích xuất chương: " + ex.Message };
            }
        }

        public async Task<AiQuestionDto[]> GenerateQuizQuestionsAsync(string documentContent, int numberOfQuestions = 5, string chapterName = "")
        {
            try
            {
                string focusInstruction = string.IsNullOrEmpty(chapterName) || chapterName == "Toàn bộ tài liệu"
                    ? "the following document content"
                    : $"the content related strictly to '{chapterName}' from the following document";

                var prompt = $@"Based on {focusInstruction}, generate {numberOfQuestions} multiple choice questions in JSON format.

Document:
{documentContent}

Generate JSON output with this structure:
[
  {{
    ""content"": ""Question text"",
    ""optionA"": ""Option A"",
    ""optionB"": ""Option B"",
    ""optionC"": ""Option C"",
    ""optionD"": ""Option D"",
    ""correctAnswer"": ""A"" or ""B"" or ""C"" or ""D""
  }}
]

Only return valid JSON, no additional text.";

                var response = await CallGeminiApiAsync(prompt);
                
                // Try to parse JSON response
                try
                {
                    // Clean up markdown block if API returns wrapped JSON
                    if (response.StartsWith("```json", StringComparison.OrdinalIgnoreCase))
                    {
                        response = response.Substring(7);
                        if (response.EndsWith("```"))
                        {
                            response = response.Substring(0, response.Length - 3);
                        }
                    }
                    response = response.Trim();

                    var questions = JsonConvert.DeserializeObject<AiQuestionDto[]>(response) ?? Array.Empty<AiQuestionDto>();
                    return questions;
                }
                catch
                {
                    // If JSON parsing fails, return empty array
                    return Array.Empty<AiQuestionDto>();
                }
            }
            catch (Exception)
            {
                return Array.Empty<AiQuestionDto>();
            }
        }

        public async Task<string> SummarizeDocumentAsync(string documentContent)
        {
            try
            {
                var prompt = $@"Vui lòng cung cấp một bản tóm tắt ngắn gọn cho tài liệu sau đây bằng Tiếng Việt. Bản tóm tắt nên dài khoảng 3-5 đoạn văn.

Tài liệu:
{documentContent}";

                return await CallGeminiApiAsync(prompt);
            }
            catch (Exception ex)
            {
                return $"Error: {ex.Message}";
            }
        }

        private async Task<string> CallGeminiApiAsync(string prompt)
        {
            try
            {
                var apiKey = _configuration["GoogleAI:ApiKey"];
                if (string.IsNullOrEmpty(apiKey))
                    return "Google AI API key is not configured.";

                var url = $"https://generativelanguage.googleapis.com/v1beta/models/gemini-2.0-flash:generateContent?key={apiKey}";
                
                var request = new
                {
                    contents = new[]
                    {
                        new
                        {
                            parts = new[] { new { text = prompt } }
                        }
                    }
                };

                var content = new StringContent(
                    JsonConvert.SerializeObject(request),
                    System.Text.Encoding.UTF8,
                    "application/json");

                var response = await _httpClient.PostAsync(url, content);
                
                if (!response.IsSuccessStatusCode)
                    return $"API Error: {response.StatusCode}";

                var responseContent = await response.Content.ReadAsStringAsync();
                var jsonResponse = JsonConvert.DeserializeObject<dynamic>(responseContent);
                
                if (jsonResponse != null && jsonResponse.candidates != null && jsonResponse.candidates.Count > 0)
                {
                    var text = jsonResponse.candidates[0]?.content?.parts?[0]?.text;
                    return text?.ToString() ?? "No response generated";
                }

                return "No valid response from API";
            }
            catch (Exception ex)
            {
                return $"Error calling AI API: {ex.Message}";
            }
        }
    }
}
