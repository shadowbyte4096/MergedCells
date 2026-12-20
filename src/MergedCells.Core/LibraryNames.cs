using System.Text;
using System.Text.RegularExpressions;

namespace MergedCells.Core;

/// <summary>
/// The names the level library takes: nothing too long, and nothing that could send a player somewhere or to someone (a
/// link, a phone number, a social media account). The server refuses them in library_publish (game.library_name_refused in
/// supabase/migrations), and each phone checks again, as a level from a changed copy of the game may not have met the limit.
/// </summary>
public static partial class LibraryNames
{
    public static bool Allows(string name, int maxLength)
    {
        ArgumentNullException.ThrowIfNull(name);
        return CustomLevelNames.Clean(name, maxLength) == name && !LooksLikeContact(name);
    }

    // Look-alike letters and digits (full-width ones, say) are made plain first
    private static bool LooksLikeContact(string name) => Contact().IsMatch(name.Normalize(NormalizationForm.FormKC));

    [GeneratedRegex(
        @"@|://|www\.|[\p{L}\p{N}]\.\p{L}{2,}|\d(?:[\s().+-]*\d){6}|\b(?:snapchat|instagram|insta|whatsapp|telegram|discord|tiktok|kik)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Contact();
}
