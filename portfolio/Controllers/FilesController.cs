using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Npgsql;
using portfolio.Data;
using portfolio.Models;

namespace portfolio.Controllers;

// Upload, list and delete the documents of ONE project (editor side), and serve a file's bytes (everyone).
[Authorize]
public class FilesController : Controller
{
    private const long MaxBytes = 10 * 1024 * 1024;          // 10 MB, the same limit as chk_file_size

    // The only kinds of file we accept, and the content type we send back for each.
    // The type is chosen by US from the extension, never taken from the upload.
    private static readonly Dictionary<string, string> Allowed = new(StringComparer.OrdinalIgnoreCase)
    {
        [".pdf"] = "application/pdf",
        [".doc"] = "application/msword",
        [".docx"] = "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        [".ppt"] = "application/vnd.ms-powerpoint",
        [".pptx"] = "application/vnd.openxmlformats-officedocument.presentationml.presentation"
    };

    private readonly ProjectFileRepository _files;
    private readonly ProjectRepository _projects;

    public FilesController(ProjectFileRepository files, ProjectRepository projects)
    {
        _files = files;
        _projects = projects;
    }

    // Shows the files page again, with an optional error message.
    private async Task<IActionResult> ShowIndexAsync(Project project, string? error)
    {
        ViewBag.Project = project;
        ViewBag.Error = error;
        return View("Index", await _files.GetByProjectAsync(project.ProjectId));
    }

    // GET /Files?projectId=5 : the upload form and the files of project 5.
    public async Task<IActionResult> Index(long projectId)
    {
        var project = await _projects.GetByIdAsync(projectId);
        if (project == null)
        {
            return NotFound();
        }
        return await ShowIndexAsync(project, null);
    }

    // POST /Files/Upload
    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(11534336)]                                  // a little above 10 MB, for the form's own overhead
    [RequestFormLimits(MultipartBodyLengthLimit = 11534336)]
    public async Task<IActionResult> Upload(long projectId, IFormFile? file)
    {
        var project = await _projects.GetByIdAsync(projectId);
        if (project == null)
        {
            return NotFound();
        }

        if (file == null || file.Length == 0)
        {
            return await ShowIndexAsync(project, "Choose a file first.");
        }

        var name = Path.GetFileName(file.FileName);               // drops any folder path the browser sent
        if (name.Length > 200)
        {
            return await ShowIndexAsync(project, "The file name is too long (200 characters at most).");
        }

        var extension = Path.GetExtension(name);
        if (!Allowed.TryGetValue(extension, out var contentType))
        {
            return await ShowIndexAsync(project, "Only PDF, Word (.doc, .docx) and PowerPoint (.ppt, .pptx) files are allowed.");
        }

        if (file.Length > MaxBytes)
        {
            return await ShowIndexAsync(project, "The file is bigger than 10 MB.");
        }

        using var memory = new MemoryStream();
        await file.CopyToAsync(memory);

        try
        {
            await _files.AddAsync(projectId, name, contentType, memory.ToArray());
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)          // 23505
        {
            return await ShowIndexAsync(project, "This project already has a file with that name. Rename the file or delete the old one.");
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.ForeignKeyViolation)      // 23503
        {
            return NotFound();                                                                          // the project was deleted meanwhile
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.CheckViolation)           // 23514
        {
            return await ShowIndexAsync(project, "The database refused this file: it must be from 1 byte to 10 MB.");
        }

        return RedirectToAction(nameof(Index), new { projectId });
    }

    // GET /Files/Delete/3 : "are you sure?"
    public async Task<IActionResult> Delete(long id)
    {
        var file = await _files.GetByIdAsync(id);
        if (file == null)
        {
            return NotFound();
        }
        return View(file);
    }

    // POST /Files/Delete/3
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(long id)
    {
        var file = await _files.GetByIdAsync(id);
        if (file == null)
        {
            return NotFound();
        }

        await _files.DeleteAsync(id);
        return RedirectToAction(nameof(Index), new { projectId = file.ProjectId });
    }

    // GET /Files/Open/3 : the bytes of the file. Open to every visitor, because the viewer pages need it.
    // A PDF is sent "inline" so the browser shows it; every other kind is sent as a download.
    [AllowAnonymous]
    public async Task<IActionResult> Open(long id, bool download = false)
    {
        var file = await _files.GetWithDataAsync(id);
        if (file == null || file.Data == null)
        {
            return NotFound();
        }

        var extension = Path.GetExtension(file.FileName);
        if (!Allowed.TryGetValue(extension, out var contentType))
        {
            return NotFound();
        }

        if (!download && extension.Equals(".pdf", StringComparison.OrdinalIgnoreCase))
        {
            return File(file.Data, contentType);                  // inline
        }
        return File(file.Data, contentType, file.FileName);       // download
    }
}