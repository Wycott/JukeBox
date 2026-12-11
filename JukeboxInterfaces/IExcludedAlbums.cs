namespace JukeboxInterfaces;

// An album is the folder a song is in, not including any subfolders.
public interface IExcludedAlbums
{
    // The albums and songs being excluded in this session.
    int AlbumCount { get; }
    int SongCount { get; }

    // Excludes the song's album from the next session onwards.
    // Returns the album's folder, or null if it was already excluded.
    string? ExcludeAlbumOf(string songPath);

    // Whether the song's album is excluded in this session.
    bool IsExcluded(string songPath);
}
