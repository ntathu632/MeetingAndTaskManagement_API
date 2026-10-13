namespace MeetingAndTaskManagement_API.Services.Labels
{
    internal static class LabelColors
    {
        // Display legacy labels using the MeetSpace palette; edits save the new color.
        public static string Normalize(string color) => color.ToUpperInvariant() switch
        {
            "#DC3545" => "#D6AC76",
            "#0D6EFD" => "#7198B8",
            "#198754" => "#90A991",
            "#6F42C1" => "#79573F",
            var value => value
        };
    }
}
