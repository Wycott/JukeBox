using AiAnnotations;

namespace JukeboxDomain.Test;

[AiGenerated]
public class ExcludedAlbumsTest : IDisposable
{
    private readonly string testRoot = Directory.CreateTempSubdirectory("excluded_").FullName;
    private readonly string filePath;
    private readonly string album;
    private readonly string song;

    public ExcludedAlbumsTest()
    {
        filePath = Path.Combine(testRoot, "excluded-albums.json");
        album = Path.Combine(testRoot, "Artist", "Album");
        song = Path.Combine(album, "01 Song.mp3");

        Directory.CreateDirectory(Path.Combine(album, "Bonus"));
        File.WriteAllText(song, "");
        File.WriteAllText(Path.Combine(album, "02 Another.m4a"), "");
        File.WriteAllText(Path.Combine(album, "cover.jpg"), "");
        File.WriteAllText(Path.Combine(album, "Bonus", "03 Extra.mp3"), "");
    }

    public void Dispose()
    {
        Directory.Delete(testRoot, recursive: true);
    }

    [Fact]
    public void ExcludeAlbumOf_OnlyTakesEffectInTheNextSession()
    {
        var thisSession = new ExcludedAlbums(filePath);

        var excluded = thisSession.ExcludeAlbumOf(song);

        Assert.Equal(album, excluded);
        Assert.False(thisSession.IsExcluded(song));
        Assert.Equal(0, thisSession.AlbumCount);
        Assert.Equal(0, thisSession.SongCount);

        var nextSession = new ExcludedAlbums(filePath);

        Assert.True(nextSession.IsExcluded(song));
        Assert.True(nextSession.IsExcluded(Path.Combine(album, "02 Another.m4a").ToUpperInvariant()));
    }

    [Fact]
    public void Counts_IncludeOnlyAudioFilesInTheAlbumFolder()
    {
        new ExcludedAlbums(filePath).ExcludeAlbumOf(song);

        var nextSession = new ExcludedAlbums(filePath);

        Assert.Equal(1, nextSession.AlbumCount);
        Assert.Equal(2, nextSession.SongCount);
    }

    [Fact]
    public void IsExcluded_ForOtherFolders_IsFalse()
    {
        new ExcludedAlbums(filePath).ExcludeAlbumOf(song);

        var nextSession = new ExcludedAlbums(filePath);

        Assert.False(nextSession.IsExcluded(Path.Combine(album, "Bonus", "03 Extra.mp3")));
        Assert.False(nextSession.IsExcluded(Path.Combine(testRoot, "Artist", "Single.mp3")));
        Assert.False(nextSession.IsExcluded(Path.Combine(testRoot, "Artist", "Album 2", "01 Song.mp3")));
    }

    [Fact]
    public void ExcludeAlbumOf_SameAlbumTwice_ReturnsNull()
    {
        var excludedAlbums = new ExcludedAlbums(filePath);
        excludedAlbums.ExcludeAlbumOf(song);

        Assert.Null(excludedAlbums.ExcludeAlbumOf(Path.Combine(album, "02 Another.m4a")));
        Assert.Equal(1, new ExcludedAlbums(filePath).AlbumCount);
    }

    [Fact]
    public void SongCount_WhenAlbumFolderIsMissing_IsZero()
    {
        new ExcludedAlbums(filePath).ExcludeAlbumOf(song);
        Directory.Delete(album, recursive: true);

        Assert.Equal(0, new ExcludedAlbums(filePath).SongCount);
    }
}
