namespace portfolio.Models;

// One ProjectFile object holds one row of portfolio.project_file.
// Data (the bytes of the file) is filled only when a file is opened or downloaded, never in lists.
public class ProjectFile
{
    public long FileId { get; set; }                        // file_id       BIGINT, the primary key
    public long ProjectId { get; set; }                     // project_id    BIGINT NOT NULL, foreign key
    public string FileName { get; set; } = "";              // file_name     VARCHAR(200) NOT NULL
    public string ContentType { get; set; } = "";           // content_type  VARCHAR(100) NOT NULL
    public int FileSize { get; set; }                       // file_size     INTEGER NOT NULL, in bytes
    public DateTime UploadedAt { get; set; }                // uploaded_at   TIMESTAMPTZ NOT NULL
    public string? ProjectTitle { get; set; }               // from portfolio.project
    public byte[]? Data { get; set; }                       // file_data     BYTEA

    public string Extension => Path.GetExtension(FileName).ToLowerInvariant();

    public string Kind => Extension switch
    {
        ".pdf" => "PDF",
        ".doc" or ".docx" => "Word",
        ".ppt" or ".pptx" => "PowerPoint",
        _ => "File"
    };

    public string SizeText => FileSize < 1024 * 1024 ? $"{Math.Max(1, FileSize / 1024)} KB" : $"{FileSize / 1048576.0:0.0} MB";
}