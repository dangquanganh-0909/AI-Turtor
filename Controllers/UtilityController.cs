using AI_Turtor.Services;
using AI_Turtor.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;

namespace AI_Turtor.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class UtilityController : ControllerBase
    {
        private readonly IAiService _aiService;
        private readonly IDocumentService _documentService;
        private readonly ApplicationDbContext _context;

        public UtilityController(IAiService aiService, IDocumentService documentService, ApplicationDbContext context)
        {
            _aiService = aiService;
            _documentService = documentService;
            _context = context;
        }

        private int GetUserId()
        {
            return int.Parse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "0");
        }

        [HttpPost("summarize/{documentId}")]
        public async Task<IActionResult> SummarizeDocument(int documentId)
        {
            var userId = GetUserId();

            // Verify user owns the document
            var document = await _context.Documents
                .FirstOrDefaultAsync(d => d.DocumentId == documentId && d.UserId == userId);

            if (document == null)
                return Unauthorized(new { message = "You don't have access to this document" });

            try
            {
                // Get document chunks
                var chunks = await _documentService.GetDocumentChunksAsync(documentId);
                var documentContent = string.Join("\n\n", chunks.Select(c => c.Content));

                if (string.IsNullOrEmpty(documentContent))
                    return BadRequest(new { message = "Document content is empty" });

                var summary = await _aiService.SummarizeDocumentAsync(documentContent);

                return Ok(new { success = true, summary });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = $"Error: {ex.Message}" });
            }
        }
    }
}
