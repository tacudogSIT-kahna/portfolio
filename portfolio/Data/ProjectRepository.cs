using Npgsql;
using portfolio.Models;

namespace portfolio.Data;

// Every SQL statement about projects lives in this one class.
public class ProjectRepository
{
    private readonly NpgsqlDataSource _dataSource;
    private readonly ProjectImageRepository _images;     // used only to run image statements inside our transaction
    private readonly ProjectFileRepository _files;       // used only to run file statements inside our transaction

    public ProjectRepository(NpgsqlDataSource dataSource, ProjectImageRepository images, ProjectFileRepository files)
    {
        _dataSource = dataSource;
        _images = images;
        _files = files;
    }

    // Every project SELECT starts this way: positions 0 to 16 match ReadProject.
    //  0 project_id  1 course_id  2 title  3 summary  4 video_url  5 started_on  6 ended_on  7 notes
    //  8 score  9 score_total  10 folder_id  11 folder name
    //  12 course code  13 course title  14 course colour  15 image count  16 cover image (the first image, or NULL)
    private const string SelectProjects =
        "SELECT p.project_id, p.course_id, p.title, p.summary, p.video_url, p.started_on, p.ended_on, p.notes, " +
        "       p.score, p.score_total, p.folder_id, fo.name, " +
        "       c.code, c.title, c.theme_color, COUNT(i.image_id), " +
        "       (SELECT i2.image_url FROM portfolio.project_image i2 " +
        "        WHERE i2.project_id = p.project_id ORDER BY i2.image_id LIMIT 1) " +
        "FROM portfolio.project p " +
        "JOIN portfolio.course c ON c.course_id = p.course_id " +
        "LEFT JOIN portfolio.project_folder fo ON fo.folder_id = p.folder_id " +
        "LEFT JOIN portfolio.project_image i ON i.project_id = p.project_id ";

    private const string GroupBy = "GROUP BY p.project_id, c.code, c.title, c.theme_color, fo.name ";

    private static Project ReadProject(NpgsqlDataReader reader)
    {
        return new Project
        {
            ProjectId = reader.GetInt64(0),
            CourseId = reader.GetInt64(1),
            Title = reader.GetString(2),
            Summary = reader.IsDBNull(3) ? null : reader.GetString(3),
            VideoUrl = reader.IsDBNull(4) ? null : reader.GetString(4),
            StartedOn = reader.GetFieldValue<DateOnly>(5),
            EndedOn = reader.IsDBNull(6) ? null : reader.GetFieldValue<DateOnly>(6),
            Notes = reader.IsDBNull(7) ? null : reader.GetString(7),
            Score = reader.IsDBNull(8) ? null : reader.GetDecimal(8),
            ScoreTotal = reader.GetDecimal(9),
            FolderId = reader.IsDBNull(10) ? null : reader.GetInt64(10),
            FolderName = reader.IsDBNull(11) ? null : reader.GetString(11),
            CourseCode = reader.GetString(12),
            CourseTitle = reader.GetString(13),
            CourseColor = reader.GetString(14),
            ImageCount = reader.GetInt64(15),
            CoverUrl = reader.IsDBNull(16) ? null : reader.GetString(16)
        };
    }

