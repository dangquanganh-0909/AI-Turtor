using AI_Turtor.Data;
using AI_Turtor.Models;
using AI_Turtor.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AI_Turtor.Controllers
{
    public class ChatController : Controller
    {
        private readonly IAiService _aiService;
        private readonly IDocumentService _documentService;
        private readonly IRagService _ragService;
        private readonly ApplicationDbContext _context;
        private readonly ILogger<ChatController> _logger;

        public ChatController(IAiService aiService, IDocumentService documentService, IRagService ragService, ApplicationDbContext context, ILogger<ChatController> logger)
        {
            _aiService = aiService;
            _documentService = documentService;
            _ragService = ragService;
            _context = context;
            _logger = logger;
        }

        [HttpGet]
        public IActionResult Index()
        {
            var token = HttpContext.Session.GetString("AuthToken");
            if (string.IsNullOrEmpty(token))
            {
                return RedirectToAction("Login", "Auth");
            }
            return View();
        }

        [HttpPost]
        [IgnoreAntiforgeryToken]
        public async Task<IActionResult> SendMessage(string message, int conversationId, int documentId = 0)
        {
            var token = HttpContext.Session.GetString("AuthToken");
            if (string.IsNullOrEmpty(token))
            {
                return Unauthorized();
            }

            try
            {
                var userIdStr = HttpContext.Session.GetString("UserId");
                if (string.IsNullOrEmpty(userIdStr) || !int.TryParse(userIdStr, out int userId))
                {
                    return BadRequest("User not found");
                }

                Conversation? conversation;
                if (conversationId <= 0)
                {
                    // Create new conversation
                    conversation = new Conversation
                    {
                        UserId = userId,
                        DocumentId = documentId > 0 ? documentId : (int?)null,
                        Title = message.Length > 30 ? message.Substring(0, 27) + "..." : message,
                        CreatedDate = DateTime.UtcNow,
                        UpdatedDate = DateTime.UtcNow
                    };
                    _context.Conversations.Add(conversation);
                    await _context.SaveChangesAsync();
                    conversationId = conversation.ConversationId;
                }
                else
                {
                    conversation = await _context.Conversations.FindAsync(conversationId);
                    if (conversation == null || conversation.UserId != userId)
                    {
                        return BadRequest("Conversation not found");
                    }
                    conversation.UpdatedDate = DateTime.UtcNow;
                }

                // Get document context specific to this conversation
                var contextChunks = new List<DocumentChunk>();

                // Nếu người dùng đang chọn tài liệu mới (documentId > 0)
                // cập nhật conversation ngay cả khi đã tồn tại
                if (documentId > 0 && !conversation.DocumentId.HasValue)
                {
                    conversation.DocumentId = documentId;
                    await _context.SaveChangesAsync();
                }

                // Get document ID from the conversation if it exists
                var documentIds = new List<int>();

                // Ưu tiên documentId được truyền vào (người dùng đang chọn)
                if (documentId > 0)
                {
                    documentIds.Add(documentId);
                }
                else if (conversation.DocumentId.HasValue)
                {
                    documentIds.Add(conversation.DocumentId.Value);
                }
                else
                {
                    // Fallback: Find documents linked to this conversation from chat history
                    documentIds = await _context.ChatHistories
                        .Where(ch => ch.ConversationId == conversationId && ch.DocumentId.HasValue)
                        .Select(ch => ch.DocumentId.Value)
                        .Distinct()
                        .ToListAsync();
                }

                _logger.LogInformation($"Found {documentIds.Count} documents for conversation {conversationId}");

                if (documentIds.Any())
                {
                    // Get relevant chunks from documents in this conversation
                    foreach (var docId in documentIds)
                    {
                        _logger.LogInformation($"Searching chunks for document {docId} with query: {message}");
                        var relevantChunks = await _ragService.FindRelevantChunksAsync(message, docId, 5);
                        _logger.LogInformation($"Found {relevantChunks?.Count ?? 0} relevant chunks for document {docId}");
                        
                        if (relevantChunks != null && relevantChunks.Any())
                        {
                            contextChunks.AddRange(relevantChunks);
                        }
                        else
                        {
                            // FALLBACK: Trực tiếp lấy 5 chunk đầu tiên nếu Embedding API lỗi hoặc không match
                            _logger.LogWarning($"Fallback: Load top chunks since Vector Search failed for Doc {docId}");
                            var rawChunks = await _context.DocumentChunks
                                .Where(dc => dc.DocumentId == docId)
                                .OrderBy(dc => dc.DocumentChunkId)
                                .Take(5)
                                .ToListAsync();
                            contextChunks.AddRange(rawChunks);
                        }
                    }
                }
                
                _logger.LogInformation($"Total context chunks: {contextChunks.Count}");

                // Get AI response
                var response = await _aiService.AskQuestionAsync(message, contextChunks);

                // Save chat history
                var chatHistory = new ChatHistory
                {
                    UserId = userId,
                    ConversationId = conversationId,
                    Question = message,
                    Answer = response,
                    CreatedDate = DateTime.UtcNow
                };
                _context.ChatHistories.Add(chatHistory);
                await _context.SaveChangesAsync();

                return Json(new { success = true, response = response, conversationId = conversationId });
            }
            catch (Exception ex)
            {
                return BadRequest(new { success = false, message = ex.Message });
            }
        }

        [HttpGet]
        [IgnoreAntiforgeryToken]
        public async Task<IActionResult> History()
        {
            var token = HttpContext.Session.GetString("AuthToken");
            if (string.IsNullOrEmpty(token))
            {
                return Unauthorized();
            }

            var userIdStr = HttpContext.Session.GetString("UserId");
            if (!int.TryParse(userIdStr, out int userId))
            {
                return Json(new List<object>());
            }

            var conversations = await _context.Conversations
                .Where(c => c.UserId == userId)
                .OrderByDescending(c => c.UpdatedDate)
                .Select(c => new
                {
                    c.ConversationId,
                    c.Title,
                    UpdatedDate = c.UpdatedDate.ToString("dd/MM/yyyy HH:mm")
                })
                .ToListAsync();

            return Json(conversations);
        }

        [HttpGet]
        [IgnoreAntiforgeryToken]
        public async Task<IActionResult> GetMessages(int conversationId)
        {
            var token = HttpContext.Session.GetString("AuthToken");
            if (string.IsNullOrEmpty(token))
            {
                return Unauthorized();
            }

            var userIdStr = HttpContext.Session.GetString("UserId");
            if (!int.TryParse(userIdStr, out int userId))
            {
                return Unauthorized();
            }

            var messages = await _context.ChatHistories
                .Where(m => m.ConversationId == conversationId && m.UserId == userId)
                .OrderBy(m => m.CreatedDate)
                .Select(m => new
                {
                    m.Question,
                    m.Answer,
                    CreatedDate = m.CreatedDate.ToString("dd/MM/yyyy HH:mm")
                })
                .ToListAsync();

            return Json(messages);
        }
        
        [HttpPost]
        [IgnoreAntiforgeryToken]
        public async Task<IActionResult> DeleteConversation(int id)
        {
            var token = HttpContext.Session.GetString("AuthToken");
            if (string.IsNullOrEmpty(token)) return Unauthorized();

            var userIdStr = HttpContext.Session.GetString("UserId");
            if (!int.TryParse(userIdStr, out int userId)) return Unauthorized();

            var conversation = await _context.Conversations
                .FirstOrDefaultAsync(c => c.ConversationId == id && c.UserId == userId);

            if (conversation != null)
            {
                _context.Conversations.Remove(conversation);
                await _context.SaveChangesAsync();
                return Json(new { success = true });
            }

            return Json(new { success = false, message = "Không tìm thấy cuộc trò chuyện" });
        }
    }
}
