using AI_Turtor.Data;
using AI_Turtor.Models;
using Microsoft.EntityFrameworkCore;
using System.Text;
using UglyToad.PdfPig;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Models = AI_Turtor.Models;

namespace AI_Turtor.Services
{
    public interface IDocumentService
    {
        Task<(bool success, string message, Models.Document? document)> UploadDocumentAsync(IFormFile file, int userId);
        Task<List<Models.Document>> GetUserDocumentsAsync(int userId);
        Task<string> ExtractTextFromFileAsync(IFormFile file);
        Task<string> ExtractTextFromFilePath(string filePath);
        Task<bool> SaveDocumentChunksAsync(int documentId, List<DocumentChunk> chunks);
        Task<List<DocumentChunk>> GetDocumentChunksAsync(int documentId);
        Task<(bool success, string message)> DeleteDocumentAsync(int documentId, int userId);
        Task<(bool success, string content, string fileName)> GetDocumentContentAsync(int documentId, int userId);
    }

    public class DocumentService : IDocumentService
    {
        private readonly ApplicationDbContext _context;
        private readonly IConfiguration _configuration;
        private readonly string _uploadsPath;

        public DocumentService(ApplicationDbContext context, IConfiguration configuration)
        {
            _context = context;
            _configuration = configuration;
            _uploadsPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Uploads");
            Directory.CreateDirectory(_uploadsPath);
        }

        public async Task<(bool success, string message, Models.Document? document)> UploadDocumentAsync(IFormFile file, int userId)
        {
            if (file == null || file.Length == 0)
                return (false, "No file provided", null);

            var allowedExtensions = new[] { ".pdf", ".docx", ".txt" };
            var fileExtension = Path.GetExtension(file.FileName).ToLower();

            if (!allowedExtensions.Contains(fileExtension))
                return (false, "Only PDF, DOCX, and TXT files are allowed", null);

            try
            {
                var fileName = $"{Guid.NewGuid()}_{file.FileName}";
                var filePath = Path.Combine(_uploadsPath, fileName);

                using (var stream = new FileStream(filePath, FileMode.Create))
                {
                    await file.CopyToAsync(stream);
                }

                var document = new Models.Document
                {
                    UserId = userId,
                    FileName = file.FileName,
                    FilePath = filePath,
                    UploadDate = DateTime.UtcNow
                };

                _context.Documents.Add(document);
                await _context.SaveChangesAsync();

                return (true, "Document uploaded successfully", document);
            }
            catch (Exception ex)
            {
                return (false, $"Error uploading document: {ex.Message}", null);
            }
        }

        public async Task<List<Models.Document>> GetUserDocumentsAsync(int userId)
        {
            return await _context.Documents
                .Where(d => d.UserId == userId)
                .OrderByDescending(d => d.UploadDate)
                .ToListAsync();
        }

        public async Task<string> ExtractTextFromFileAsync(IFormFile file)
        {
            var fileExtension = Path.GetExtension(file.FileName).ToLower();

            try
            {
                if (fileExtension == ".txt")
                {
                    using (var reader = new StreamReader(file.OpenReadStream()))
                    {
                        return await reader.ReadToEndAsync();
                    }
                }
                else if (fileExtension == ".pdf")
                {
                    using (var stream = file.OpenReadStream())
                    using (var pdf = PdfDocument.Open(stream))
                    {
                        var text = new StringBuilder();
                        foreach (var page in pdf.GetPages())
                        {
                            var words = page.GetWords();
                            text.AppendLine(string.Join(" ", words.Select(w => w.Text)));
                        }
                        return text.ToString();
                    }
                }
                else if (fileExtension == ".docx")
                {
                    using (var stream = file.OpenReadStream())
                    using (var doc = WordprocessingDocument.Open(stream, false))
                    {
                        var body = doc.MainDocumentPart?.Document.Body;
                        return body?.InnerText ?? string.Empty;
                    }
                }
            }
            catch (Exception ex)
            {
                return $"Error extracting text: {ex.Message}";
            }

            return string.Empty;
        }

        public async Task<string> ExtractTextFromFilePath(string filePath)
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
            {
                return string.Empty;
            }

