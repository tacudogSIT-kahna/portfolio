using System.ComponentModel.DataAnnotations;

namespace portfolio.Models;

// One Project object holds one row of portfolio.project, plus a few helper values for the pages.
public class Project : IValidatableObject
{
    // A score at or above this percentage is a pass.
    public const decimal PassingPercent = 75m;

    public long ProjectId { get; set; }                     // project_id    BIGINT, the primary key

    [Required(ErrorMessage = "Choose a course.")]
    public long? CourseId { get; set; }                     // course_id     BIGINT NOT NULL, foreign key
                                                            // (long? so an unchosen dropdown arrives as null)
    public long? FolderId { get; set; }                     // folder_id     BIGINT, may be NULL = not in a folder

    [Required(ErrorMessage = "Enter the project title.")]
    [StringLength(100, ErrorMessage = "The title can be at most 100 characters.")]
    public string Title { get; set; } = "";                 // title         VARCHAR(100) NOT NULL

    [StringLength(4000, ErrorMessage = "The summary can be at most 4000 characters.")]
    public string? Summary { get; set; }                    // summary       TEXT, may be NULL

    [StringLength(200, ErrorMessage = "The video link can be at most 200 characters.")]
    [RegularExpression(Patterns.VideoUrl, ErrorMessage = "Paste a YouTube link, such as https://youtu.be/abcdefghijk")]
    public string? VideoUrl { get; set; }                   // video_url     VARCHAR(200), may be NULL

    [Required(ErrorMessage = "Choose the date you started it.")]
    public DateOnly? StartedOn { get; set; }                // started_on    DATE NOT NULL (the database refuses a future date)

    public DateOnly? EndedOn { get; set; }                  // ended_on      DATE, may be NULL = still ongoing

    public bool SameDay { get; set; }                       // form only: "finished on the same day" (then EndedOn = StartedOn)

    [StringLength(4000, ErrorMessage = "The notes can be at most 4000 characters.")]
    public string? Notes { get; set; }                      // notes         TEXT, may be NULL (the notepad)

    [Range(0, 100000, ErrorMessage = "The score cannot be negative.")]
    public decimal? Score { get; set; }                     // score         NUMERIC(7,2), may be NULL = not scored yet

    [Required(ErrorMessage = "Enter what the score is over, such as 60 or 100.")]
    [Range(0.01, 100000, ErrorMessage = "The score must be over a number greater than 0.")]
    public decimal? ScoreTotal { get; set; } = 100;         // score_total   NUMERIC(7,2) NOT NULL, the "over" in 56 / 60

    // ---- Not columns of this table: filled by the join, or used only by the form ----
    public string? CourseCode { get; set; }                 // from portfolio.course
    public string? CourseTitle { get; set; }                // from portfolio.course
    public string CourseColor { get; set; } = "#E4572E";    // from portfolio.course (theme_color)
    public string? FolderName { get; set; }                 // from portfolio.project_folder
    public long ImageCount { get; set; }                    // LEFT JOIN + COUNT(image_id)
    public string? CoverUrl { get; set; }                   // the project's first image, or null

    [ImageUrlLines]
    public string? ImageUrls { get; set; }                  // the form's box: one image URL per line

    // ---- Worked out, never saved ----
    public string CourseText => ThemeColors.TextOn(CourseColor);

    public bool IsSameDay => StartedOn is not null && EndedOn is not null && StartedOn == EndedOn;
    public string StartedText => StartedOn?.ToString("MMMM dd, yyyy") ?? "";
    public string EndedText => EndedOn?.ToString("MMMM dd, yyyy") ?? "";

    // The score as a percentage, or null when the project is not scored.
    public decimal? Percent => Score is null || ScoreTotal is null || ScoreTotal == 0 ? null : Score / ScoreTotal * 100;

    // The colour band of the score badge (like Blackboard): green, lime, yellow, orange or red.
    public string ScoreClass => Percent switch
    {
        null => "score-none",
        >= 90 => "score-green",
        >= PassingPercent => "score-lime",
        >= 65 => "score-yellow",
        >= 50 => "score-orange",
        _ => "score-red"
    };

    public string ScoreText => Score is null ? "Not scored" : $"{Score.Value:0.##} / {ScoreTotal:0.##}";
    public string PercentText => Percent is null ? "" : $"{Percent.Value:0.#}%";
    public bool Passed => Percent >= PassingPercent;

    // Rules that need two properties at once.
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Score is not null && ScoreTotal is not null && Score > ScoreTotal)
        {
            yield return new ValidationResult("The score cannot be higher than what it is over.", new[] { nameof(Score) });
        }

        if (!SameDay && StartedOn is not null && EndedOn is not null && EndedOn < StartedOn)
        {
            yield return new ValidationResult("The finish date cannot be before the start date.", new[] { nameof(EndedOn) });
        }
    }
}