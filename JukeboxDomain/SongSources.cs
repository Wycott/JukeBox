using JukeboxDomain.Helpers;
using JukeboxInterfaces;

namespace JukeboxDomain;

public class SongSources(IDisplay display, List<string> sources, IExcludedAlbums excludedAlbums, IBanList banList) : ISongSources
{
    private bool songCountsDisplayed;

    // Scanning can be slow, so it is done once, when first needed.
    private readonly Lazy<List<SourceSongs>> songsBySource = new(() => sources
        .Select(source => new SourceSongs(source, SongFiles.Find(source, "*").ToList()))
        .ToList());

    public IReadOnlyList<string> Sources { get; } = sources;

    public int AvailableSongCount => NotExcludedSongs().Count(song => !banList.IsBanned(song));

    public int BannedSongCount => NotExcludedSongs().Count(banList.IsBanned);

    public void DisplaySongCounts()
    {
        if (songCountsDisplayed)
        {
            return;
        }

        songCountsDisplayed = true;

        foreach (var (source, songs) in songsBySource.Value)
        {
            display.WriteYellowText($"{source}: {songs.Count} songs");
        }
    }

    private IEnumerable<string> NotExcludedSongs()
    {
        return songsBySource.Value
            .SelectMany(source => source.Songs)
            .Where(song => !excludedAlbums.IsExcluded(song));
    }

    private sealed record SourceSongs(string Source, List<string> Songs);
}