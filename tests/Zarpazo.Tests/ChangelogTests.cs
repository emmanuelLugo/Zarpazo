using Zarpazo.Update;

namespace Zarpazo.Tests;

public sealed class ChangelogTests
{
    private const string Text = """
        # Cambios

        ## [Sin publicar]
        - Todavía no

        ## [0.3.0] - 2026-11-03

        ### Añadido
        - Tres

        ## [0.2.0] - 2026-11-02
        - Dos

        ## [0.1.0] - 2026-11-01
        - Uno

        [0.1.0]: https://example.com
        """;

    [Fact]
    public void Each_released_version_is_read_with_its_date_and_text()
    {
        IReadOnlyList<ReleaseNotes> notes = Changelog.Parse(Text.Replace("\n", "\r\n"));

        Assert.Equal([new Version(0, 3, 0), new Version(0, 2, 0), new Version(0, 1, 0)], notes.Select(note => note.Version));
        Assert.Equal("2026-11-03", notes[0].Date);
        Assert.Equal("### Añadido\n- Tres", notes[0].Body);
        Assert.Equal("- Uno", notes[2].Body);
    }

    [Fact]
    public void An_update_brings_the_versions_after_the_old_one_up_to_the_new_one()
    {
        IReadOnlyList<ReleaseNotes> brought = Changelog.Between(Changelog.Parse(Text), new Version(0, 1, 0), new Version(0, 3, 0));

        Assert.Equal([new Version(0, 3, 0), new Version(0, 2, 0)], brought.Select(note => note.Version));
    }

    [Fact]
    public void The_app_carries_the_projects_changelog()
    {
        Assert.Contains(Changelog.Read(), note => note.Version == new Version(0, 14, 0) && note.Body.Length > 0);
    }

    [Fact]
    public void The_notes_window_shows_one_card_per_version()
    {
        Sta.Run(() =>
        {
            var window = new Shell.NotesWindow("Novedades", "", Changelog.Parse(Text), new Version(0, 2, 0));

            Assert.Equal(3, window.Versions.Children.Count);
            window.Close();
        });
    }
}
