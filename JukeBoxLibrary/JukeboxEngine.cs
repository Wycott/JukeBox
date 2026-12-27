using JukeboxInterfaces;
using JukeboxTypes;

namespace JukeboxLibrary;

public class JukeboxEngine(
    ISongSources songSources,
    ISongList songList,
    ISongPlayer songPlayer,
    IDisplay displayEngine,
    IConsoleEngine consoleEngine,
    IFavourites favourites,
    IBanList banList,
    IExcludedAlbums excludedAlbums,
    int favouritesPageSize = 20,
    TimeSpan interSongDelay = default)
    : IJukeboxEngine
{
    private IConsoleEngine ConsoleEngine { get; } = consoleEngine;
    private ISongSources SongSources { get; } = songSources;
    private ISongList SongList { get; } = songList;
    private ISongPlayer SongPlayer { get; } = songPlayer;
    private IDisplay DisplayEngine { get; } = displayEngine;
    private IFavourites Favourites { get; } = favourites;
    private IBanList BanList { get; } = banList;
    private IExcludedAlbums ExcludedAlbums { get; } = excludedAlbums;

    private string lastPattern = string.Empty;
    private bool lastRequestWasRandom;
    private string lastPlayedSong = string.Empty;
    private bool inFavouritesMode;
    private bool stopped;

    // When on, commands can be typed without the ':' prefix (":p" or "p" toggles it).
    private bool terseCommands;

    private const string CommandLetters = "qlfrtbexsnp?";

    // Bumped on every play attempt, so a pause before an automatic play can tell
    // whether the user started something else while it was waiting.
    private int playGeneration;

    // Songs finishing are reported on a background thread, so anything that plays songs
    // or changes engine state holds this lock.
    private readonly Lock stateLock = new();

    private const string Prompt = "Enter pattern or command ";

    public void Start(CancellationToken cancellationToken = default)
    {
        SongPlayer.SongFinished += OnSongFinished;

        try
        {
            LetTheMusicPlay(cancellationToken);
        }
        finally
        {
            SongPlayer.SongFinished -= OnSongFinished;

            lock (stateLock)
            {
                stopped = true;
            }
        }
    }

    private void OnSongFinished(object? sender, EventArgs e)
    {
        int generationBeforePause;

        lock (stateLock)
        {
            if (stopped || !inFavouritesMode)
            {
                return;
            }

            generationBeforePause = playGeneration;

            if (interSongDelay > TimeSpan.Zero)
            {
                ConsoleEngine.WriteALine();
                ConsoleEngine.WriteText("Queuing the next song...");
            }
        }

        // Pause outside the lock so the user can still type commands meanwhile.
        if (interSongDelay > TimeSpan.Zero)
        {
            Thread.Sleep(interSongDelay);
        }

        lock (stateLock)
        {
            // During the pause the user may have quit, searched for a song (leaving
            // favourites mode) or played one with :f or :n; any of those wins.
            if (stopped || !inFavouritesMode || playGeneration != generationBeforePause)
            {
                return;
            }

            if (PlayNextFavouriteAutomatically())
            {
                // The song info was printed over the waiting prompt, so show it again.
                ConsoleEngine.WriteText(Prompt);
            }
        }
    }

    private bool PlayNextFavouriteAutomatically()
    {
        // Picks that are skipped (similar to banned) or fail to play shouldn't end the run,
        // but give up after one full pass so a list of unplayable songs can't loop forever.
        var attempts = Favourites.Count;

        for (var i = 0; i < attempts && inFavouritesMode; i++)
        {
            if (PlayRandomFavourite(out var selectedSong) != JukeboxStateType.PlaySong)
            {
                continue;
            }

            if (PlaySongCore(selectedSong))
            {
                return true;
            }
        }

        return false;
    }

    private void LetTheMusicPlay(CancellationToken cancellationToken)
    {
        var selectedPattern = string.Empty;
        var selectedSong = string.Empty;

        var jukeboxState = JukeboxStateType.ShowTitleBox;

        while (jukeboxState != JukeboxStateType.Exit && !cancellationToken.IsCancellationRequested)
        {
            switch (jukeboxState)
            {
                case JukeboxStateType.ShowTitleBox:
                    jukeboxState = ShowTitleBox();
                    break;
                case JukeboxStateType.RequestSong:
                    jukeboxState = RequestSong(out selectedPattern, out selectedSong);
                    break;
                case JukeboxStateType.FindSong:
                    jukeboxState = FindSong(selectedPattern);
                    break;
                case JukeboxStateType.SelectVersion:
                    jukeboxState = SelectVersion(out selectedSong);
                    break;
                case JukeboxStateType.PlaySong:
                    lock (stateLock)
                    {
                        jukeboxState = PlaySong(selectedSong);
                    }
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }
    }

    private JukeboxStateType PlaySong(string selectedSong)
    {
        PlaySongCore(selectedSong);

        return JukeboxStateType.RequestSong;
    }

    private bool PlaySongCore(string selectedSong)
    {
        // The selected song becomes "current" even when it fails, so :r and :b act on it
        // rather than on whatever played before.
        lastPlayedSong = selectedSong;
        playGeneration++;

        if (!SongPlayer.PlaySong(selectedSong))
        {
            RemoveMissingFavourite(selectedSong);
            return false;
        }

        var countBefore = Favourites.Count;

        Favourites.RecordPlay(selectedSong);
        WarnIfNewSongTookFavouritesOverLimit(countBefore);

        if (inFavouritesMode)
        {
            AnnounceFavourite(selectedSong);
        }

        return true;
    }

    private void AnnounceFavourite(string selectedSong)
    {
        // Ranked after the play is recorded: this play can move the song up the list,
        // and a rank taken before it would already be out of date.
        var rank = Favourites.GetRank(selectedSong);
        var fileName = Path.GetFileName(selectedSong);

        ConsoleEngine.WriteALine();
        ConsoleEngine.WriteText(rank == null ? "Playing: " : $"Playing {rank} of {Favourites.Count}: ");
        DisplayEngine.WriteYellowText(fileName);
    }

    private void WarnIfNewSongTookFavouritesOverLimit(int countBefore)
    {
        // Only a new song grows the list; replaying a favourite doesn't need a warning.
        var addedNewSong = Favourites.Count > countBefore;

        if (addedNewSong && Favourites.Count > Favourites.MaxFavourites)
        {
            DisplayEngine.WriteError(
                $"Favourites is over its limit ({Favourites.Count} of {Favourites.MaxFavourites}) - use {CommandPrefix}t to trim");
        }
    }

    private void RemoveMissingFavourite(string selectedSong)
    {
        // A favourite whose file no longer exists would otherwise keep being picked by :f and :n.
        // Files that exist but fail (codec, device) are kept, since the failure may be temporary.
        if (!inFavouritesMode)
        {
            return;
        }

        var fileName = Path.GetFileName(selectedSong);

        if (File.Exists(selectedSong))
        {
            // Favourites aren't announced until they play, so name the one that failed.
            DisplayEngine.WriteYellowText($"Couldn't play favourite: {fileName}");
            return;
        }

        Favourites.Remove(selectedSong);

        DisplayEngine.WriteYellowText($"Removed missing file from favourites: {fileName}");
    }

    private JukeboxStateType SelectVersion(out string selectedSong)
    {
        selectedSong = string.Empty;

        var userCancelled = false;

        foreach (var song in SongList.SongCollection)
        {
            var similarBanned = BanList.IsSimilarToBanned(song.FullPath);

            if (similarBanned != null)
            {
                var skippedName = Path.GetFileName(song.FullPath);
                var bannedName = Path.GetFileName(similarBanned);
               
                DisplayEngine.WriteYellowText($"  Skipped: {skippedName} (similar to banned: {bannedName})");
                continue;
            }

            var response = DisplayEngine.IsThisTheRightSong(song.ShortenedPath);

            if (response == SongResponseType.Cancel)
            {
                userCancelled = true;
                break;
            }

            if (response == SongResponseType.Ban)
            {
                BanList.Ban(song.FullPath);
             
                var fileName = Path.GetFileName(song.FullPath);
                
                DisplayEngine.WriteYellowText($"Banned: {fileName}");
                
                continue;
            }

            if (response == SongResponseType.ExcludeAlbum)
            {
                ExcludeAlbumOf(song.FullPath);

                continue;
            }

            if (response != SongResponseType.Yes)
            {
                continue;
            }

            selectedSong = song.FullPath;
            return JukeboxStateType.PlaySong;
        }

        if (!userCancelled)
        {
            DisplayEngine.WriteError("Nothing selected!");
        }

        return JukeboxStateType.RequestSong;
    }

    private JukeboxStateType FindSong(string selectedPattern)
    {
        SongList.Build(SongSources, selectedPattern);

        if (SongList.SongCollection.Count > 0)
        {
            return JukeboxStateType.SelectVersion;
        }

        DisplayEngine.WriteError("Not Found!");

        return JukeboxStateType.RequestSong;
    }

    private JukeboxStateType RequestSong(out string selectedPattern, out string selectedSong)
    {
        selectedPattern = string.Empty;
        selectedSong = string.Empty;

        ConsoleEngine.WriteText(Prompt);

        var input = ConsoleEngine.ReadLine();

        lock (stateLock)
        {
            return HandleInput(input, out selectedPattern, out selectedSong);
        }
    }

    private JukeboxStateType HandleInput(string? input, out string selectedPattern, out string selectedSong)
    {
        selectedPattern = string.Empty;
        selectedSong = string.Empty;

        switch (AsCommand(input))
        {
            case ":p":
                ToggleTerseCommands();
                return JukeboxStateType.RequestSong;
            case ":q":
                return JukeboxStateType.Exit;
            case ":?":
                ShowHelp();
                return JukeboxStateType.RequestSong;
            case ":l":
                ListFavourites();
                return JukeboxStateType.RequestSong;
            case ":f":
                inFavouritesMode = true;
                return PlayRandomFavourite(out selectedSong);
            case ":r":
                RemoveCurrentFromFavourites();
                return JukeboxStateType.RequestSong;
            case ":t":
                TrimLeastPlayedFavourites();
                return JukeboxStateType.RequestSong;
            case ":b":
                BanCurrentSong();
                return JukeboxStateType.RequestSong;
            case ":e":
                ListBannedSongs();
                return JukeboxStateType.RequestSong;
            case ":x":
                ExcludeCurrentAlbum();
                return JukeboxStateType.RequestSong;
            case ":s":
                inFavouritesMode = false;
                lastRequestWasRandom = true;
                return FindRandomSong();
            case ":n":
                return PlayNext(out selectedPattern, out selectedSong);
        }

        if (string.IsNullOrWhiteSpace(input))
        {
            return JukeboxStateType.RequestSong;
        }

        inFavouritesMode = false;
        lastRequestWasRandom = false;
        lastPattern = input;
        selectedPattern = input;

        return JukeboxStateType.FindSong;
    }

    // Lower-cases the input and, with terse commands on, turns a lone command letter into its
    // ':' form. Anything else is left alone, so it is searched for as a pattern.
    private string? AsCommand(string? input)
    {
        var command = input?.Trim().ToLowerInvariant();

        if (terseCommands && command?.Length == 1 && CommandLetters.Contains(command[0]))
        {
            return ":" + command;
        }

        return command;
    }

    private string CommandPrefix => terseCommands ? string.Empty : ":";

    private void ToggleTerseCommands()
    {
        terseCommands = !terseCommands;

        DisplayEngine.WriteYellowText(terseCommands
            ? "Terse commands on: type commands without the ':' (p to turn off)"
            : "Terse commands off: commands need the ':' again");
    }

    private JukeboxStateType FindRandomSong()
    {
        // Every song, shuffled, then offered one at a time with the usual y/n/b/x prompt,
        // so "n" moves on to another random song.
        SongList.BuildShuffled(SongSources);

        if (SongList.SongCollection.Count > 0)
        {
            return JukeboxStateType.SelectVersion;
        }

        DisplayEngine.WriteError("No songs found!");

        return JukeboxStateType.RequestSong;
    }

    private JukeboxStateType PlayNext(out string selectedPattern, out string selectedSong)
    {
        selectedPattern = string.Empty;
        selectedSong = string.Empty;

        if (inFavouritesMode)
        {
            return PlayRandomFavourite(out selectedSong);
        }

        if (lastRequestWasRandom)
        {
            return FindRandomSong();
        }

        if (lastPattern.Length > 0)
        {
            selectedPattern = lastPattern;
            return JukeboxStateType.FindSong;
        }

        DisplayEngine.WriteError("No previous pattern");

        return JukeboxStateType.RequestSong;
    }

    private JukeboxStateType PlayRandomFavourite(out string selectedSong)
    {
        // Banned, banned-like or excluded picks are skipped and another is drawn, so one unlucky
        // pick doesn't end favourites mode. Picking can start part way through a cycle, so it can
        // take up to two passes to see every favourite.
        var attempts = Math.Max(Favourites.Count * 2, 1);

        for (var i = 0; i < attempts; i++)
        {
            var favourite = Favourites.GetRandomFavourite();

            if (favourite == null)
            {
                DisplayEngine.WriteError("No favourites yet");
                inFavouritesMode = false;
                selectedSong = string.Empty;

                return JukeboxStateType.RequestSong;
            }

            if (BanList.IsBanned(favourite.FullPath) || ExcludedAlbums.IsExcluded(favourite.FullPath))
            {
                continue;
            }

            var similarBanned = BanList.IsSimilarToBanned(favourite.FullPath);

            if (similarBanned != null)
            {
                var skippedName = Path.GetFileName(favourite.FullPath);
                var bannedName = Path.GetFileName(similarBanned);
                DisplayEngine.WriteYellowText($"  Skipped: {skippedName} (similar to banned: {bannedName})");

                continue;
            }

            selectedSong = favourite.FullPath;

            return JukeboxStateType.PlaySong;
        }

        DisplayEngine.WriteError("No playable favourites (the rest are banned or excluded)");
        inFavouritesMode = false;
        selectedSong = string.Empty;

        return JukeboxStateType.RequestSong;
    }

    private void ListFavourites()
    {
        var favourites = Favourites.GetTopFavourites();

        if (favourites.Count == 0)
        {
            DisplayEngine.WriteError("No favourites yet");
            
            return;
        }

        ConsoleEngine.WriteALine($"{favourites.Count} of {Favourites.MaxFavourites} favourites:");
        ConsoleEngine.WriteALine();

        var displayed = 0;

        foreach (var entry in favourites)
        {
            var fileName = Path.GetFileName(entry.FullPath);
            DisplayEngine.WriteYellowText($"  {entry.Rank,3}. {entry.PlayCount}x  {fileName}");
            displayed++;

            if (displayed % favouritesPageSize == 0 && displayed < favourites.Count)
            {
                ConsoleEngine.WriteText("-- More (any key) or q to stop --");
                
                var key = ConsoleEngine.ReadAKey();
                
                ConsoleEngine.WriteALine();

                if (key.Key == ConsoleKey.Q)
                {
                    break;
                }
            }
        }
    }

    private void RemoveCurrentFromFavourites()
    {
        if (string.IsNullOrEmpty(lastPlayedSong))
        {
            DisplayEngine.WriteError("No song has been played yet");

            return;
        }

        Favourites.Remove(lastPlayedSong);
        
        var fileName = Path.GetFileName(lastPlayedSong);
        
        DisplayEngine.WriteYellowText($"Removed: {fileName}");
    }

    private void TrimLeastPlayedFavourites()
    {
        var removed = Favourites.TrimLeastPlayed();

        if (removed.Count == 0)
        {
            DisplayEngine.WriteError("No favourites yet");

            return;
        }

        var playCount = removed[0].PlayCount;
        var songs = removed.Count == 1 ? "favourite" : "favourites";
        var plays = playCount == 1 ? "play" : "plays";

        DisplayEngine.WriteYellowText(
            $"Trimmed {removed.Count} {songs} with {playCount} {plays} ({Favourites.Count} left)");
    }

    private void BanCurrentSong()
    {
        if (string.IsNullOrEmpty(lastPlayedSong))
        {
            DisplayEngine.WriteError("No song has been played yet");

            return;
        }

        BanList.Ban(lastPlayedSong);
        
        var fileName = Path.GetFileName(lastPlayedSong);
        
        DisplayEngine.WriteYellowText($"Banned: {fileName}");
    }

    private void ExcludeCurrentAlbum()
    {
        if (string.IsNullOrEmpty(lastPlayedSong))
        {
            DisplayEngine.WriteError("No song has been played yet");

            return;
        }

        ExcludeAlbumOf(lastPlayedSong);
    }

    private void ExcludeAlbumOf(string song)
    {
        var album = ExcludedAlbums.ExcludeAlbumOf(song);

        if (album == null)
        {
            DisplayEngine.WriteError("Album is already excluded");

            return;
        }

        DisplayEngine.WriteYellowText($"Excluded album from the next restart: {album}");
    }

    private void ShowExcludedCounts()
    {
        var albumCount = ExcludedAlbums.AlbumCount;
        var songCount = ExcludedAlbums.SongCount;
        var albums = albumCount == 1 ? "album" : "albums";
        var songs = songCount == 1 ? "song" : "songs";

        DisplayEngine.WriteYellowText($"Excluded: {albumCount} {albums} ({songCount} {songs})");
    }

    private void ShowAvailableCount()
    {
        var songCount = SongSources.AvailableSongCount;
        var songs = songCount == 1 ? "song" : "songs";

        DisplayEngine.WriteYellowText($"Available: {songCount} {songs}, {SongSources.BannedSongCount} banned");
    }

    private void ListBannedSongs()
    {
        var banned = BanList.GetBannedSongs();

        if (banned.Count == 0)
        {
            DisplayEngine.WriteError("No banned songs");

            return;
        }

        ConsoleEngine.WriteALine($"{banned.Count} banned:");
        ConsoleEngine.WriteALine();

        foreach (var song in banned)
        {
            var fileName = Path.GetFileName(song);

            DisplayEngine.WriteYellowText($"  {fileName}");
        }
    }

    private JukeboxStateType ShowTitleBox()
    {
        DisplayEngine.FlowerBox();
        SongSources.DisplaySongCounts();
        ShowExcludedCounts();
        ShowAvailableCount();
        ShowHelp();

        return JukeboxStateType.RequestSong;
    }

    private void ShowHelp()
    {
        // Commands are shown as they must be typed; without the ':' the descriptions stay aligned.
        var c = CommandPrefix;
        var pad = terseCommands ? " " : string.Empty;

        ConsoleEngine.WriteALine();
        ConsoleEngine.WriteALine("Patterns:");
        ConsoleEngine.WriteALine("  yell sub        - might match 'Yellow Submarine' (words become wildcards)");
        ConsoleEngine.WriteALine("  *@doors         - might match anything by 'The Doors' (artist search)");
        ConsoleEngine.WriteALine();
        ConsoleEngine.WriteALine("Commands:");
        ConsoleEngine.WriteALine($"  {c}n{pad}  - Next (repeat last search, random song or next favourite)");
        ConsoleEngine.WriteALine($"  {c}s{pad}  - Select a random song (y to play, n for another)");
        ConsoleEngine.WriteALine($"  {c}f{pad}  - Play a random favourite");
        ConsoleEngine.WriteALine($"  {c}r{pad}  - Remove current song from favourites");
        ConsoleEngine.WriteALine($"  {c}t{pad}  - Trim favourites (removes those with the fewest plays)");
        ConsoleEngine.WriteALine($"  {c}b{pad}  - Ban current song (exclude from future suggestions)");
        ConsoleEngine.WriteALine($"  {c}e{pad}  - Show banned songs");
        ConsoleEngine.WriteALine($"  {c}x{pad}  - Exclude current song's album (takes effect after a restart)");
        ConsoleEngine.WriteALine($"  {c}l{pad}  - List favourites");
        ConsoleEngine.WriteALine(terseCommands
            ? $"  {c}p{pad}  - Turn terse commands off (commands need the ':' again)"
            : $"  {c}p{pad}  - Turn terse commands on (type commands without the ':')");
        ConsoleEngine.WriteALine($"  {c}?{pad}  - Show this help");
        ConsoleEngine.WriteALine($"  {c}q{pad}  - Quit");
        ConsoleEngine.WriteALine();
    }
}