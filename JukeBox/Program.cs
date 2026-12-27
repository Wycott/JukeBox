using JukeboxDomain;
using JukeboxDomain.Helpers;
using JukeboxInterfaces;
using JukeboxLibrary;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System.Runtime.Versioning;

namespace Jukebox;

[SupportedOSPlatform("windows")]
internal static class Program
{
    private static void Main()
    {
        var configuration = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: true)
            .Build();

        var songSourcePaths = configuration.GetSection("SongSources").Get<List<string>>() ?? [];

        var maxFavourites = configuration.GetValue("Favourites:MaxStored", 250);
        var favouritesPageSize = configuration.GetValue("Favourites:PageSize", 20);
        var interSongDelaySeconds = configuration.GetValue("Favourites:InterSongDelay", 3.0);
        var interSongDelay = TimeSpan.FromSeconds(Math.Max(0, interSongDelaySeconds));
        var leadInSeconds = configuration.GetValue("Playback:LeadInSilence", 1.0);
        var leadIn = TimeSpan.FromSeconds(Math.Max(0, leadInSeconds));
        var favouritesPath = Path.Combine(AppContext.BaseDirectory, "favourites.json");
        var bannedPath = Path.Combine(AppContext.BaseDirectory, "banned.json");
        var excludedAlbumsPath = Path.Combine(AppContext.BaseDirectory, "excluded-albums.json");

        using var serviceProvider = new ServiceCollection()
            .AddSingleton<IConsoleEngine, ConsoleEngine>()
            .AddSingleton<IDisplay, Display>()
            .AddSingleton<IFileSystemParser, FileSystemParser>()
            .AddSingleton<IFavourites>(new Favourites(favouritesPath, maxFavourites))
            .AddSingleton<IBanList>(new BanList(bannedPath))
            .AddSingleton<IExcludedAlbums>(new ExcludedAlbums(excludedAlbumsPath))
            .AddSingleton<IJukeboxEngine>(sp => new JukeboxEngine(
                sp.GetRequiredService<ISongSources>(),
                sp.GetRequiredService<ISongList>(),
                sp.GetRequiredService<ISongPlayer>(),
                sp.GetRequiredService<IDisplay>(),
                sp.GetRequiredService<IConsoleEngine>(),
                sp.GetRequiredService<IFavourites>(),
                sp.GetRequiredService<IBanList>(),
                sp.GetRequiredService<IExcludedAlbums>(),
                favouritesPageSize,
                interSongDelay))
            .AddSingleton<ISongSources>(sp => new SongSources(sp.GetRequiredService<IDisplay>(), songSourcePaths, sp.GetRequiredService<IExcludedAlbums>(), sp.GetRequiredService<IBanList>()))
            .AddSingleton<ISongList, SongList>()
            .AddSingleton<ISongPlayer>(sp => new SongPlayer(sp.GetRequiredService<IDisplay>(), leadIn))
            .BuildServiceProvider();

        var engine = serviceProvider.GetRequiredService<IJukeboxEngine>();

        engine.Start();
    }
}