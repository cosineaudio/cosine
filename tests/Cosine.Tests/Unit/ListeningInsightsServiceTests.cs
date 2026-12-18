using Cosine.Core.Entities;
using Cosine.Core.Interfaces;
using Cosine.Infrastructure.Services;

namespace Cosine.Tests.Unit;

public class ListeningInsightsServiceTests
{
    [Fact]
    public async Task GetAsync_BucketsInLocalTimeAndComputesInsightSections()
    {
        using var sp = new TestServiceProvider();
        var db = sp.DbContext;
        var user = new User { Id = Guid.NewGuid(), Username = "listener", PasswordHash = "x", SubsonicSecret = new string('a', 64) };
        var other = new User { Id = Guid.NewGuid(), Username = "other", PasswordHash = "x", SubsonicSecret = new string('b', 64) };
        var artistA = new Artist { Id = Guid.NewGuid(), Name = "Artist A", SortName = "artist a" };
        var artistB = new Artist { Id = Guid.NewGuid(), Name = "Artist B", SortName = "artist b" };
        var artistC = new Artist { Id = Guid.NewGuid(), Name = "Artist C", SortName = "artist c" };
        var album = new Album { Id = Guid.NewGuid(), Name = "Album", SortName = "album", ArtistId = artistA.Id, Year = 2020 };
        var t1 = new Track { Id = Guid.NewGuid(), Title = "First", SortTitle = "first", AlbumId = album.Id, ArtistId = artistA.Id, FilePath = "1.flac", DurationMs = 240_000, Year = 2020 };
        var t2 = new Track { Id = Guid.NewGuid(), Title = "Collab", SortTitle = "collab", AlbumId = album.Id, ArtistId = artistA.Id, FilePath = "2.flac", DurationMs = 180_000, Year = 2021 };
        var t3 = new Track { Id = Guid.NewGuid(), Title = "Return", SortTitle = "return", AlbumId = album.Id, ArtistId = artistC.Id, FilePath = "3.flac", DurationMs = 120_000, Year = 2022 };
        var t4 = new Track { Id = Guid.NewGuid(), Title = "Unheard", SortTitle = "unheard", AlbumId = album.Id, ArtistId = artistC.Id, FilePath = "4.flac", DurationMs = 90_000, Year = 2023 };
        var rock = new Genre { Id = Guid.NewGuid(), Name = "Rock" };
        var pop = new Genre { Id = Guid.NewGuid(), Name = "Pop" };
        var jazz = new Genre { Id = Guid.NewGuid(), Name = "Jazz" };
        db.Users.AddRange(user, other);
        db.Artists.AddRange(artistA, artistB, artistC);
        db.Albums.Add(album);
        db.Tracks.AddRange(t1, t2, t3, t4);
        db.Genres.AddRange(rock, pop, jazz);
        db.TrackGenres.AddRange(
            new TrackGenre { TrackId = t1.Id, GenreId = rock.Id },
            new TrackGenre { TrackId = t1.Id, GenreId = pop.Id },
            new TrackGenre { TrackId = t2.Id, GenreId = rock.Id },
            new TrackGenre { TrackId = t4.Id, GenreId = jazz.Id });
        db.TrackArtists.AddRange(
            new TrackArtist { TrackId = t1.Id, ArtistId = artistA.Id, Ordinal = 0, CreditedAs = "Artist A" },
            new TrackArtist { TrackId = t2.Id, ArtistId = artistA.Id, Ordinal = 0, CreditedAs = "Artist A", JoinPhrase = " & " },
            new TrackArtist { TrackId = t2.Id, ArtistId = artistB.Id, Ordinal = 1, CreditedAs = "Artist B" });
        db.Stars.Add(new Star { UserId = user.Id, ItemType = "track", ItemId = t4.Id });
        db.Ratings.Add(new Rating { UserId = user.Id, ItemType = "track", ItemId = t3.Id, Value = 5 });

        var oct = new DateTimeOffset(2026, 10, 1, 0, 0, 0, TimeSpan.Zero);
        db.PlayHistory.AddRange(
            new PlayHistory { UserId = user.Id, TrackId = t1.Id, PlayedAt = oct.AddHours(23.5) },     // Oct 2 01:30 UTC+2
            new PlayHistory { UserId = user.Id, TrackId = t1.Id, PlayedAt = oct.AddDays(4).AddHours(10) },
            new PlayHistory { UserId = user.Id, TrackId = t2.Id, PlayedAt = new DateTimeOffset(2026, 9, 10, 10, 0, 0, TimeSpan.Zero) },
            new PlayHistory { UserId = user.Id, TrackId = t2.Id, PlayedAt = oct.AddDays(9).AddHours(10) },
            new PlayHistory { UserId = user.Id, TrackId = t3.Id, PlayedAt = new DateTimeOffset(2026, 1, 1, 10, 0, 0, TimeSpan.Zero) },
            new PlayHistory { UserId = user.Id, TrackId = t3.Id, PlayedAt = oct.AddDays(10).AddHours(10) },
            new PlayHistory { UserId = other.Id, TrackId = t1.Id, PlayedAt = oct.AddDays(5) });
        await db.SaveChangesAsync();

        var service = new ListeningInsightsService(db);
        var result = await service.GetAsync(user.Id, new InsightsQuery(InsightsRange.Month, 2026, 10, 120));

        Assert.True(result.HasHistory);
        Assert.Equal(4, result.Summary.TotalPlays);
        Assert.Equal(13, result.Summary.TotalMinutes);
        Assert.Equal(3, result.Summary.UniqueTracks);
        Assert.Equal(3, result.Summary.UniqueArtists);
        Assert.Equal(1, result.Summary.PreviousPlays);
        Assert.Equal(3, result.Summary.PreviousMinutes);
        Assert.Equal(31, result.Activity.Daily.Count);
        var oct2 = result.Activity.Daily.Single(d => d.Date == "2026-10-02");
        Assert.Equal(1, oct2.Plays);
        // Local hour 01 (UTC+2) for the Oct 1 23:30 UTC play.
        Assert.Equal(1, result.Activity.Hours[1]);
        // 3 plays + 1 previous? only current plays reach the local day map.
        Assert.Equal(4, result.Activity.Hours.Sum());

        Assert.Equal(t1.Id, result.Top.Tracks[0].Id);
        Assert.Equal(2, result.Top.Tracks[0].PlayCount);
        Assert.Equal("Artist A & Artist B", result.Top.Tracks[1].Subtitle);
        Assert.Equal(3, result.Top.Artists.Single(a => a.Id == artistA.Id).PlayCount);
        Assert.Equal(1, result.Top.Artists.Single(a => a.Id == artistB.Id).PlayCount);
        Assert.Equal("Rock", result.Genres.Top[0].Name);
        Assert.Equal(3, result.Genres.Top[0].PlayCount);
        Assert.Equal(1, result.Genres.UntaggedPlays);
        Assert.Equal(1, result.Genres.Trend.Single(g => g.Name == "Rock").Previous);

        Assert.Equal(4, result.Exploration.LibraryTracks);
        Assert.Equal(3, result.Exploration.ExploredTracks);
        Assert.Equal(75, result.Exploration.ExploredPercent);
        Assert.Equal(1, result.Exploration.NewTracksInPeriod);
        Assert.Equal(1, result.Exploration.NewArtistsInPeriod);
        var rediscovered = Assert.Single(result.Exploration.Rediscovered);
        Assert.Equal(t3.Id, rediscovered.Id);
        Assert.True(rediscovered.GapDays > 90);
        var forgotten = Assert.Single(result.Exploration.ForgottenFavorites);
        Assert.Equal(t4.Id, forgotten.Id);
        Assert.True(forgotten.Starred);
        Assert.Null(forgotten.LastPlayedAt);
        Assert.Equal(t3.Id, Assert.Single(result.Exploration.ComfortTracks).Id);
        Assert.Equal(2, result.Records.ConsecutiveTrack!.Count);
        Assert.Equal("First", result.Records.ConsecutiveTrack.Name);
        Assert.Equal("First", result.Records.FirstPlay!.Name);
        Assert.Equal("Return", result.Records.LastPlay!.Name);
        Assert.False(result.Audio.Available);
    }

