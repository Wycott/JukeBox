using JukeboxDomain.Helpers;
using JukeboxInterfaces;

namespace JukeboxDomain;

public class ExcludedAlbums : IExcludedAlbums
{
    private readonly string filePath;
    private readonly List<string> savedAlbums;

    // Fixed at start-up: albums excluded during a session only take effect in the next one.
    private readonly HashSet<string> activeAlbums;

    public ExcludedAlbums(string filePath)
    {
        this.filePath = filePath;
        savedAlbums = JsonFile.Load<List<string>>(filePath);
        activeAlbums = new HashSet<string>(savedAlbums, StringComparer.OrdinalIgnoreCase);
    }

    public int AlbumCount => activeAlbums.Count;

    public int SongCount => activeAlbums.Sum(SongFiles.CountInFolder);

    public string? ExcludeAlbumOf(string songPath)
    {
        var album = GetAlbum(songPath);

        if (savedAlbums.Contains(album, StringComparer.OrdinalIgnoreCase))
        {
            return null;
        }

        savedAlbums.Add(album);
        JsonFile.Save(filePath, savedAlbums);

        return album;
    }

    public bool IsExcluded(string songPath)
    {
        return activeAlbums.Contains(GetAlbum(songPath));
    }

    private static string GetAlbum(string songPath)
    {
        return Path.GetDirectoryName(songPath) ?? string.Empty;
    }
}
