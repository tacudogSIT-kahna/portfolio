using System.ComponentModel.DataAnnotations;

namespace portfolio.Models;

// One ProjectFolder object holds one row of portfolio.project_folder.
public class ProjectFolder
{
    public long FolderId { get; set; }                      // folder_id  BIGINT, the primary key
    public long CourseId { get; set; }                      // course_id  BIGINT NOT NULL, foreign key

    [Required(ErrorMessage = "Enter the folder name.")]
    [StringLength(60, ErrorMessage = "The name can be at most 60 characters.")]
    public string Name { get; set; } = "";                  // name       VARCHAR(60) NOT NULL, UNIQUE with course_id

    public string? CourseCode { get; set; }                 // from portfolio.course
    public string? CourseTitle { get; set; }                // from portfolio.course
    public long ProjectCount { get; set; }                  // LEFT JOIN + COUNT(project_id)
}