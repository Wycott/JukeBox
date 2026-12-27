namespace JukeboxInterfaces;

public interface ISongSources
{
    IReadOnlyList<string> Sources { get; }

    // Every song in the sources, less those in excluded albums and those banned.
    int AvailableSongCount { get; }

    // Songs in the sources that are banned, not counting those already in excluded albums.
    int BannedSongCount { get; }

    void DisplaySongCounts();
}