    [Fact]
    public async Task GetAsync_UsesRequestedTimezoneForCalendarDate()
    {
        using var sp = new TestServiceProvider();
        var db = sp.DbContext;
        var user = new User { Id = Guid.NewGuid(), Username = "tz", PasswordHash = "x", SubsonicSecret = new string('c', 64) };
        var artist = new Artist { Id = Guid.NewGuid(), Name = "Artist", SortName = "artist" };
        var album = new Album { Id = Guid.NewGuid(), Name = "Album", SortName = "album", ArtistId = artist.Id };
        var track = new Track { Id = Guid.NewGuid(), Title = "Late", SortTitle = "late", AlbumId = album.Id, ArtistId = artist.Id, FilePath = "late.flac", DurationMs = 60_000 };
        db.Users.Add(user);
        db.Artists.Add(artist);
        db.Albums.Add(album);
        db.Tracks.Add(track);
        db.PlayHistory.Add(new PlayHistory { UserId = user.Id, TrackId = track.Id, PlayedAt = new DateTimeOffset(2026, 10, 1, 23, 30, 0, TimeSpan.Zero) });
        await db.SaveChangesAsync();

        var service = new ListeningInsightsService(db);
        var utc = await service.GetAsync(user.Id, new InsightsQuery(InsightsRange.Month, 2026, 10, 0));
        var plus2 = await service.GetAsync(user.Id, new InsightsQuery(InsightsRange.Month, 2026, 10, 120));

        Assert.Equal("2026-10-01", utc.Activity.Daily.Single(d => d.Plays == 1).Date);
        Assert.Equal("2026-10-02", plus2.Activity.Daily.Single(d => d.Plays == 1).Date);
    }