            try
            {
                var fileExtension = Path.GetExtension(filePath).ToLower();

                if (fileExtension == ".txt")
                {
                    return await File.ReadAllTextAsync(filePath);
                }
                else if (fileExtension == ".pdf")
                {
                    using (var pdf = PdfDocument.Open(filePath))
                    {
                        var text = new StringBuilder();
                        foreach (var page in pdf.GetPages())
                        {
                            var words = page.GetWords();
                            text.AppendLine(string.Join(" ", words.Select(w => w.Text)));
                        }
                        return text.ToString();
                    }
                }
                else if (fileExtension == ".docx")
                {
                    using (var doc = WordprocessingDocument.Open(filePath, false))
                    {
                        var body = doc.MainDocumentPart?.Document.Body;
                        return body?.InnerText ?? string.Empty;
                    }
                }
            }
            catch (Exception ex)
            {
                // Return empty string instead of error message to prevent chunking error text
                return string.Empty;
            }

            return string.Empty;
        }

        public async Task<bool> SaveDocumentChunksAsync(int documentId, List<DocumentChunk> chunks)
        {
            try
            {
                _context.DocumentChunks.AddRange(chunks);
                await _context.SaveChangesAsync();
                return true;
            }
            catch
            {
                return false;
            }
        }

        public async Task<List<DocumentChunk>> GetDocumentChunksAsync(int documentId)
        {
            return await _context.DocumentChunks
                .Where(dc => dc.DocumentId == documentId)
                .ToListAsync();
        }

        public async Task<(bool success, string message)> DeleteDocumentAsync(int documentId, int userId)
        {
            try
            {
                var document = await _context.Documents
                    .FirstOrDefaultAsync(d => d.DocumentId == documentId && d.UserId == userId);

                if (document == null)
                    return (false, "Tài liệu không tìm thấy hoặc bạn không có quyền xóa.");

                // Delete physical file if it exists
                if (!string.IsNullOrEmpty(document.FilePath) && File.Exists(document.FilePath))
                {
                    File.Delete(document.FilePath);
                }

                // Remove from DB — DocumentChunks, Quizzes cascade automatically
                _context.Documents.Remove(document);
                await _context.SaveChangesAsync();

                return (true, "Tài liệu đã được xóa thành công.");
            }
            catch (Exception ex)
            {
                return (false, $"Lỗi khi xóa tài liệu: {ex.Message}");
            }
        }

        public async Task<(bool success, string content, string fileName)> GetDocumentContentAsync(int documentId, int userId)
        {
            try
            {
                var document = await _context.Documents
                    .FirstOrDefaultAsync(d => d.DocumentId == documentId && d.UserId == userId);

                if (document == null)
                    return (false, "Tài liệu không tìm thấy hoặc bạn không có quyền xem.", string.Empty);

                if (string.IsNullOrEmpty(document.FilePath) || !File.Exists(document.FilePath))
                    return (false, "File không tồn tại trên hệ thống.", document.FileName);

                var ext = Path.GetExtension(document.FilePath).ToLower();
                if (ext == ".txt")
                {
                    var content = await File.ReadAllTextAsync(document.FilePath);
                    return (true, content, document.FileName);
                }
                else if (ext == ".pdf")
                {
                    using (var pdf = UglyToad.PdfPig.PdfDocument.Open(document.FilePath))
                    {
                        var text = new StringBuilder();
                        foreach (var page in pdf.GetPages())
                        {
                            var words = page.GetWords();
                            text.AppendLine(string.Join(" ", words.Select(w => w.Text)));
                        }
                        return (true, text.ToString(), document.FileName);
                    }
                }
                else if (ext == ".docx")
                {
                    using (var doc = WordprocessingDocument.Open(document.FilePath, false))
                    {
                        var body = doc.MainDocumentPart?.Document.Body;
                        return (true, body?.InnerText ?? string.Empty, document.FileName);
                    }
                }
                else
                {
                    // Fallback to chunks if needed
                    var chunks = await _context.DocumentChunks
                        .Where(c => c.DocumentId == documentId)
                        .ToListAsync();
                    if (chunks.Any())
                    {
                        var preview = string.Join("\n\n", chunks.Select(c => c.Content));
                        return (true, preview, document.FileName);
                    }
                    return (false, "Định dạng file này chưa hỗ trợ xem trực tiếp.", document.FileName);
                }
            }
            catch (Exception ex)
            {
                return (false, $"Lỗi khi đọc tài liệu: {ex.Message}", string.Empty);
            }
        }
    }
}
