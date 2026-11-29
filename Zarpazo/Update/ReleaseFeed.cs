using System.Globalization;
using System.Text.Json;

namespace Zarpazo.Update;

/// <summary>Where releases come from, and a reader for what GitHub's list of releases returns.</summary>
internal static class ReleaseFeed
{
    // shortcut: only the 100 newest releases are read, someone further behind starts at the oldest of those; page through them if that happens.
    public static string ListUrl { get; } = TestOverrides.Get("FEED") ?? "https://api.github.com/repos/emmanuelLugo/Zarpazo/releases?per_page=100";

    /// <summary>The installer is only ever downloaded from here: a link anywhere else in the answer is ignored.</summary>
    public static string DownloadPrefix { get; } = TestOverrides.Get("DOWNLOADS") ?? "https://github.com/emmanuelLugo/Zarpazo/releases/download/";

    public const string ReleasesPage = "https://github.com/emmanuelLugo/Zarpazo/releases/latest";

    private const string PagePrefix = "https://github.com/emmanuelLugo/Zarpazo/";
    private const string DigestPrefix = "sha256:";

    /// <summary>The published releases in the answer; drafts, pre-releases and tags that are not versions are left out.</summary>
    /// <exception cref="JsonException">The text is not a JSON list.</exception>
    public static IReadOnlyList<ReleaseInfo> ParseList(string json)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        return document.RootElement.ValueKind == JsonValueKind.Array
            ? document.RootElement.EnumerateArray().Select(Read).OfType<ReleaseInfo>().ToList()
            : throw new JsonException("Not a list of releases.");
    }

    private static ReleaseInfo? Read(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object || Flag(root, "draft") || Flag(root, "prerelease"))
        {
            return null;
        }

        string? tag = Text(root, "tag_name");
        if (!AppVersion.TryParse(tag, out Version version))
        {
            return null;
        }

        string page = Text(root, "html_url") ?? "";
        if (!page.StartsWith(PagePrefix, StringComparison.Ordinal))
        {
            page = ReleasesPage;
        }

        // The versioned name never changes meaning, unlike Zarpazo-Setup.exe, which always points at the newest.
        string setupName = $"Zarpazo-Setup-{tag!.Trim().TrimStart('v', 'V')}.exe";
        string? setupUrl = null;
        long setupSize = 0;
        string? sha256 = null;
        if (root.TryGetProperty("assets", out JsonElement assets) && assets.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement asset in assets.EnumerateArray())
            {
                string? url = Text(asset, "browser_download_url");
                if (!string.Equals(Text(asset, "name"), setupName, StringComparison.OrdinalIgnoreCase)
                    || url == null || !url.StartsWith(DownloadPrefix, StringComparison.Ordinal))
                {
                    continue;
                }

                setupUrl = url;
                setupSize = asset.TryGetProperty("size", out JsonElement size) && size.TryGetInt64(out long bytes) ? bytes : 0;
                sha256 = Hash(Text(asset, "digest"));
                break;
            }
        }

        string published = Text(root, "published_at") ?? "";
        return new ReleaseInfo(version, tag.Trim(), page, Text(root, "body") ?? "", setupUrl, setupSize, sha256,
            published.Length >= 10 ? published[..10] : ""); // "2026-11-26T18:00:00Z": the day is enough
    }

    /// <summary>
    /// The release a remembered tag stands for, without asking GitHub: its installer link follows from the tag. Null when the
    /// tag is not a version or the hash is not a SHA-256.
    /// </summary>
    public static ReleaseInfo? ForTag(string? tag, long setupSize, string? sha256)
    {
        if (!AppVersion.TryParse(tag, out Version version) || sha256 == null || sha256.Length != 64 || !sha256.All(Uri.IsHexDigit))
        {
            return null;
        }

        string clean = tag!.Trim();
        string setupName = $"Zarpazo-Setup-{clean.TrimStart('v', 'V')}.exe";
        return new ReleaseInfo(version, clean, $"{PagePrefix}releases/tag/{clean}", "", $"{DownloadPrefix}{clean}/{setupName}", setupSize,
            sha256.ToLower(CultureInfo.InvariantCulture));
    }

    // "sha256:" followed by 64 hex digits; anything else means the hash can't be relied on.
    private static string? Hash(string? digest)
    {
        if (digest == null || !digest.StartsWith(DigestPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        string hex = digest[DigestPrefix.Length..].ToLower(CultureInfo.InvariantCulture);
        return hex.Length == 64 && hex.All(Uri.IsHexDigit) ? hex : null;
    }

    private static string? Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static bool Flag(JsonElement element, string name) =>
        element.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.True;
}
