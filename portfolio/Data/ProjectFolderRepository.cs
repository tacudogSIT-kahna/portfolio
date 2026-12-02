using Npgsql;
using portfolio.Models;

namespace portfolio.Data;

// Every SQL statement about folders lives in this one class.
public class ProjectFolderRepository
{
    private readonly NpgsqlDataSource _dataSource;

    public ProjectFolderRepository(NpgsqlDataSource dataSource)
    {
        _dataSource = dataSource;
    }

    // Positions 0 to 5: folder_id, course_id, name, the course's code and title, and how many projects the folder holds.
    // LEFT JOIN + COUNT(p.project_id): an empty folder is kept, with a count of 0.
    private const string SelectFolders =
        "SELECT f.folder_id, f.course_id, f.name, c.code, c.title, COUNT(p.project_id) " +
        "FROM portfolio.project_folder f " +
        "JOIN portfolio.course c ON c.course_id = f.course_id " +
        "LEFT JOIN portfolio.project p ON p.folder_id = f.folder_id ";

    private const string GroupBy = "GROUP BY f.folder_id, c.code, c.title ";

    private static ProjectFolder ReadFolder(NpgsqlDataReader reader)
    {
        return new ProjectFolder
        {
            FolderId = reader.GetInt64(0),
            CourseId = reader.GetInt64(1),
            Name = reader.GetString(2),
            CourseCode = reader.GetString(3),
            CourseTitle = reader.GetString(4),
            ProjectCount = reader.GetInt64(5)
        };
    }

    private async Task<List<ProjectFolder>> ReadListAsync(NpgsqlCommand command)
    {
        var folders = new List<ProjectFolder>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            folders.Add(ReadFolder(reader));
        }
        return folders;
    }

    // READ: every folder of every course (for the dropdowns), in the order they were created.
    public async Task<List<ProjectFolder>> GetAllAsync()
    {
        const string sql = SelectFolders + GroupBy + "ORDER BY f.course_id, f.folder_id;";
        await using var command = _dataSource.CreateCommand(sql);
        return await ReadListAsync(command);
    }

    // READ: the folders of one course, in the order they were created.
    public async Task<List<ProjectFolder>> GetByCourseAsync(long courseId)
    {
        const string sql = SelectFolders + "WHERE f.course_id = @course_id " + GroupBy + "ORDER BY f.folder_id;";
        await using var command = _dataSource.CreateCommand(sql);
        command.Parameters.AddWithValue("course_id", courseId);
        return await ReadListAsync(command);
    }

    // READ: one folder, or null.
    public async Task<ProjectFolder?> GetByIdAsync(long id)
    {
        const string sql = SelectFolders + "WHERE f.folder_id = @id " + GroupBy + ";";
        await using var command = _dataSource.CreateCommand(sql);
        command.Parameters.AddWithValue("id", id);
        await using var reader = await command.ExecuteReaderAsync();
        return await reader.ReadAsync() ? ReadFolder(reader) : null;
    }

    // CREATE: a folder in a course. The database refuses a repeated name in the same course (23505).
    public async Task AddAsync(ProjectFolder folder)
    {
        const string sql = "INSERT INTO portfolio.project_folder (course_id, name) VALUES (@course_id, @name);";
        await using var command = _dataSource.CreateCommand(sql);
        command.Parameters.AddWithValue("course_id", folder.CourseId);
        command.Parameters.AddWithValue("name", folder.Name.Trim());
        await command.ExecuteNonQueryAsync();
    }

    // UPDATE: rename a folder. Returns false when no folder has that id.
    public async Task<bool> UpdateAsync(ProjectFolder folder)
    {
        const string sql = "UPDATE portfolio.project_folder SET name = @name WHERE folder_id = @id;";
        await using var command = _dataSource.CreateCommand(sql);
        command.Parameters.AddWithValue("name", folder.Name.Trim());
        command.Parameters.AddWithValue("id", folder.FolderId);
        return await command.ExecuteNonQueryAsync() > 0;
    }

    // DELETE: a folder. Its projects are NOT deleted: the database only empties their folder_id (ON DELETE SET NULL).
    public async Task DeleteAsync(long id)
    {
        const string sql = "DELETE FROM portfolio.project_folder WHERE folder_id = @id;";
        await using var command = _dataSource.CreateCommand(sql);
        command.Parameters.AddWithValue("id", id);
        await command.ExecuteNonQueryAsync();
    }
}