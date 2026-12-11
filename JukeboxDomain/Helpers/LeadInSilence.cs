using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace JukeboxDomain.Helpers;

public static class LeadInSilence
{
    public static ISampleProvider AddTo(ISampleProvider source, TimeSpan duration)
    {
        if (duration <= TimeSpan.Zero)
        {
            return source;
        }

        return new OffsetSampleProvider(source) { DelayBy = duration };
    }
}
