using JukeboxDomain.Helpers;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace JukeboxDomain.Test.Helpers;

public class LeadInSilenceTest
{
    private const int SampleRate = 1000;
    private const int SongSamples = 500;

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void AddTo_PlaysSilenceThenTheWholeSong(int channels)
    {
        var result = ReadAll(LeadInSilence.AddTo(CreateSong(channels), TimeSpan.FromMilliseconds(250)));

        var silentSamples = 250 * channels;

        Assert.Equal(silentSamples + SongSamples, result.Count);
        Assert.All(result.Take(silentSamples), sample => Assert.Equal(0f, sample));
        Assert.Equal(Song(), result.Skip(silentSamples));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void AddTo_WithNoDuration_ReturnsSourceUnchanged(int seconds)
    {
        var source = CreateSong(1);

        var result = LeadInSilence.AddTo(source, TimeSpan.FromSeconds(seconds));

        Assert.Same(source, result);
    }

    private static IEnumerable<float> Song()
    {
        return Enumerable.Range(1, SongSamples).Select(x => x / 1000f);
    }

    private static ISampleProvider CreateSong(int channels)
    {
        var bytes = Song().SelectMany(BitConverter.GetBytes).ToArray();
        var format = WaveFormat.CreateIeeeFloatWaveFormat(SampleRate, channels);

        return new RawSourceWaveStream(new MemoryStream(bytes), format).ToSampleProvider();
    }

    private static List<float> ReadAll(ISampleProvider provider)
    {
        var all = new List<float>();
        var buffer = new float[64];
        int read;

        while ((read = provider.Read(buffer.AsSpan())) > 0)
        {
            all.AddRange(buffer.Take(read));
        }

        return all;
    }
}
