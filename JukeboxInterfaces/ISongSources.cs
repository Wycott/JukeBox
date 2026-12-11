namespace JukeboxInterfaces;

public interface ISongSources
{
    IReadOnlyList<string> Sources { get; }

    // Every song in the sources, less those in excluded albums.
    int AvailableSongCount { get; }

    void DisplaySongCounts();
}