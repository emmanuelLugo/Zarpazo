namespace Zarpazo.Recording;

/// <summary>
/// The clock of a video made of pieces of a recording, one after the other in any order, each at its own speed. Turns a
/// moment of the finished video into the moment of the recording to show.
/// </summary>
internal sealed class PlayClock
{
    private readonly VideoSegment[] _pieces;
    private readonly double[] _playStarts;

    public PlayClock(IReadOnlyList<VideoSegment> pieces)
    {
        _pieces = pieces.ToArray();
        _playStarts = new double[_pieces.Length];
        double play = 0;
        for (int i = 0; i < _pieces.Length; i++)
        {
            _playStarts[i] = play;
            play += _pieces[i].PlayLength;
        }
        Duration = play;
    }

    /// <summary>How long the finished video lasts.</summary>
    public double Duration { get; }

    /// <summary>How many pieces there are.</summary>
    public int Count => _pieces.Length;

    /// <summary>The piece <paramref name="index"/>.</summary>
    public VideoSegment Piece(int index) => _pieces[index];

    /// <summary>Where in the finished video the piece <paramref name="index"/> begins.</summary>
    public double PlayStart(int index) => _playStarts[index];

    /// <summary>The moment of the recording shown at <paramref name="play"/> seconds of the finished video.</summary>
    public double ToInput(double play)
    {
        if (_pieces.Length == 0)
        {
            return 0;
        }

        // The last piece that has begun by then.
        int i = Array.BinarySearch(_playStarts, play);
        i = i >= 0 ? i : Math.Max(0, ~i - 1);
        return _pieces[i].ToOriginal(play - _playStarts[i]);
    }
}
