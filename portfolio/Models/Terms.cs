namespace portfolio.Models;

// The two dropdowns of "Term taken": the semester and the school year.
public static class Terms
{
    public static readonly string[] Semesters = { "1st Semester", "2nd Semester", "3rd Semester", "Short Term" };

    // The school year starts in June: November 2026 is SY 2026-2027, March 2027 is still SY 2026-2027.
    private static int CurrentStartYear()
    {
        var today = DateTime.Today;
        return today.Month >= 6 ? today.Year : today.Year - 1;
    }

    public static string CurrentSchoolYear()
    {
        int start = CurrentStartYear();
        return $"{start}-{start + 1}";
    }

    // 5 school years before and 5 after the current one (11 in all), so the list moves with the calendar.
    public static List<string> SchoolYears()
    {
        int current = CurrentStartYear();
        var years = new List<string>();
        for (int start = current - 5; start <= current + 5; start++)
        {
            years.Add($"{start}-{start + 1}");
        }
        return years;
    }

    // Old data such as "1st Sem" becomes "1st Semester" so the dropdown can select it.
    public static string NormalizeSemester(string text)
    {
        var t = text.Trim();
        if (t.StartsWith("1st", StringComparison.OrdinalIgnoreCase)) return "1st Semester";
        if (t.StartsWith("2nd", StringComparison.OrdinalIgnoreCase)) return "2nd Semester";
        if (t.StartsWith("3rd", StringComparison.OrdinalIgnoreCase)) return "3rd Semester";
        if (t.StartsWith("short", StringComparison.OrdinalIgnoreCase)) return "Short Term";
        return t;
    }
}