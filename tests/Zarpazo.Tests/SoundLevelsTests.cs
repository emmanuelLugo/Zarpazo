using Zarpazo.Recording;

namespace Zarpazo.Tests;

public class SoundLevelsTests(SampleVideos samples) : IClassFixture<SampleVideos>
{
    [Fact]
    public void The_loudest_level_of_a_stretch_is_found()
    {
        var levels = new SoundLevels([0f, 0.1f, 0.8f, 0.2f]);

        Assert.Equal(0.8f, levels.Loudest(0.02, 0.08));
        Assert.Equal(0.1f, levels.Loudest(0.02, 0.04));
        Assert.Equal(0f, levels.Loudest(5, 6)); // past the end
    }

    [Fact]
    public void Long_pauses_are_found_with_a_margin_by_the_voice_and_clicks_do_not_break_them()
    {
        // 1 s of voice, 2 s of hiss with a click in the middle, 1 s of voice, a short breath, 1 s of voice, 1 s of hiss.
        float[] levels = [.. Of(1, 0.2f), .. Of(1, 0.004f), .. Of(0.04, 0.3f), .. Of(0.96, 0.004f), .. Of(1, 0.2f), .. Of(0.4, 0.004f),
            .. Of(1, 0.2f), .. Of(1, 0.004f)];

        var pauses = new SoundLevels(levels).Silences();

        Assert.Equal(2, pauses.Count);
        Assert.Equal(1.25, pauses[0].Start, 6);
        Assert.Equal(2.8, pauses[0].End, 6);
        Assert.Equal(5.65, pauses[1].Start, 6);
        Assert.Equal(6.4, pauses[1].End, 6); // to the very end: nothing comes after to protect
    }

    [Fact]
    public void A_quiet_start_is_cut_from_the_first_moment_and_a_recording_with_no_voice_is_left_alone()
    {
        var pauses = new SoundLevels([.. Of(1, 0f), .. Of(1, 0.2f)]).Silences();

        Assert.Equal((0d, 0.8), (pauses.Single().Start, Math.Round(pauses.Single().End, 6)));
        Assert.Empty(new SoundLevels([.. Of(3, 0.003f)]).Silences()); // only hiss
        Assert.Empty(new SoundLevels([.. Of(3, 0.2f)]).Silences()); // only voice
    }

    private static IEnumerable<float> Of(double seconds, float level) =>
        Enumerable.Repeat(level, (int)Math.Round(seconds / SoundLevels.BlockSeconds));

    [Fact]
    public void A_video_with_sound_gives_levels_and_one_without_gives_none()
    {
        SoundLevels? levels = SoundLevels.Read(samples.WithSound);

        Assert.NotNull(levels);
        Assert.True(levels.Loud > 0.01, $"the sample has a tone, got {levels.Loud}");
        Assert.True(levels.Loudest(1, 2) > 0.01);
        Assert.Null(SoundLevels.Read(samples.Silent));
    }
}
