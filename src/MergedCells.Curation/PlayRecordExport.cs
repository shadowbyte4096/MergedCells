using System.Text.Json;
using MergedCells.Core;

namespace MergedCells.Curation;

// The Supabase CLI's JSON output of the play records: a list of rows, [{"record": "<one record>"}, …], or from an agent's
// shell the same list under "rows" with other keys beside it. A row that doesn't read (a newer version, a broken line)
// is counted and skipped, never fatal
internal sealed record PlayRecordExport(IReadOnlyList<PlayRecord> Records, int Unreadable)
{
    private const char ByteOrderMark = (char)0xFEFF;

    public static PlayRecordExport Parse(string text)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(text.TrimStart(ByteOrderMark));
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"The export isn't JSON: {exception.Message}", exception);
        }
        using (document)
        {
            var root = document.RootElement;
            var rows = root;
            if (root.ValueKind != JsonValueKind.Array
                && (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("rows", out rows) || rows.ValueKind != JsonValueKind.Array))
            {
                throw new InvalidDataException("The export isn't a list of rows.");
            }
            var records = new List<PlayRecord>();
            var unreadable = 0;
            foreach (var row in rows.EnumerateArray())
            {
                if (row.ValueKind != JsonValueKind.Object
                    || !row.TryGetProperty("record", out var line)
                    || line.ValueKind != JsonValueKind.String)
                {
                    throw new InvalidDataException("A row of the export has no \"record\" text.");
                }
                try
                {
                    records.Add(PlayRecordFile.Parse(line.GetString()!));
                }
                catch (Exception exception) when (exception is JsonException or InvalidMapException or NewerPlayRecordException)
                {
                    unreadable++;
                }
            }
            return new PlayRecordExport(records, unreadable);
        }
    }
}
