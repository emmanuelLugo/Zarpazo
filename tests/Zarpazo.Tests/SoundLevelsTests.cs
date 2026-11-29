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
    public void A_video_with_sound_gives_levels_and_one_without_gives_none()
    {
        SoundLevels? levels = SoundLevels.Read(samples.WithSound);

        Assert.NotNull(levels);
        Assert.True(levels.Loud > 0.01, $"the sample has a tone, got {levels.Loud}");
        Assert.True(levels.Loudest(1, 2) > 0.01);
        Assert.Null(SoundLevels.Read(samples.Silent));
    }
}
