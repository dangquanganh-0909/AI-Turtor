using AI_Turtor.Data;
using AI_Turtor.Models;
using AI_Turtor.Services;
using Microsoft.AspNetCore.Mvc;

namespace AI_Turtor.Controllers
{
    public class DocumentsController : Controller
    {
        private readonly IDocumentService _documentService;
        private readonly IRagService _ragService;
        private readonly IAiService _aiService;
        private readonly ApplicationDbContext _context;
        private readonly ILogger<DocumentsController> _logger;

        public DocumentsController(IDocumentService documentService, IRagService ragService, IAiService aiService, ApplicationDbContext context, ILogger<DocumentsController> logger)
        {
            _documentService = documentService;
            _ragService = ragService;
            _aiService = aiService;
            _context = context;
            _logger = logger;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var token = HttpContext.Session.GetString("AuthToken");
            if (string.IsNullOrEmpty(token))
            {
                return RedirectToAction("Login", "Auth");
            }

            var userIdStr = HttpContext.Session.GetString("UserId");
            if (int.TryParse(userIdStr, out int userId))
            {
                ViewBag.UserRole = HttpContext.Session.GetString("Role") ?? "Basic";
                var documents = await _documentService.GetUserDocumentsAsync(userId);
                return View(documents ?? new List<Document>());
            }

            return View(new List<Document>());
        }

        [HttpPost]
        [IgnoreAntiforgeryToken]
        public async Task<IActionResult> Upload(string docTitle, IFormFile fileInput)
        {
            var token = HttpContext.Session.GetString("AuthToken");
            if (string.IsNullOrEmpty(token))
            {
                return Unauthorized();
            }

            var userIdStr = HttpContext.Session.GetString("UserId");
            if (!int.TryParse(userIdStr, out int userId))
            {
                return BadRequest(new { success = false, message = "User not found" });
            }

            try
            {
                if (fileInput == null || fileInput.Length == 0)
                {
                    return BadRequest(new { success = false, message = "No file provided" });
                }

                var role = HttpContext.Session.GetString("Role") ?? "Basic";
                long maxSize = role == "Basic" ? 10 * 1024 * 1024L : 30 * 1024 * 1024L;
                if (fileInput.Length > maxSize)
                {
                    return BadRequest(new { success = false, message = $"Kích thước file vượt quá giới hạn ({(maxSize / 1024 / 1024)}MB đối với {role})." });
                }

                _logger.LogInformation($"Starting file upload: {fileInput.FileName} for user {userId}");

                // Upload document
                var (success, message, document) = await _documentService.UploadDocumentAsync(fileInput, userId);
                
                if (!success)
                {
                    _logger.LogWarning($"Document upload failed: {message}");
                    return BadRequest(new { success = false, message = message });
                }

                _logger.LogInformation($"Document created: {document!.DocumentId}. FilePath: {document.FilePath}");

                // Extract text from the saved file on disk (not from the IFormFile stream)
                var text = await _documentService.ExtractTextFromFilePath(document!.FilePath);
                
                if (string.IsNullOrEmpty(text))
                {
                    _logger.LogWarning($"Text extraction returned empty for document {document.DocumentId}");
                    return Json(new { success = false, message = "Không thể trích xuất text từ file. File có thể bị hỏng." });
                }

                _logger.LogInformation($"Text extracted successfully. Length: {text.Length}");

                var chunkResult = await _ragService.ChunkAndEmbedDocumentAsync(document!.DocumentId, text, 500);
                if (!chunkResult)
                {
                    _logger.LogWarning($"ChunkAndEmbedDocumentAsync failed for document {document.DocumentId}");
                    return Json(new { success = false, message = "Không thể tạo chunks. Vui lòng thử lại." });
                }

                _logger.LogInformation($"File upload completed successfully for document {document.DocumentId}");

                // AI reads the document and creates a summary message automatically
                Conversation? conversation = null;
                try
                {
                    // Limit text length for AI summarization (to avoid token limits)
                    var textForSummary = text.Length > 10000 ? text.Substring(0, 10000) : text;
                    var summary = await _aiService.SummarizeDocumentAsync(textForSummary);

                    if (!string.IsNullOrEmpty(summary))
                    {
                        // Create or get existing conversation for this document
                        conversation = new Conversation
                        {
                            UserId = userId,
                            DocumentId = document.DocumentId,  // Link document to conversation
                            Title = fileInput.FileName,
                            CreatedDate = DateTime.UtcNow,
                            UpdatedDate = DateTime.UtcNow
                        };
                        _context.Conversations.Add(conversation);
                        await _context.SaveChangesAsync();

                        // Save AI's automatic summary message
                        var chatHistory = new ChatHistory
                        {
                            UserId = userId,
                            ConversationId = conversation.ConversationId,
                            DocumentId = document.DocumentId,
                            Question = $"[Tài liệu tải lên: {fileInput.FileName}]",
                            Answer = $"Tôi đã đọc tài liệu '{fileInput.FileName}' của bạn. Dưới đây là tóm tắt:\n\n{summary}",
                            CreatedDate = DateTime.UtcNow
                        };
                        _context.ChatHistories.Add(chatHistory);
                        await _context.SaveChangesAsync();

                        _logger.LogInformation($"AI summary created for document {document.DocumentId}");
                    }
                }
                catch (Exception aiEx)
                {
                    _logger.LogWarning($"AI summarization failed for document {document.DocumentId}: {aiEx.Message}");
                    // Don't fail the upload if AI summary fails - document is already saved
                }

                return Json(new { success = true, message = "Tài liệu tải lên thành công! AI đã đọc và phân tích tài liệu của bạn.", documentId = document.DocumentId, conversationId = conversation?.ConversationId });
            }
            catch (Exception ex)
            {
                _logger.LogError($"Upload error: {ex.Message}\n{ex.StackTrace}");
                return BadRequest(new { success = false, message = $"Lỗi: {ex.Message}" });
            }
        }

