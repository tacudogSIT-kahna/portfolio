using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Npgsql;
using portfolio.Data;
using portfolio.Models;

namespace portfolio.Controllers;

// The EDITOR side for the folders of ONE course: list, add, rename and delete.
[Authorize]
public class FoldersController : Controller
{
    private readonly ProjectFolderRepository _folders;
    private readonly CourseRepository _courses;

    public FoldersController(ProjectFolderRepository folders, CourseRepository courses)
    {
        _folders = folders;
        _courses = courses;
    }

    // GET /Folders?courseId=4 : the folders of course 4.
    public async Task<IActionResult> Index(long courseId)
    {
        var course = await _courses.GetByIdAsync(courseId);
        if (course == null)
        {
            return NotFound();
        }

        ViewBag.Course = course;
        return View(await _folders.GetByCourseAsync(courseId));
    }

    // GET /Folders/Create?courseId=4
    public async Task<IActionResult> Create(long courseId)
    {
        var course = await _courses.GetByIdAsync(courseId);
        if (course == null)
        {
            return NotFound();
        }
        return View(new ProjectFolder { CourseId = courseId, CourseCode = course.Code, CourseTitle = course.Title });
    }

    // POST /Folders/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ProjectFolder folder)
    {
        if (ModelState.IsValid)
        {
            try
            {
                await _folders.AddAsync(folder);
                TempData["Saved"] = $"The folder “{folder.Name}” was added.";
                return RedirectToAction(nameof(Index), new { courseId = folder.CourseId });
            }
            catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)      // 23505
            {
                ModelState.AddModelError("Name", "This course already has a folder with that name.");
            }
            catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.ForeignKeyViolation)  // 23503
            {
                return NotFound();                                                                      // the course was deleted meanwhile
            }
        }

        var course = await _courses.GetByIdAsync(folder.CourseId);
        folder.CourseCode = course?.Code;
        folder.CourseTitle = course?.Title;
        return View(folder);
    }

    // GET /Folders/Edit/3
    public async Task<IActionResult> Edit(long id)
    {
        var folder = await _folders.GetByIdAsync(id);
        if (folder == null)
        {
            return NotFound();
        }
        return View(folder);
    }

    // POST /Folders/Edit
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(ProjectFolder folder)
    {
        if (ModelState.IsValid)
        {
            try
            {
                if (!await _folders.UpdateAsync(folder))
                {
                    return NotFound();
                }
                TempData["Saved"] = $"The folder was renamed to “{folder.Name}”.";
                return RedirectToAction(nameof(Index), new { courseId = folder.CourseId });
            }
            catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
            {
                ModelState.AddModelError("Name", "This course already has a folder with that name.");
            }
        }

        var course = await _courses.GetByIdAsync(folder.CourseId);
        folder.CourseCode = course?.Code;
        folder.CourseTitle = course?.Title;
        return View(folder);
    }

    // GET /Folders/Delete/3 : "are you sure?"
    public async Task<IActionResult> Delete(long id)
    {
        var folder = await _folders.GetByIdAsync(id);
        if (folder == null)
        {
            return NotFound();
        }
        return View(folder);
    }

    // POST /Folders/Delete/3 : the folder goes, its projects stay (they just leave the folder).
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(long id)
    {
        var folder = await _folders.GetByIdAsync(id);
        if (folder == null)
        {
            return NotFound();
        }

        await _folders.DeleteAsync(id);
        TempData["Saved"] = $"The folder “{folder.Name}” was deleted. Its projects were kept.";
        return RedirectToAction(nameof(Index), new { courseId = folder.CourseId });
    }
}