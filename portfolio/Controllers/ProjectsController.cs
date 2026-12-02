using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Npgsql;
using portfolio.Data;
using portfolio.Models;

namespace portfolio.Controllers;

// The EDITOR side for projects (and, in the same form, their images and documents).
[Authorize]
public class ProjectsController : Controller
{
    private readonly ProjectRepository _projects;
    private readonly ProjectImageRepository _images;
    private readonly ProjectFileRepository _files;
    private readonly CourseRepository _courses;
    private readonly ProjectFolderRepository _folders;

    public ProjectsController(ProjectRepository projects, ProjectImageRepository images, ProjectFileRepository files,
                              CourseRepository courses, ProjectFolderRepository folders)
    {
        _projects = projects;
        _images = images;
        _files = files;
        _courses = courses;
        _folders = folders;
    }

    // Fills the Course dropdown and the list of every folder (the form shows only the folders of the chosen course).
    // Call it again whenever the form is shown again.
    private async Task FillDropdownsAsync()
    {
        ViewBag.Courses = new SelectList(await _courses.GetAllAsync(), "CourseId", "Code");
        ViewBag.Folders = await _folders.GetAllAsync();
    }

    // Turns the database's refusal into a message under the right box. Returns true when it knows the refusal,
    // so "catch ... when (Explain(ex))" only catches the refusals we understand; anything else shows the friendly error page.
    // ex.ConstraintName says WHICH rule refused, so the message can be exact.
    private bool Explain(PostgresException ex)
    {
        switch (ex.SqlState)
        {
            case PostgresErrorCodes.UniqueViolation when ex.ConstraintName == "uq_file_project_name":     // 23505
                ModelState.AddModelError("Uploads", "A file name is used twice (in this form, or already in this project). Nothing was saved.");
                return true;

            case PostgresErrorCodes.UniqueViolation:                                                      // 23505: uq_image_project_url
                ModelState.AddModelError("ImageUrls", "The same image URL appears more than once. Nothing was saved.");
                return true;

            case PostgresErrorCodes.ForeignKeyViolation when ex.ConstraintName == "fk_project_folder":    // 23503
                ModelState.AddModelError("FolderId", "That folder does not belong to the chosen course. Nothing was saved.");
                return true;

            case PostgresErrorCodes.ForeignKeyViolation:                                                  // 23503: fk_project_course
                ModelState.AddModelError("CourseId", "That course no longer exists. Nothing was saved.");
                return true;

            case PostgresErrorCodes.CheckViolation:                                                       // 23514
                switch (ex.ConstraintName)
                {
                    case "chk_project_started":
                        ModelState.AddModelError("StartedOn", "The start date cannot be in the future. Nothing was saved.");
                        break;
                    case "chk_project_ended":
                        ModelState.AddModelError("EndedOn", "The finish date cannot be in the future. Nothing was saved.");
                        break;
                    case "chk_project_dates":
                        ModelState.AddModelError("EndedOn", "The finish date cannot be before the start date. Nothing was saved.");
                        break;
                    case "chk_project_score":
                        ModelState.AddModelError("Score", "The score cannot be negative. Nothing was saved.");
                        break;
                    case "chk_project_total":
                        ModelState.AddModelError("ScoreTotal", "The score must be over a number greater than 0. Nothing was saved.");
                        break;
                    case "chk_project_score_max":
                        ModelState.AddModelError("Score", "The score cannot be higher than what it is over. Nothing was saved.");
                        break;
                    default:                                                                              // chk_image_url or chk_file_size
                        ModelState.AddModelError("ImageUrls", "The database refused an image URL or a file. Nothing was saved.");
                        break;
                }
                return true;
        }
        return false;
    }

    // GET /Projects : the editor's table of projects.
    public async Task<IActionResult> Index()
    {
        ViewBag.Folders = await _folders.GetAllAsync();
        return View(await _projects.GetAllAsync());
    }

    // GET /Projects/Create : an empty form. courseId and folderId pre-fill it ("Add another project" keeps the course and folder).
    public async Task<IActionResult> Create(long? courseId, long? folderId)
    {
        await FillDropdownsAsync();
        return View(new Project
        {
            StartedOn = DateOnly.FromDateTime(DateTime.Today),
            CourseId = courseId,
            FolderId = folderId
        });
    }

