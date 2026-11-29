namespace portfolio.Models;

// The rules for uploaded documents, used by the Add / Edit project forms.
// (The Files page has the same list in FilesController.)
public static class UploadRules
{
    public const long MaxBytes = 10 * 1024 * 1024;               // 10 MB per file, the same limit as chk_file_size

    // The only kinds of file we accept, and the content type we save for each.
    // The type is chosen by US from the extension, never taken from the upload.
    public static readonly Dictionary<string, string> Allowed = new(StringComparer.OrdinalIgnoreCase)
    {
        [".pdf"] = "application/pdf",
        [".doc"] = "application/msword",
        [".docx"] = "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        [".ppt"] = "application/vnd.ms-powerpoint",
        [".pptx"] = "application/vnd.openxmlformats-officedocument.presentationml.presentation"
    };

    // Checks every picked file and reads it into memory.
    // Returns the good files and, when something is wrong, ONE message that says what.
    public static async Task<(List<UploadedFile> Files, string? Error)> ReadAsync(IEnumerable<IFormFile>? uploads)
    {
        var files = new List<UploadedFile>();
        if (uploads == null)
        {
            return (files, null);
        }

        foreach (var upload in uploads)
        {
            if (upload.Length == 0)
            {
                continue;                                         // nothing was picked in this slot
            }

            var name = Path.GetFileName(upload.FileName);         // drops any folder path the browser sent
            if (name.Length > 200)
            {
                return (files, $"The file name “{name}” is too long (200 characters at most).");
            }

            if (!Allowed.TryGetValue(Path.GetExtension(name), out var contentType))
            {
                return (files, $"“{name}” is not allowed. Only PDF, Word (.doc, .docx) and PowerPoint (.ppt, .pptx) files.");
            }

            if (upload.Length > MaxBytes)
            {
                return (files, $"“{name}” is bigger than 10 MB.");
            }

            using var memory = new MemoryStream();
            await upload.CopyToAsync(memory);
            files.Add(new UploadedFile(name, contentType, memory.ToArray()));
        }

        return (files, null);
    }
}