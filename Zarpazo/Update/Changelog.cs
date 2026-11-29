using System.IO;

namespace Zarpazo.Update;

/// <summary>The project's CHANGELOG.md, carried inside the app so what changed can be read with no network.</summary>
internal static class Changelog
{
    /// <summary>The released versions in the file, newest first as they are written. "Sin publicar" is left out.</summary>
    public static IReadOnlyList<ReleaseNotes> Parse(string text)
    {
        var notes = new List<ReleaseNotes>();
        ReleaseNotes? current = null;
        foreach (string line in text.Split('\n').Select(line => line.TrimEnd('\r')))
        {
            // "## [0.14.0] - 2026-11-26" opens a version; the "[0.1.0]: https://…" links at the end close the last one.
            if (line.StartsWith("## ", StringComparison.Ordinal) || (line.StartsWith('[') && line.Contains("]: ")))
            {
                Add();
                int open = line.IndexOf('['), close = line.IndexOf(']');
                if (line.StartsWith('#') && open >= 0 && close > open && AppVersion.TryParse(line[(open + 1)..close], out Version version))
                {
                    current = new ReleaseNotes(version, line[(close + 1)..].Trim(' ', '-'), "");
                }
            }
            else if (current != null)
            {
                current = current with { Body = current.Body + line + "\n" };
            }
        }
        Add();
        return notes;

        void Add()
        {
            if (current != null)
            {
                notes.Add(current with { Body = current.Body.Trim() });
                current = null;
            }
        }
    }

    /// <summary>Every version this copy of Zarpazo knows about.</summary>
    public static IReadOnlyList<ReleaseNotes> Read()
    {
        using Stream stream = typeof(Changelog).Assembly.GetManifestResourceStream("CHANGELOG.md")!;
        using var reader = new StreamReader(stream);
        return Parse(reader.ReadToEnd());
    }

    /// <summary>The versions after <paramref name="after"/> and up to <paramref name="upTo"/>: what an update brought.</summary>
    public static IReadOnlyList<ReleaseNotes> Between(IEnumerable<ReleaseNotes> notes, Version after, Version upTo) =>
        notes.Where(note => note.Version > after && note.Version <= upTo).ToList();
}
