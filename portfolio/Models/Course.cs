using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;

namespace portfolio.Models;

// One Course object holds one row of portfolio.course.
public class Course
{
    public long CourseId { get; set; }                      // course_id   BIGINT, the primary key

    [Required(ErrorMessage = "Enter the course code.")]
    [StringLength(15, ErrorMessage = "The code can be at most 15 characters.")]
    [RegularExpression(Patterns.CourseCode, ErrorMessage = "Use capital letters then digits, such as IT 205 or CC101.")]
    public string Code { get; set; } = "";                  // code        VARCHAR(15) NOT NULL, UNIQUE

    [Required(ErrorMessage = "Enter the course title.")]
    [StringLength(100, ErrorMessage = "The title can be at most 100 characters.")]
    public string Title { get; set; } = "";                 // title       VARCHAR(100) NOT NULL

    [Range(1, 6, ErrorMessage = "Units must be from 1 to 6.")]
    public int Units { get; set; } = 3;                     // units       INTEGER NOT NULL, 1 to 6

    // ---- Term taken: two dropdowns on the form, ONE column in the table (term_taken) ----
    [Required(ErrorMessage = "Choose the semester.")]
    public string Semester { get; set; } = "";              // form only, for example "1st Semester"

    [Required(ErrorMessage = "Choose the school year.")]
    public string SchoolYear { get; set; } = "";            // form only, for example "2026-2027"

    // term_taken  VARCHAR(30) NOT NULL. Reading it joins the two dropdowns ("1st Semester SY 2026-2027");
    // setting it (when a row is read from the database) splits the text back into the two dropdowns.
    [StringLength(30, ErrorMessage = "The term can be at most 30 characters.")]
    public string TermTaken
    {
        get => $"{Semester} SY {SchoolYear}";
        set
        {
            if (string.IsNullOrWhiteSpace(value)) return;

            var match = Regex.Match(value, @"^(.*?)\s*SY\s*(\d{4}-\d{4})$");
            if (match.Success)
            {
                Semester = Terms.NormalizeSemester(match.Groups[1].Value);
                SchoolYear = match.Groups[2].Value;
            }
            else
            {
                Semester = value;                           // an unusual old value: let the editor choose again
            }
        }
    }

    [StringLength(1000, ErrorMessage = "The description can be at most 1000 characters.")]
    public string? Description { get; set; }                // description TEXT, may be NULL

    // Not a column: worked out by LEFT JOIN + COUNT(project_id), so a course with no projects shows 0.
    public long ProjectCount { get; set; }
}