using Microsoft.AspNetCore.Mvc;
using portfolio.Data;
using portfolio.Models;

namespace portfolio.Controllers;

// The VIEWER side: read-only, open to every visitor. No sign-in, no forms that change data.
public class PortfolioController : Controller
{
    private readonly CourseRepository _courses;
    private readonly ProjectRepository _projects;
    private readonly ProjectImageRepository _images;
    private readonly ProjectFileRepository _files;
    private readonly ProjectFolderRepository _folders;

    public PortfolioController(CourseRepository courses, ProjectRepository projects, ProjectImageRepository images,
                               ProjectFileRepository files, ProjectFolderRepository folders)
    {
        _courses = courses;
        _projects = projects;
        _images = images;
        _files = files;
        _folders = folders;
    }

    // GET / or /Portfolio : the courses, plus search results when ?q= is given.
    public async Task<IActionResult> Index(string? q)
    {
        ViewBag.Query = q;
        if (!string.IsNullOrWhiteSpace(q))
        {
            ViewBag.Results = await _projects.SearchAsync(q.Trim());
        }

        var courses = await _courses.GetAllAsync();
        return View(courses);
    }

    // GET /Portfolio/CourseDetails/4 : one course, its folders and its projects.
    public async Task<IActionResult> CourseDetails(long id)
    {
        var course = await _courses.GetByIdAsync(id);
        if (course == null)
        {
            return NotFound();                                   // 404 for an id that does not exist
        }

        ViewBag.Folders = await _folders.GetByCourseAsync(id);
        ViewBag.Projects = await _projects.GetByCourseAsync(id);
        return View(course);
    }

    // GET /Portfolio/ProjectDetails/5 : one project, its images, files and its video.
    public async Task<IActionResult> ProjectDetails(long id)
    {
        var project = await _projects.GetByIdAsync(id);
        if (project == null)
        {
            return NotFound();
        }

        ViewBag.Images = await _images.GetByProjectAsync(id);
        ViewBag.Files = await _files.GetByProjectAsync(id);
        return View(project);
    }

    // GET /Portfolio/FileViewer/3 : opens a PDF, Word or PowerPoint file inside the website.
    public async Task<IActionResult> FileViewer(long id)
    {
        var file = await _files.GetByIdAsync(id);
        if (file == null)
        {
            return NotFound();
        }
        return View(file);
    }
}