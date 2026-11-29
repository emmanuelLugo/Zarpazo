using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using Zarpazo.Theme;
using Zarpazo.Update;

namespace Zarpazo.Shell;

/// <summary>What changed, version by version, newest first. There is only ever one of these open.</summary>
public partial class NotesWindow : Window
{
    private static NotesWindow? _open;

    /// <param name="next">The version that is installed next, marked as such.</param>
    internal NotesWindow(string heading, string subheading, IEnumerable<ReleaseNotes> notes, Version? next = null)
    {
        InitializeComponent();
        TitleBarTheme.Follow(this);
        Heading.Text = heading;
        Subheading.Text = subheading;
        foreach (ReleaseNotes note in notes.OrderByDescending(note => note.Version))
        {
            Versions.Children.Add(Card(note, note.Version == next));
        }
        if (Versions.Children.Count == 0)
        {
            Versions.Children.Add(Secondary("No hay notas para esta versión.", new Thickness(0)));
        }
    }

    internal static void Open(string heading, string subheading, IReadOnlyList<ReleaseNotes> notes, Version? next = null)
    {
        _open?.Close();
        var window = new NotesWindow(heading, subheading, notes, next);
        window.Closed += (_, _) =>
        {
            if (_open == window)
            {
                _open = null;
            }
        };
        _open = window;
        window.Show();
        // Asked from the update card, which never takes the focus: without this the window can open behind everything.
        window.Topmost = true;
        window.Topmost = false;
        window.Activate();
    }

    /// <summary>
    /// What is still to come: every version newer than this one. An update remembered from an earlier run has no notes until
    /// GitHub is asked; if that fails, its page opens in the browser.
    /// </summary>
    internal static async Task OpenPendingAsync(UpdateService updates)
    {
        if (updates.Pending.Count == 0)
        {
            await updates.CheckAsync();
        }

        if (updates.Pending.Count > 0)
        {
            Open("Lo que viene", $"Tienes la versión {AppVersion.Current}. Se instalan de una en una, en orden.",
                updates.Pending.Select(release => new ReleaseNotes(release.Version, release.Date, release.Notes)).ToList(),
                updates.Available?.Version);
        }
        else if (updates.Available is { } release)
        {
            Process.Start(new ProcessStartInfo(release.PageUrl) { UseShellExecute = true });
        }
    }

    // The little of Markdown that CHANGELOG.md uses: "### " headings, "- " items and plain lines.
    private static UIElement Card(ReleaseNotes note, bool isNext)
    {
        var panel = new StackPanel { Margin = new Thickness(18, 14, 18, 16) };
        string title = $"Versión {note.Version}" + (isNext ? " · la siguiente" : "");
        panel.Children.Add(new TextBlock { Text = title, FontSize = 16, FontWeight = FontWeights.SemiBold });
        if (note.Date.Length > 0)
        {
            panel.Children.Add(Secondary(note.Date, new Thickness(0, 2, 0, 0)));
        }

        foreach (string raw in note.Body.Split('\n'))
        {
            string line = raw.Replace("**", "").Replace("`", "").Trim();
            if (line.StartsWith('#'))
            {
                TextBlock section = Secondary(line.TrimStart('#', ' ').ToUpperInvariant(), new Thickness(0, 14, 0, 2));
                section.FontWeight = FontWeights.SemiBold;
                section.FontSize = 11;
                panel.Children.Add(section);
            }
            else if (line.StartsWith("- ", StringComparison.Ordinal))
            {
                var item = new DockPanel { Margin = new Thickness(0, 5, 0, 0) };
                item.Children.Add(Secondary("•", new Thickness(2, 0, 9, 0)));
                item.Children.Add(new TextBlock { Text = line[2..], TextWrapping = TextWrapping.Wrap });
                panel.Children.Add(item);
            }
            else if (line.Length > 0)
            {
                panel.Children.Add(new TextBlock { Text = line, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) });
            }
        }

        var card = new Border { BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Margin = new Thickness(0, 0, 0, 12), Child = panel };
        card.SetResourceReference(Border.BackgroundProperty, "Surface");
        card.SetResourceReference(Border.BorderBrushProperty, "Border");
        return card;
    }

    private static TextBlock Secondary(string text, Thickness margin)
    {
        var block = new TextBlock { Text = text, Margin = margin };
        block.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
        return block;
    }

    private void OnClose(object sender, RoutedEventArgs e) => Close();
}
