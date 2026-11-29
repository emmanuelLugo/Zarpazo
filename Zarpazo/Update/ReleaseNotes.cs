namespace Zarpazo.Update;

/// <summary>What changed in one version.</summary>
/// <param name="Date">The day it came out, as "2026-11-26"; empty when unknown.</param>
/// <param name="Body">Markdown as in CHANGELOG.md: "### " headings and "- " items.</param>
internal sealed record ReleaseNotes(Version Version, string Date, string Body);
