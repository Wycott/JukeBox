using AiAnnotations;
using JukeboxInterfaces;
using Moq;

namespace JukeboxLibrary.Test;

[AiGenerated]
public class JukeboxEngineTerseCommandsTest
{
    private readonly Mock<ISongSources> songSources = new();
    private readonly Mock<ISongList> songList = new();
    private readonly Mock<IDisplay> display = new();
    private readonly Mock<IConsoleEngine> console = new();
    private int linesRead;

    public JukeboxEngineTerseCommandsTest()
    {
        // Searches find nothing, so a pattern goes straight back to the prompt.
        songList.Setup(x => x.SongCollection).Returns(new List<ISong>());
    }

    // Types each input in turn, then ":q" (which quits in either mode).
    private void Run(params string[] inputs)
    {
        var queue = new Queue<string>(inputs);
        console.Setup(x => x.ReadLine()).Returns(() =>
        {
            linesRead++;
            return queue.TryDequeue(out var input) ? input : ":q";
        });

        new JukeboxEngine(
            songSources.Object,
            songList.Object,
            SongPlayerMocks.WithSuccessfulPlayback(null).Object,
            display.Object,
            console.Object,
            new Mock<IFavourites>().Object,
            new Mock<IBanList>().Object,
            new Mock<IExcludedAlbums>().Object).Start();
    }

    [Fact]
    public void ByDefault_LoneLetterIsSearchedFor()
    {
        Run("q");

        songList.Verify(x => x.Build(songSources.Object, "q"), Times.Once);
    }

    [Theory]
    [InlineData(":p")]
    [InlineData(":P")]
    public void P_TurnsTerseCommandsOn(string command)
    {
        Run(command);

        display.Verify(x => x.WriteYellowText("Terse commands on: type commands without the ':' (p to turn off)"), Times.Once);
    }

    [Theory]
    [InlineData("q")]
    [InlineData("Q")]
    public void WhenOn_LoneCommandLetterRunsTheCommand(string command)
    {
        Run(":p", command);

        Assert.Equal(2, linesRead);
        songList.Verify(x => x.Build(It.IsAny<ISongSources>(), It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public void WhenOn_PrefixedCommandsStillWork()
    {
        Run(":p", ":?");

        console.Verify(x => x.WriteALine("Commands:"), Times.Exactly(2));
    }

    [Theory]
    [InlineData("queen")]
    [InlineData("a")]
    public void WhenOn_OtherInputIsSearchedFor(string pattern)
    {
        Run(":p", pattern);

        songList.Verify(x => x.Build(songSources.Object, pattern), Times.Once);
    }

    [Theory]
    [InlineData("p")]
    [InlineData(":p")]
    public void WhenOn_PTurnsTerseCommandsOff(string command)
    {
        Run(":p", command, "q");

        display.Verify(x => x.WriteYellowText("Terse commands off: commands need the ':' again"), Times.Once);
        songList.Verify(x => x.Build(songSources.Object, "q"), Times.Once);
    }

    [Fact]
    public void Help_ByDefault_ShowsColonPrefix()
    {
        Run();

        console.Verify(x => x.WriteALine("  :q  - Quit"), Times.Once);
        console.Verify(x => x.WriteALine("  :p  - Turn terse commands on (type commands without the ':')"), Times.Once);
    }

    [Fact]
    public void Help_WhenOn_ShowsCommandsWithoutColon()
    {
        Run(":p", "?");

        console.Verify(x => x.WriteALine("  q   - Quit"), Times.Once);
        console.Verify(x => x.WriteALine("  p   - Turn terse commands off (commands need the ':' again)"), Times.Once);
        console.Verify(x => x.WriteALine("  :q  - Quit"), Times.Once);
    }
}