    private async Task<List<Project>> ReadListAsync(NpgsqlCommand command)
    {
        var projects = new List<Project>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            projects.Add(ReadProject(reader));
        }
        return projects;
    }

    // READ: every project, in the order they were added (the page numbers them 001, 002 ...).
    public async Task<List<Project>> GetAllAsync()
    {
        const string sql = SelectProjects + GroupBy + "ORDER BY p.project_id;";
        await using var command = _dataSource.CreateCommand(sql);
        return await ReadListAsync(command);
    }

    // READ: the projects of one course.
    public async Task<List<Project>> GetByCourseAsync(long courseId)
    {
        const string sql = SelectProjects + "WHERE p.course_id = @course_id " + GroupBy +
                           "ORDER BY p.started_on DESC, p.project_id DESC;";
        await using var command = _dataSource.CreateCommand(sql);
        command.Parameters.AddWithValue("course_id", courseId);
        return await ReadListAsync(command);
    }

    // READ: search the title and summary (the viewer's search box). ILIKE ignores capitals.
    public async Task<List<Project>> SearchAsync(string text)
    {
        const string sql = SelectProjects +
                           "WHERE p.title ILIKE '%' || @q || '%' " +
                           "   OR p.summary ILIKE '%' || @q || '%' " + GroupBy +
                           "ORDER BY p.title;";
        await using var command = _dataSource.CreateCommand(sql);
        command.Parameters.AddWithValue("q", text);
        return await ReadListAsync(command);
    }

    // READ: one project, or null.
    public async Task<Project?> GetByIdAsync(long id)
    {
        const string sql = SelectProjects + "WHERE p.project_id = @id " + GroupBy + ";";
        await using var command = _dataSource.CreateCommand(sql);
        command.Parameters.AddWithValue("id", id);
        await using var reader = await command.ExecuteReaderAsync();
        return await reader.ReadAsync() ? ReadProject(reader) : null;
    }

    // Puts the project's ten columns into a command's parameters.
    private static void AddProjectParameters(NpgsqlCommand command, Project project)
    {
        command.Parameters.AddWithValue("course_id", project.CourseId!.Value);
        command.Parameters.AddWithValue("title", project.Title);
        command.Parameters.AddWithValue("summary", (object?)project.Summary ?? DBNull.Value);
        command.Parameters.AddWithValue("video_url", (object?)project.VideoUrl ?? DBNull.Value);
        command.Parameters.AddWithValue("started_on", project.StartedOn!.Value);
        command.Parameters.AddWithValue("ended_on", (object?)project.EndedOn ?? DBNull.Value);
        command.Parameters.AddWithValue("notes", (object?)project.Notes ?? DBNull.Value);
        command.Parameters.AddWithValue("score", (object?)project.Score ?? DBNull.Value);
        command.Parameters.AddWithValue("score_total", project.ScoreTotal!.Value);
        command.Parameters.AddWithValue("folder_id", (object?)project.FolderId ?? DBNull.Value);
    }

    // CREATE: a project, its images AND its files, inside ONE transaction.
    // If any statement fails (for example the same image URL or the same file name twice), the whole
    // transaction is rolled back and nothing is saved: no project, no images, no files. The exception
    // is then re-thrown so the controller can show a message.
    public async Task<long> AddWithImagesAsync(Project project, IEnumerable<string> imageUrls, IEnumerable<UploadedFile>? files = null)
    {
        await using var connection = await _dataSource.OpenConnectionAsync();
        await using var transaction = await connection.BeginTransactionAsync();

        try
        {
            long newId;
            await using (var insert = new NpgsqlCommand(
                "INSERT INTO portfolio.project (course_id, title, summary, video_url, started_on, ended_on, notes, score, score_total, folder_id) " +
                "VALUES (@course_id, @title, @summary, @video_url, @started_on, @ended_on, @notes, @score, @score_total, @folder_id) " +
                "RETURNING project_id;", connection, transaction))
            {
                AddProjectParameters(insert, project);
                newId = (long)(await insert.ExecuteScalarAsync())!;      // the id the database just made
            }

            foreach (var url in imageUrls)
            {
                await _images.InsertAsync(connection, transaction, newId, url);
            }

            foreach (var file in files ?? Enumerable.Empty<UploadedFile>())
            {
                await _files.InsertAsync(connection, transaction, newId, file);
            }

            await transaction.CommitAsync();       // everything worked: keep it all
            return newId;
        }
        catch
        {
            await transaction.RollbackAsync();     // something failed: undo it all
            throw;
        }
    }

    // UPDATE: the project's columns, its image list AND any newly picked files, inside ONE transaction.
    // The old images are deleted and the new list inserted; the new files are ADDED to the files already
    // there (delete a file on the Files page). If any step fails, nothing changes.
    // Returns false (and changes nothing) when no project has that id.
    public async Task<bool> UpdateWithImagesAsync(Project project, IEnumerable<string> imageUrls, IEnumerable<UploadedFile>? files = null)
    {
        await using var connection = await _dataSource.OpenConnectionAsync();
        await using var transaction = await connection.BeginTransactionAsync();

        try
        {
            int changed;
            await using (var update = new NpgsqlCommand(
                "UPDATE portfolio.project " +
                "SET course_id = @course_id, title = @title, summary = @summary, " +
                "    video_url = @video_url, started_on = @started_on, ended_on = @ended_on, notes = @notes, score = @score, " +
                "    score_total = @score_total, folder_id = @folder_id " +
                "WHERE project_id = @id;", connection, transaction))
            {
                AddProjectParameters(update, project);
                update.Parameters.AddWithValue("id", project.ProjectId);
                changed = await update.ExecuteNonQueryAsync();
            }

            if (changed == 0)
            {
                await transaction.RollbackAsync();
                return false;
            }

            await _images.DeleteByProjectAsync(connection, transaction, project.ProjectId);
            foreach (var url in imageUrls)
            {
                await _images.InsertAsync(connection, transaction, project.ProjectId, url);
            }

            foreach (var file in files ?? Enumerable.Empty<UploadedFile>())
            {
                await _files.InsertAsync(connection, transaction, project.ProjectId, file);
            }

            await transaction.CommitAsync();
            return true;
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    // UPDATE: move a project into a folder (or out of every folder when folderId is null).
    // The database refuses a folder of ANOTHER course (23503, fk_project_folder). Returns false when no project has that id.
    public async Task<bool> MoveAsync(long id, long? folderId)
    {
        const string sql = "UPDATE portfolio.project SET folder_id = @folder_id WHERE project_id = @id;";
        await using var command = _dataSource.CreateCommand(sql);
        command.Parameters.AddWithValue("folder_id", (object?)folderId ?? DBNull.Value);
        command.Parameters.AddWithValue("id", id);
        return await command.ExecuteNonQueryAsync() > 0;
    }

    // DELETE: the project; its images and files go with it (ON DELETE CASCADE).
    public async Task DeleteAsync(long id)
    {
        const string sql = "DELETE FROM portfolio.project WHERE project_id = @id;";
        await using var command = _dataSource.CreateCommand(sql);
        command.Parameters.AddWithValue("id", id);
        await command.ExecuteNonQueryAsync();
    }
}