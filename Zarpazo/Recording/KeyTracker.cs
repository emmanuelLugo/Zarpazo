namespace Zarpazo.Recording;

/// <summary>Watches the keyboard and writes down the shortcuts pressed, and says which of them show at each moment.</summary>
internal sealed class KeyTracker(IInputState input)
{
    private const int ShownMilliseconds = 1600;
    private const int MaxShown = 3;
    private const int FirstKey = 0x08;
    private const int LastKey = 0xFE;

    private readonly bool[] _wasDown = new bool[LastKey + 1];
    private readonly List<KeyPress> _presses = [];
    private long _now;

    /// <summary>Looks at the keyboard once; call it for every picture taken.</summary>
    public void Update(long timeMs)
    {
        _now = timeMs;
        bool control = input.IsDown(KeyLabels.Control);
        bool alt = input.IsDown(KeyLabels.Alt);
        bool shift = input.IsDown(KeyLabels.Shift);
        bool windows = input.IsDown(KeyLabels.LeftWindows) || input.IsDown(KeyLabels.RightWindows);

        for (int key = FirstKey; key <= LastKey; key++)
        {
            bool down = input.IsDown(key);
            bool justPressed = down && !_wasDown[key];
            _wasDown[key] = down;

            if (!justPressed || KeyLabels.IsModifier(key) || KeyLabels.IsMouseButton(key))
            {
                continue;
            }

            if (KeyLabels.Describe(key, control, alt, shift, windows) is { } label)
            {
                _presses.Add(new KeyPress(timeMs, label));
            }
        }
    }

    /// <summary>Every shortcut pressed so far, oldest first.</summary>
    public IReadOnlyList<KeyPress> Presses => _presses;

    /// <summary>What to draw now (see <see cref="Shown"/>).</summary>
    public IReadOnlyList<(string Label, int Count)> Current => Shown(_presses, _now);

    /// <summary>
    /// What shows at <paramref name="timeMs"/>: the last few shortcuts pressed lately, oldest first, with how many times in a
    /// row each was pressed; empty when there is nothing to show.
    /// </summary>
    /// <param name="presses">Oldest first.</param>
    public static IReadOnlyList<(string Label, int Count)> Shown(IReadOnlyList<KeyPress> presses, long timeMs)
    {
        // How many had been pressed by then.
        int low = 0, high = presses.Count;
        while (low < high)
        {
            int middle = (low + high) / 2;
            if (presses[middle].TimeMs <= timeMs)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        var shown = new List<(string Label, int Count)>();
        for (int last = low - 1; last >= 0 && shown.Count < MaxShown && timeMs - presses[last].TimeMs <= ShownMilliseconds;)
        {
            // The same one again while it was still on show is counted, not listed twice.
            int first = last;
            while (first > 0 && presses[first - 1].Label == presses[last].Label && presses[first].TimeMs - presses[first - 1].TimeMs <= ShownMilliseconds)
            {
                first--;
            }
            shown.Add((presses[last].Label, last - first + 1));
            last = first - 1;
        }
        shown.Reverse();
        return shown;
    }
}
