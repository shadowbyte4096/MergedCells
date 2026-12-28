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
        if (CustomLevelNames.Clean(name, maxLength) != name)
        {
            return false;
        }
        // Look-alike letters and digits (full-width ones, say) are made plain first
        var shown = Invisible().Replace(name.Normalize(NormalizationForm.FormKC), "");
        return !string.IsNullOrWhiteSpace(shown) && !Contact().IsMatch(shown);
    }

    [GeneratedRegex(
        @"@|://|www\.|[\p{L}\p{N}]\.\p{L}{2,}|\d(?:[\s().+-]*\d){6}|\b(?:snapchat|instagram|insta|whatsapp|telegram|discord|tiktok|kik)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Contact();

    // Characters that draw nothing: zero-width ones, variation selectors, tags and the blank fillers. Each is written out
    // because the server matches the same list. A surrogate pair is one character past U+FFFF, here a tag
    [GeneratedRegex(
        @"[\u00AD\u034F\u061C\u115F\u1160\u17B4\u17B5\u180B-\u180F\u200B-\u200F\u202A-\u202E\u2060-\u206F\u2800\u3164\uFE00-\uFE0F\uFEFF\uFFA0\uFFF9-\uFFFB]|[\uDB40-\uDB43][\uDC00-\uDFFF]")]
    private static partial Regex Invisible();
}