    // POST /Projects/Create : the project, its images and its files are saved in ONE transaction.
    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(52428800)]                                   // 50 MB for the whole form
    [RequestFormLimits(MultipartBodyLengthLimit = 52428800)]
    public async Task<IActionResult> Create(Project project, List<IFormFile> uploads)
    {
        if (ModelState.IsValid)
        {
            if (project.SameDay)
            {
                project.EndedOn = project.StartedOn;               // "finished on the same day"
            }

            var (files, uploadError) = await UploadRules.ReadAsync(uploads);
            if (uploadError != null)
            {
                ModelState.AddModelError("Uploads", uploadError);
            }
            else
            {
                try
                {
                    var id = await _projects.AddWithImagesAsync(project, ImageLines.Split(project.ImageUrls), files);
                    return RedirectToAction(nameof(Submitted), new { id });
                }
                catch (PostgresException ex) when (Explain(ex))
                {
                    // the message is now in ModelState: show the form again below
                }
            }
        }

        await FillDropdownsAsync();
        return View(project);
    }

    // GET /Projects/Submitted/5 : the "Successfully submitted!" screen, with the next steps.
    public async Task<IActionResult> Submitted(long id)
    {
        var project = await _projects.GetByIdAsync(id);
        if (project == null)
        {
            return NotFound();
        }
        return View(project);
    }

    // GET /Projects/Edit/5 : the form filled with project 5, its images (one per line) and the names of its files.
    public async Task<IActionResult> Edit(long id)
    {
        var project = await _projects.GetByIdAsync(id);
        if (project == null)
        {
            return NotFound();
        }

        var images = await _images.GetByProjectAsync(id);
        project.ImageUrls = string.Join(Environment.NewLine, images.Select(i => i.ImageUrl));
        project.SameDay = project.IsSameDay;

        ViewBag.Files = await _files.GetByProjectAsync(id);
        await FillDropdownsAsync();
        return View(project);
    }

    // POST /Projects/Edit : the columns, the image list and any newly picked files are saved in ONE transaction.
    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(52428800)]
    [RequestFormLimits(MultipartBodyLengthLimit = 52428800)]
    public async Task<IActionResult> Edit(Project project, List<IFormFile> uploads)
    {
        if (ModelState.IsValid)
        {
            if (project.SameDay)
            {
                project.EndedOn = project.StartedOn;
            }

            var (files, uploadError) = await UploadRules.ReadAsync(uploads);
            if (uploadError != null)
            {
                ModelState.AddModelError("Uploads", uploadError);
            }
            else
            {
                try
                {
                    if (!await _projects.UpdateWithImagesAsync(project, ImageLines.Split(project.ImageUrls), files))
                    {
                        return NotFound();                               // the project was deleted meanwhile
                    }

                    TempData["Saved"] = $"“{project.Title}” was saved.";
                    return RedirectToAction(nameof(Index));
                }
                catch (PostgresException ex) when (Explain(ex))
                {
                    // the message is now in ModelState: show the form again below
                }
            }
        }

        ViewBag.Files = await _files.GetByProjectAsync(project.ProjectId);
        await FillDropdownsAsync();
        return View(project);
    }

    // POST /Projects/Move : the little folder dropdown of the projects table. Moves one project into a folder
    // (or out of every folder when folderId is empty).
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Move(long id, long? folderId)
    {
        try
        {
            if (!await _projects.MoveAsync(id, folderId))
            {
                return NotFound();
            }
            TempData["Saved"] = folderId == null ? "The project is no longer in a folder." : "The project was moved to the folder.";
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.ForeignKeyViolation)      // 23503
        {
            TempData["Error"] = "That folder belongs to another course, so the project was not moved.";
        }
        return RedirectToAction(nameof(Index));
    }

    // GET /Projects/Delete/5 : ask "are you sure?"
    public async Task<IActionResult> Delete(long id)
    {
        var project = await _projects.GetByIdAsync(id);
        if (project == null)
        {
            return NotFound();
        }
        return View(project);
    }

    // POST /Projects/Delete/5 : the delete was confirmed. The project's images and files are deleted with it (CASCADE).
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(long id)
    {
        await _projects.DeleteAsync(id);
        TempData["Saved"] = "The project was deleted.";
        return RedirectToAction(nameof(Index));
    }
}