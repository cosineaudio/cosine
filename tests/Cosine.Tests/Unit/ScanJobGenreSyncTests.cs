using Cosine.Core.Entities;
using Cosine.Infrastructure.Jobs;
using Microsoft.EntityFrameworkCore;

namespace Cosine.Tests.Unit;

/// <summary>
/// The scanner's genre join sync. (TrackId, GenreId) is the primary key, so duplicate genre
/// names in a tag or a row already pending in the change tracker must collapse to one row
/// instead of taking the whole scan batch down.
/// </summary>
public class ScanJobGenreSyncTests
{
    private static Track AddTrack(
        Cosine.Infrastructure.Data.CosineDbContext db, string title = "Song")
    {
        var track = new Track
        {
            Id = Guid.NewGuid(),
            Title = title,
            SortTitle = title.ToLowerInvariant(),
            AlbumId = Guid.NewGuid(),
            ArtistId = Guid.NewGuid(),
            FilePath = $"{title}.flac"
        };
        db.Tracks.Add(track);
        return track;
    }

    [Fact]
    public async Task DuplicateGenreInTag_NewTrack_AddsSingleJoinRow()
    {
        using var sp = new TestServiceProvider();
        var db = sp.DbContext;
        var track = AddTrack(db);
        await db.SaveChangesAsync();

        await ScanJob.SyncTrackGenresAsync(
            db, track, ["Rock", "Rock"], isNew: true, default);
        await db.SaveChangesAsync();

        var row = Assert.Single(await db.TrackGenres.Where(tg => tg.TrackId == track.Id).ToListAsync());
        var genre = await db.Genres.SingleAsync(g => g.Id == row.GenreId);
        Assert.Equal("Rock", genre.Name);
    }

    [Fact]
    public async Task DuplicateGenreInTag_ExistingTrack_AddsSingleJoinRow()
    {
        using var sp = new TestServiceProvider();
        var db = sp.DbContext;
        var track = AddTrack(db);
        var rock = new Genre { Id = Guid.NewGuid(), Name = "Rock" };
        db.Genres.Add(rock);
        await db.SaveChangesAsync();

        await ScanJob.SyncTrackGenresAsync(
            db, track, ["Rock", "Rock"], isNew: false, default);
        await db.SaveChangesAsync();

        var row = Assert.Single(await db.TrackGenres.Where(tg => tg.TrackId == track.Id).ToListAsync());
        Assert.Equal(rock.Id, row.GenreId);
    }

    [Fact]
    public async Task PendingJoinRow_IsNotAddedAgainInSameUnitOfWork()
    {
        using var sp = new TestServiceProvider();
        var db = sp.DbContext;
        var track = AddTrack(db);
        await db.SaveChangesAsync();

        await ScanJob.SyncTrackGenresAsync(db, track, ["Rock"], isNew: true, default);
        await ScanJob.SyncTrackGenresAsync(db, track, ["Rock"], isNew: false, default);
        await db.SaveChangesAsync();

        Assert.Single(await db.TrackGenres.Where(tg => tg.TrackId == track.Id).ToListAsync());
    }
}
