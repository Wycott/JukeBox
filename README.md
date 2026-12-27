# Jukebox

<a href="https://docs.microsoft.com/en-us/dotnet/csharp/"><img src="https://raw.githubusercontent.com/Wycott/RepositoryResources/main/Graphics/language-csharp.svg" title="Language C#" alt="Language C#"></a>
<a href="https://github.com/Wycott/RepositoryResources/blob/main/REPOTYPE.md"><img src="https://raw.githubusercontent.com/Wycott/RepositoryResources/main/Graphics/repo%20type-Application-yellow.svg" title="Application" alt="Application"></a>
<img src="https://img.shields.io/badge/.NET-11-red">
![Build Status](https://github.com/Wycott/JukeBox/actions/workflows/dotnet.yml/badge.svg)

## Operation

The Jukebox will parse selected directories (see [Settings](#settings)) looking for music files (.mp3 and .m4a) of the given pattern. If one is found, it gives the user the opportunity to play it or skip to the next file that matches the pattern.

An example of a pattern would be:

>ivi pra

This pattern would match, say: "Living on a prayer.mp3".

N.B. the patterns have to be in order. This wouldn't match:

>pra ivi

## Play Any Song By Artist

If you just want to play a song by given artist you can use a wild card followed by the artist name stub separated by @ so this:

>*@Jovi

Would match  any song by Bon Jovi. N.B. the results returned each time are randomised.

## Choosing A Song

Each match is offered in turn with a `Play y/n/b/x?` prompt:

| Key | Action |
| --- | --- |
| `y` | Play the song |
| `n` | Skip to the next match |
| `b` | Ban the song and move on |
| `x` | Exclude the song's album (from the next restart) and move on |

Any other key cancels the search.

## Commands

| Command | Action |
| --- | --- |
| `:n` | Next (repeat last search, random song or next favourite) |
| `:s` | Select a random song (`y` to play, `n` for another) |
| `:f` | Play a random favourite |
| `:r` | Remove current song from favourites |
| `:t` | Trim favourites (removes those with the fewest plays) |
| `:b` | Ban current song |
| `:e` | Show banned songs |
| `:x` | Exclude current song's album (takes effect after a restart) |
| `:l` | List favourites |
| `:p` | Turn terse commands on or off |
| `:?` | Show help |
| `:q` | Quit |

With terse commands on, commands can be typed without the colon, e.g. `n` rather than `:n`. They are off each time the program starts.

## Favourites

Every song played is added to the favourites, which are ranked by number of plays. After `:f`, the jukebox carries on playing random favourites, with a short pause between songs, until you search for something else or use `:s`. Every favourite is picked once before any are repeated.

The favourites limit is a soft one: going over it shows a warning, and `:t` can be used to trim the list.

## Banned Songs And Excluded Albums

Banned songs are no longer offered or played, and neither are songs with a very similar name (such as the same song on another album).

Excluding an album leaves out every song in that song's folder, starting from the next time the program is run.

The start-up screen shows the number of songs in each directory, the number of excluded albums and songs, and how many songs are available and banned.

## Settings

Settings are in **appsettings.json**:

| Setting | Description | Default |
| --- | --- | --- |
| `SongSources` | Directories to search. Only songs in their subdirectories are found, not those directly inside them | None |
| `Favourites:MaxStored` | Favourites limit | 250 |
| `Favourites:PageSize` | Favourites shown per page by `:l` | 20 |
| `Favourites:InterSongDelay` | Seconds to pause between automatically played favourites | 3 |
| `Playback:LeadInSilence` | Seconds of silence before each song, so that audio devices which sleep when idle don't cut off the start | 1 |

Favourites, banned songs and excluded albums are saved in **favourites.json**, **banned.json** and **excluded-albums.json**, in the same directory as the program.

## History

The original version of this program was written in 2014.

---

*Created: 28 June 2022*  
*Updated: 27 December 2026*
