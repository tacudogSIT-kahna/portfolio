namespace portfolio.Models;

// The colours a course can wear. All of them are warm or vivid on purpose, so they stand out
// against the blue theme of the website. A course may also use any colour of the colour picker.
public static class ThemeColors
{
    public record Swatch(string Name, string Hex);

    public static readonly Swatch[] All =
    {
        new("Coral", "#E4572E"),     new("Red", "#E63946"),        new("Crimson", "#B80C09"),   new("Raspberry", "#C2185B"),
        new("Pink", "#FF5D8F"),      new("Magenta", "#F72585"),    new("Orchid", "#B5179E"),    new("Purple", "#7B2CBF"),
        new("Violet", "#9D4EDD"),    new("Grape", "#5E548E"),      new("Plum", "#7A2E6E"),      new("Orange", "#FF7F11"),
        new("Tangerine", "#F77F00"), new("Amber", "#FFB703"),      new("Yellow", "#FFD60A"),    new("Gold", "#D4A017"),
        new("Lime", "#80B918"),      new("Green", "#2DC653"),      new("Mint", "#52B788"),      new("Moss", "#6A994E"),
        new("Olive", "#8A8D1A"),     new("Brown", "#8D5524"),      new("Caramel", "#BC6C25"),   new("Rust", "#A44A3F"),
        new("Mauve", "#8E6C8A"),     new("Charcoal", "#3D3D3D")
    };

    private const string Dark = "#0b1b2b";
    private const string Light = "#ffffff";

    // Chooses white or dark text, whichever is easier to read on this background (WCAG contrast).
    public static string TextOn(string? hex)
    {
        if (string.IsNullOrEmpty(hex) || hex.Length != 7 || hex[0] != '#')
        {
            return Light;
        }

        try
        {
            double Channel(int start)
            {
                double c = Convert.ToInt32(hex.Substring(start, 2), 16) / 255.0;
                return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
            }

            double luminance = 0.2126 * Channel(1) + 0.7152 * Channel(3) + 0.0722 * Channel(5);
            double withLight = 1.05 / (luminance + 0.05);          // contrast of white text
            double withDark = (luminance + 0.05) / 0.06;           // contrast of the dark text (its luminance is about 0.01)
            return withLight >= withDark ? Light : Dark;
        }
        catch (FormatException)
        {
            return Light;
        }
    }
}