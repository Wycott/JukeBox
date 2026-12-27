using JukeboxTypes;

namespace JukeboxInterfaces;

public interface IDisplay
{
    void FlowerBox();

    void WriteYellowText(string data);

    SongResponseType IsThisTheRightSong(string candidate);

    void WriteError(string errorMessage);
}