    [Fact]
    public async Task GetAsync_CachesInRedisAndNewPlayInvalidates()
    {
        using var sp = new TestServiceProvider();
        var db = sp.DbContext;
        var user = new User { Id = Guid.NewGuid(), Username = "cache", PasswordHash = "x", SubsonicSecret = new string('d', 64) };
        var artist = new Artist { Id = Guid.NewGuid(), Name = "Artist", SortName = "artist" };
        var album = new Album { Id = Guid.NewGuid(), Name = "Album", SortName = "album", ArtistId = artist.Id };
        var track = new Track { Id = Guid.NewGuid(), Title = "Cached", SortTitle = "cached", AlbumId = album.Id, ArtistId = artist.Id, FilePath = "cached.flac", DurationMs = 60_000 };
        db.Users.Add(user);
        db.Artists.Add(artist);
        db.Albums.Add(album);
        db.Tracks.Add(track);
        await db.SaveChangesAsync();

        var service = new ListeningInsightsService(db, cache: sp.Cache);
        var history = sp.Get<PlayHistoryService>();
        var query = new InsightsQuery(InsightsRange.All, 2026, 1, 0);

        var first = await service.GetAsync(user.Id, query);
        Assert.Equal(0, first.Summary.TotalPlays);

        // A direct insert does not bump the version, so the cached response is still served.
        db.PlayHistory.Add(new PlayHistory { UserId = user.Id, TrackId = track.Id, PlayedAt = DateTimeOffset.UtcNow });
        await db.SaveChangesAsync();
        var cached = await service.GetAsync(user.Id, query);
        Assert.Equal(0, cached.Summary.TotalPlays);

        // Recording through the service bumps the per-user version, invalidating all periods.
        await history.RecordPlayAsync(user.Id, track.Id);
        var fresh = await service.GetAsync(user.Id, query);
        Assert.Equal(2, fresh.Summary.TotalPlays);
        Assert.Equal(2, fresh.Top.Tracks.Single().PlayCount);
    }
}
