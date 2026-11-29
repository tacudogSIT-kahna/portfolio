namespace portfolio.Models;

// A file that was picked in a form and already checked, waiting to be saved with its project.
public record UploadedFile(string FileName, string ContentType, byte[] Data);