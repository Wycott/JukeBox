using JukeboxInterfaces;
using Moq;

namespace JukeboxDomain.Test;

public class SongSourcesTest
{
    [Fact]
    public void Constructor_InitializesSources()
    {
        // Arrange
        var displayMock = new Mock<IDisplay>();
        var sources = new List<string> { @"C:\Music\", @"D:\Songs\" };

        // Act
        var songSources = new SongSources(displayMock.Object, sources, new Mock<IExcludedAlbums>().Object, new Mock<IBanList>().Object);

        // Assert
        Assert.NotNull(songSources.Sources);
        Assert.Equal(2, songSources.Sources.Count);
    }

    [Fact]
    public void Constructor_DoesNotPerformIO()
    {
        // Arrange
        var displayMock = new Mock<IDisplay>();
        var sources = new List<string> { @"C:\Music\" };

        // Act
        _ = new SongSources(displayMock.Object, sources, new Mock<IExcludedAlbums>().Object, new Mock<IBanList>().Object);

        // Assert - no display calls in constructor
        displayMock.Verify(x => x.WriteYellowText(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public void DisplaySongCounts_ShowsCountForEachSource()
    {
        // Arrange
        var displayMock = new Mock<IDisplay>();
        var sources = new List<string> { @"C:\Music\", @"D:\Songs\" };
        var songSources = new SongSources(displayMock.Object, sources, new Mock<IExcludedAlbums>().Object, new Mock<IBanList>().Object);

        // Act
        songSources.DisplaySongCounts();

        // Assert
        displayMock.Verify(x => x.WriteYellowText(It.Is<string>(s => s.Contains("songs"))), Times.Exactly(sources.Count));
    }

    [Fact]
    public void DisplaySongCounts_CalledTwice_OnlyDisplaysOnce()
    {
        // Arrange
        var displayMock = new Mock<IDisplay>();
        var sources = new List<string> { @"C:\Music\" };
        var songSources = new SongSources(displayMock.Object, sources, new Mock<IExcludedAlbums>().Object, new Mock<IBanList>().Object);

        // Act
        songSources.DisplaySongCounts();
        songSources.DisplaySongCounts();

        // Assert
        displayMock.Verify(x => x.WriteYellowText(It.IsAny<string>()), Times.Once);
    }
}

public class SongSourcesEdgeCaseTest
{
    [Fact]
    public void AvailableSongCount_TotalsAllSourcesLessExcludedAlbumsAndBannedSongs()
    {
        var root = Directory.CreateTempSubdirectory("sources_").FullName;

        try
        {
            var first = Path.Combine(root, "First");
            var second = Path.Combine(root, "Second");
            var excludedSong = Path.Combine(first, "Excluded", "1.mp3");
            var bannedExcludedSong = Path.Combine(first, "Excluded", "4.mp3");
            var bannedSong = Path.Combine(second, "Kept", "5.mp3");

            foreach (var file in new[]
            {
                excludedSong,
                bannedExcludedSong,
                bannedSong,
                Path.Combine(first, "Kept", "2.mp3"),
                Path.Combine(second, "Kept", "3.m4a"),
                Path.Combine(second, "Kept", "cover.jpg")
            })
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                File.WriteAllText(file, "");
            }

            var excludedAlbumsMock = new Mock<IExcludedAlbums>();
            excludedAlbumsMock.Setup(x => x.IsExcluded(excludedSong)).Returns(true);
            excludedAlbumsMock.Setup(x => x.IsExcluded(bannedExcludedSong)).Returns(true);
            var banListMock = new Mock<IBanList>();
            banListMock.Setup(x => x.IsBanned(bannedSong)).Returns(true);
            banListMock.Setup(x => x.IsBanned(bannedExcludedSong)).Returns(true);
            banListMock.Setup(x => x.IsBanned(@"Z:\Gone\6.mp3")).Returns(true);
            var songSources = new SongSources(new Mock<IDisplay>().Object, [first, second], excludedAlbumsMock.Object, banListMock.Object);

            Assert.Equal(2, songSources.AvailableSongCount);
            Assert.Equal(1, songSources.BannedSongCount);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Constructor_WithEmptySources_InitializesEmptyList()
    {
        // Arrange
        var displayMock = new Mock<IDisplay>();

        // Act
        var songSources = new SongSources(displayMock.Object, new List<string>(), new Mock<IExcludedAlbums>().Object, new Mock<IBanList>().Object);

        // Assert
        Assert.Empty(songSources.Sources);
    }

    [Fact]
    public void DisplaySongCounts_WithEmptySources_DoesNotCallDisplay()
    {
        // Arrange
        var displayMock = new Mock<IDisplay>();
        var songSources = new SongSources(displayMock.Object, new List<string>(), new Mock<IExcludedAlbums>().Object, new Mock<IBanList>().Object);

        // Act
        songSources.DisplaySongCounts();

        // Assert
        displayMock.Verify(x => x.WriteYellowText(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public void DisplaySongCounts_WithNonExistentPath_ShowsZeroCount()
    {
        // Arrange
        var displayMock = new Mock<IDisplay>();
        var songSources = new SongSources(displayMock.Object, new List<string> { @"Z:\NonExistent\" }, new Mock<IExcludedAlbums>().Object, new Mock<IBanList>().Object);

        // Act
        songSources.DisplaySongCounts();

        // Assert
        displayMock.Verify(x => x.WriteYellowText(It.Is<string>(s => s.Contains("0 songs"))), Times.Once);
    }
}