        [HttpPost]
        [IgnoreAntiforgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var token = HttpContext.Session.GetString("AuthToken");
            if (string.IsNullOrEmpty(token))
            {
                return Unauthorized();
            }

            var userIdStr = HttpContext.Session.GetString("UserId");
            if (!int.TryParse(userIdStr, out int userId))
            {
                return BadRequest(new { success = false, message = "Không thể xác định người dùng." });
            }

            try
            {
                var (success, message) = await _documentService.DeleteDocumentAsync(id, userId);
                if (success)
                    return Json(new { success = true, message });
                else
                    return BadRequest(new { success = false, message });
            }
            catch (Exception ex)
            {
                return BadRequest(new { success = false, message = ex.Message });
            }
        }

        [HttpGet]
        [IgnoreAntiforgeryToken]
        public async Task<IActionResult> GetUserDocuments()
        {
            var token = HttpContext.Session.GetString("AuthToken");
            if (string.IsNullOrEmpty(token))
                return Unauthorized();

            var userIdStr = HttpContext.Session.GetString("UserId");
            if (!int.TryParse(userIdStr, out int userId))
                return Json(new List<object>());

            var documents = await _documentService.GetUserDocumentsAsync(userId);
            var result = documents.Select(d => new { d.DocumentId, d.FileName, d.UploadDate });
            return Json(result);
        }

        [HttpGet]
        [IgnoreAntiforgeryToken]
        public async Task<IActionResult> ViewContent(int id)
        {
            var token = HttpContext.Session.GetString("AuthToken");
            if (string.IsNullOrEmpty(token))
            {
                return Unauthorized();
            }

            var userIdStr = HttpContext.Session.GetString("UserId");
            if (!int.TryParse(userIdStr, out int userId))
            {
                return BadRequest(new { success = false, message = "Không thể xác định người dùng." });
            }

            var (success, content, fileName) = await _documentService.GetDocumentContentAsync(id, userId);
            if (success)
                return Json(new { success = true, content, fileName });
            else
                return BadRequest(new { success = false, message = content });
        }

        [HttpPost]
        [IgnoreAntiforgeryToken]
        public async Task<IActionResult> Summarize(int id)
        {
            var token = HttpContext.Session.GetString("AuthToken");
            if (string.IsNullOrEmpty(token))
            {
                return Unauthorized();
            }

            var userIdStr = HttpContext.Session.GetString("UserId");
            if (!int.TryParse(userIdStr, out int userId))
            {
                return BadRequest(new { success = false, message = "Không thể xác định người dùng." });
            }

            try
            {
                var (success, content, _) = await _documentService.GetDocumentContentAsync(id, userId);
                if (!success)
                {
                    return BadRequest(new { success = false, message = content });
                }

                // AI Service to summarize
                var summary = await _aiService.SummarizeDocumentAsync(content);
                return Json(new { success = true, summary = summary });
            }
            catch (Exception ex)
            {
                return BadRequest(new { success = false, message = ex.Message });
            }
        }

        [HttpPost]
        [IgnoreAntiforgeryToken]
        public async Task<IActionResult> ExtractChapters(int id)
        {
            var token = HttpContext.Session.GetString("AuthToken");
            if (string.IsNullOrEmpty(token)) return Unauthorized();

            var userIdStr = HttpContext.Session.GetString("UserId");
            if (!int.TryParse(userIdStr, out int userId)) return BadRequest(new { success = false, message = "Không thể xác định người dùng." });

            try
            {
                var (success, content, _) = await _documentService.GetDocumentContentAsync(id, userId);
                if (!success) return BadRequest(new { success = false, message = content });

                // Hạn chế content length để tránh token limit của Gemini khi extract chapters
                if (content.Length > 25000) content = content.Substring(0, 25000);

                var chapters = await _aiService.ExtractChaptersAsync(content);
                return Json(new { success = true, chapters = chapters });
            }
            catch (Exception ex)
            {
                return BadRequest(new { success = false, message = "Lỗi trích xuất chương: " + ex.Message });
            }
        }
    }
}
