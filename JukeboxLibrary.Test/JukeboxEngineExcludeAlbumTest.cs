using AiAnnotations;
using JukeboxInterfaces;
using JukeboxTypes;
using Moq;

namespace JukeboxLibrary.Test;

[AiGenerated]
public class JukeboxEngineExcludeAlbumTest
{
    private const string GoodSong = "good.mp3";
    private const string ExcludedSong = "excluded.mp3";

    private readonly Mock<ISongSources> songSources = new();
    private readonly Mock<ISongList> songList = new();
    private readonly Mock<ISongPlayer> songPlayer = new();
    private readonly Mock<IDisplay> display = new();
    private readonly Mock<IFavourites> favourites = new();
    private readonly Mock<IExcludedAlbums> excludedAlbums = new();

    private void Run(params string[] inputs)
    {
        var console = new Mock<IConsoleEngine>();
        var queue = new Queue<string>(inputs);
        console.Setup(x => x.ReadLine()).Returns(() => queue.TryDequeue(out var input) ? input : ":q");

        new JukeboxEngine(
            songSources.Object,
            songList.Object,
            SongPlayerMocks.WithSuccessfulPlayback(songPlayer).Object,
            display.Object,
            console.Object,
            favourites.Object,
            new Mock<IBanList>().Object,
            excludedAlbums.Object).Start();
    }

    private void SetupFavourites(int count, params string[] picks)
    {
        var queue = new Queue<string>(picks);
        favourites.Setup(x => x.Count).Returns(count);
        favourites.Setup(x => x.GetRandomFavourite()).Returns(() => new FavouriteEntry(queue.Dequeue(), 1));
    }

    [Theory]
    [InlineData(0, 0, "Excluded: 0 albums (0 songs)")]
    [InlineData(1, 1, "Excluded: 1 album (1 song)")]
    [InlineData(2, 23, "Excluded: 2 albums (23 songs)")]
    public void Start_ShowsExcludedCounts(int albums, int songs, string expected)
    {
        excludedAlbums.Setup(x => x.AlbumCount).Returns(albums);
        excludedAlbums.Setup(x => x.SongCount).Returns(songs);

        Run();

        display.Verify(x => x.WriteYellowText(expected), Times.Once);
    }

    [Theory]
    [InlineData(0, 0, "Available: 0 songs, 0 banned")]
    [InlineData(1, 1, "Available: 1 song, 1 banned")]
    [InlineData(4252, 37, "Available: 4252 songs, 37 banned")]
    public void Start_ShowsAvailableAndBannedCounts(int songs, int banned, string expected)
    {
        songSources.Setup(x => x.AvailableSongCount).Returns(songs);
        songSources.Setup(x => x.BannedSongCount).Returns(banned);

        Run();

        display.Verify(x => x.WriteYellowText(expected), Times.Once);
    }

    [Theory]
    [InlineData(":x")]
    [InlineData(":X")]
    public void X_ExcludesAlbumOfCurrentSong(string command)
    {
        SetupFavourites(1, GoodSong);
        excludedAlbums.Setup(x => x.ExcludeAlbumOf(GoodSong)).Returns("The Album");

        Run(":f", command);

        display.Verify(x => x.WriteYellowText("Excluded album from the next restart: The Album"), Times.Once);
    }

    [Fact]
    public void X_WhenAlreadyExcluded_ShowsError()
    {
        SetupFavourites(1, GoodSong);
        excludedAlbums.Setup(x => x.ExcludeAlbumOf(GoodSong)).Returns((string?)null);

        Run(":f", ":x");

        display.Verify(x => x.WriteError("Album is already excluded"), Times.Once);
    }

    [Fact]
    public void X_WhenNothingPlayed_ShowsError()
    {
        Run(":x");

        display.Verify(x => x.WriteError("No song has been played yet"), Times.Once);
        excludedAlbums.Verify(x => x.ExcludeAlbumOf(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public void X_AtPlayPrompt_ExcludesAlbumAndOffersNextSong()
    {
        songList.Setup(x => x.SongCollection).Returns([SongAt(ExcludedSong), SongAt(GoodSong)]);
        display.Setup(x => x.IsThisTheRightSong(ExcludedSong)).Returns(SongResponseType.ExcludeAlbum);
        display.Setup(x => x.IsThisTheRightSong(GoodSong)).Returns(SongResponseType.Yes);

        Run("pattern");

        excludedAlbums.Verify(x => x.ExcludeAlbumOf(ExcludedSong), Times.Once);
        songPlayer.Verify(x => x.PlaySong(GoodSong), Times.Once);
        songPlayer.Verify(x => x.PlaySong(ExcludedSong), Times.Never);
    }

    private static ISong SongAt(string path)
    {
        var song = new Mock<ISong>();
        song.Setup(x => x.FullPath).Returns(path);
        song.Setup(x => x.ShortenedPath).Returns(path);

        return song.Object;
    }

    [Fact]
    public void F_SkipsExcludedFavourites_EvenAcrossACycleBoundary()
    {
        // The playable favourite was already picked this cycle and comes last in the next one.
        SetupFavourites(3, ExcludedSong, ExcludedSong, ExcludedSong, ExcludedSong, GoodSong);
        excludedAlbums.Setup(x => x.IsExcluded(ExcludedSong)).Returns(true);

        Run(":f");

        songPlayer.Verify(x => x.PlaySong(GoodSong), Times.Once);
        songPlayer.Verify(x => x.PlaySong(ExcludedSong), Times.Never);
        display.Verify(x => x.WriteError(It.IsAny<string>()), Times.Never);
    }
}
