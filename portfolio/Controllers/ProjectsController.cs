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

    public ProjectsController(ProjectRepository projects, ProjectImageRepository images,
                              ProjectFileRepository files, CourseRepository courses)
    {
        _projects = projects;
        _images = images;
        _files = files;
        _courses = courses;
    }

    // Fills the Course dropdown. Call it again whenever the form is shown again.
    private async Task FillDropdownsAsync()
    {
        ViewBag.Courses = new SelectList(await _courses.GetAllAsync(), "CourseId", "Code");
    }

    // GET /Projects : the editor's table of projects.
    public async Task<IActionResult> Index()
    {
        var projects = await _projects.GetAllAsync();
        return View(projects);
    }

    // GET /Projects/Create : an empty form.
    public async Task<IActionResult> Create()
    {
        await FillDropdownsAsync();
        return View(new Project { StartedOn = DateOnly.FromDateTime(DateTime.Today) });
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
                    return RedirectToAction("ProjectDetails", "Portfolio", new { id });
                }
                catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation
                                                   && ex.ConstraintName == "uq_file_project_name")                 // 23505
                {
                    ModelState.AddModelError("Uploads", "A file name is used twice (in this form, or already in this project). Nothing was saved.");
                }
                catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)              // 23505
                {
                    ModelState.AddModelError("ImageUrls", "The same image URL appears more than once. Nothing was saved.");
                }
                catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.ForeignKeyViolation)          // 23503
                {
                    ModelState.AddModelError("CourseId", "That course no longer exists. Nothing was saved.");
                }
                catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.CheckViolation
                                                   && ex.ConstraintName == "chk_project_score")                    // 23514
                {
                    ModelState.AddModelError("Score", "The score must be from 0 to 100. Nothing was saved.");
                }
                catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.CheckViolation
                                                   && ex.ConstraintName == "chk_project_started")
                {
                    ModelState.AddModelError("StartedOn", "The start date cannot be in the future. Nothing was saved.");
                }
                catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.CheckViolation
                                                   && ex.ConstraintName == "chk_project_ended")
                {
                    ModelState.AddModelError("EndedOn", "The end date cannot be in the future. Nothing was saved.");
                }
                catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.CheckViolation
                                                   && ex.ConstraintName == "chk_project_dates")
                {
                    ModelState.AddModelError("EndedOn", "The end date cannot be before the start date. Nothing was saved.");
                }
                catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.CheckViolation)               // chk_image_url or chk_file_size
                {
                    ModelState.AddModelError("ImageUrls", "The database refused an image URL or a file. Nothing was saved.");
                }
            }
        }

        await FillDropdownsAsync();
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
                    return RedirectToAction("ProjectDetails", "Portfolio", new { id = project.ProjectId });
                }
                catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation
                                                   && ex.ConstraintName == "uq_file_project_name")                 // 23505
                {
                    ModelState.AddModelError("Uploads", "A file name is used twice (in this form, or already in this project). Nothing was saved.");
                }
                catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)              // 23505
                {
                    ModelState.AddModelError("ImageUrls", "The same image URL appears more than once. Nothing was saved.");
                }
                catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.ForeignKeyViolation)          // 23503
                {
                    ModelState.AddModelError("CourseId", "That course no longer exists. Nothing was saved.");
                }
                catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.CheckViolation
                                                   && ex.ConstraintName == "chk_project_score")                    // 23514
                {
                    ModelState.AddModelError("Score", "The score must be from 0 to 100. Nothing was saved.");
                }
                catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.CheckViolation
                                                   && ex.ConstraintName == "chk_project_started")
                {
                    ModelState.AddModelError("StartedOn", "The start date cannot be in the future. Nothing was saved.");
                }
                catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.CheckViolation
                                                   && ex.ConstraintName == "chk_project_ended")
                {
                    ModelState.AddModelError("EndedOn", "The end date cannot be in the future. Nothing was saved.");
                }
                catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.CheckViolation
                                                   && ex.ConstraintName == "chk_project_dates")
                {
                    ModelState.AddModelError("EndedOn", "The end date cannot be before the start date. Nothing was saved.");
                }
                catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.CheckViolation)               // chk_image_url or chk_file_size
                {
                    ModelState.AddModelError("ImageUrls", "The database refused an image URL or a file. Nothing was saved.");
                }
            }
        }

        ViewBag.Files = await _files.GetByProjectAsync(project.ProjectId);
        await FillDropdownsAsync();
        return View(project);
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
        return RedirectToAction(nameof(Index));
    }
}