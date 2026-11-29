using Npgsql;
using portfolio.Models;

namespace portfolio.Data;

// Every SQL statement about uploaded files lives in this one class.
public class ProjectFileRepository
{
    private readonly NpgsqlDataSource _dataSource;

    public ProjectFileRepository(NpgsqlDataSource dataSource)
    {
        _dataSource = dataSource;
    }

    // Positions 0 to 6: the file's details and its project's title. The bytes (file_data) are NOT selected here,
    // so a list of files stays light even when the files are big.
    private const string SelectFiles =
        "SELECT f.file_id, f.project_id, f.file_name, f.content_type, f.file_size, f.uploaded_at, p.title " +
        "FROM portfolio.project_file f " +
        "JOIN portfolio.project p ON p.project_id = f.project_id ";

    private static ProjectFile ReadFile(NpgsqlDataReader reader)
    {
        return new ProjectFile
        {
            FileId = reader.GetInt64(0),
            ProjectId = reader.GetInt64(1),
            FileName = reader.GetString(2),
            ContentType = reader.GetString(3),
            FileSize = reader.GetInt32(4),
            UploadedAt = reader.GetDateTime(5),
            ProjectTitle = reader.GetString(6)
        };
    }

    // READ: the files of one project, in the order they were uploaded.
    public async Task<List<ProjectFile>> GetByProjectAsync(long projectId)
    {
        const string sql = SelectFiles + "WHERE f.project_id = @project_id ORDER BY f.file_id;";

        var files = new List<ProjectFile>();
        await using var command = _dataSource.CreateCommand(sql);
        command.Parameters.AddWithValue("project_id", projectId);
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            files.Add(ReadFile(reader));
        }
        return files;
    }

    // READ: one file's details, without its bytes, or null.
    public async Task<ProjectFile?> GetByIdAsync(long id)
    {
        const string sql = SelectFiles + "WHERE f.file_id = @id;";

        await using var command = _dataSource.CreateCommand(sql);
        command.Parameters.AddWithValue("id", id);
        await using var reader = await command.ExecuteReaderAsync();
        return await reader.ReadAsync() ? ReadFile(reader) : null;
    }

    // READ: one file WITH its bytes, for viewing and downloading, or null.
    public async Task<ProjectFile?> GetWithDataAsync(long id)
    {
        const string sql = "SELECT file_id, file_name, content_type, file_data " +
                           "FROM portfolio.project_file WHERE file_id = @id;";

        await using var command = _dataSource.CreateCommand(sql);
        command.Parameters.AddWithValue("id", id);
        await using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
        {
            return null;
        }

        return new ProjectFile
        {
            FileId = reader.GetInt64(0),
            FileName = reader.GetString(1),
            ContentType = reader.GetString(2),
            Data = reader.GetFieldValue<byte[]>(3)
        };
    }

    // CREATE: save one uploaded file. The database refuses a repeated name in the same project (23505).
    public async Task AddAsync(long projectId, string fileName, string contentType, byte[] data)
    {
        const string sql = "INSERT INTO portfolio.project_file (project_id, file_name, content_type, file_size, file_data) " +
                           "VALUES (@project_id, @file_name, @content_type, @file_size, @file_data);";

        await using var command = _dataSource.CreateCommand(sql);
        command.Parameters.AddWithValue("project_id", projectId);
        command.Parameters.AddWithValue("file_name", fileName);
        command.Parameters.AddWithValue("content_type", contentType);
        command.Parameters.AddWithValue("file_size", data.Length);
        command.Parameters.AddWithValue("file_data", data);
        await command.ExecuteNonQueryAsync();
    }

    // CREATE inside someone else's transaction: used when a project is saved together with its files.
    // It does NOT open its own connection; ProjectRepository owns the transaction.
    public async Task InsertAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, long projectId, UploadedFile file)
    {
        await using var command = new NpgsqlCommand(
            "INSERT INTO portfolio.project_file (project_id, file_name, content_type, file_size, file_data) " +
            "VALUES (@project_id, @file_name, @content_type, @file_size, @file_data);",
            connection, transaction);
        command.Parameters.AddWithValue("project_id", projectId);
        command.Parameters.AddWithValue("file_name", file.FileName);
        command.Parameters.AddWithValue("content_type", file.ContentType);
        command.Parameters.AddWithValue("file_size", file.Data.Length);
        command.Parameters.AddWithValue("file_data", file.Data);
        await command.ExecuteNonQueryAsync();
    }

    // DELETE: one file.
    public async Task DeleteAsync(long id)
    {
        const string sql = "DELETE FROM portfolio.project_file WHERE file_id = @id;";

        await using var command = _dataSource.CreateCommand(sql);
        command.Parameters.AddWithValue("id", id);
        await command.ExecuteNonQueryAsync();
    }
}