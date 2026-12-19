using Cosine.Core.Entities;
using Cosine.Infrastructure.Services;

namespace Cosine.Tests.Unit;

/// <summary>
/// Artist rows are identities, not scratch pads for whatever credit text a tag held. These
/// pin the failure mode that renamed Headhunterz to "Wildstylez, Headhunterz and
/// Noisecontrollers" via a shared MusicBrainz id and then put all Headhunterz albums there.
/// </summary>
public class ArtistIdentityResolverTests
{
    private const string HeadhunterzMbid = "79dbc936-adf2-4a29-8e01-c1fbe5613b0a";

    [Fact]
    public async Task MisnamedMbidRow_IsNotUsedOrRenamed_WhenCleanNameRowExists()
    {
        using var sp = new TestServiceProvider();
        var db = sp.DbContext;
        var clean = new Artist { Id = Guid.NewGuid(), Name = "Headhunterz", SortName = "headhunterz" };
        var corrupt = new Artist
        {
            Id = Guid.NewGuid(),
            Name = "Wildstylez, Headhunterz and Noisecontrollers",
            SortName = "wildstylez, headhunterz and noisecontrollers",
            MusicBrainzId = HeadhunterzMbid
        };
        var album = new Album
        {
            Id = Guid.NewGuid(), Name = "Old Album", SortName = "old album", ArtistId = corrupt.Id
        };
        var track = new Track
        {
            Id = Guid.NewGuid(), Title = "Old Song", SortTitle = "old song",
            AlbumId = album.Id, ArtistId = corrupt.Id, FilePath = "old.flac"
        };
        db.Artists.AddRange(clean, corrupt);
        db.Albums.Add(album);
        db.Tracks.Add(track);
        db.TrackArtists.Add(new TrackArtist
        {
            TrackId = track.Id, ArtistId = corrupt.Id, Ordinal = 0,
            CreditedAs = "Headhunterz", Source = TrackArtistSource.MusicBrainz
        });
        await db.SaveChangesAsync();

        var resolved = await ArtistIdentityResolver.GetOrCreateAsync(
            db, "Headhunterz", "headhunterz", HeadhunterzMbid, DateTimeOffset.UtcNow, default);
        await db.SaveChangesAsync();

        Assert.Equal(clean.Id, resolved.Id);
        Assert.Equal("Headhunterz", resolved.Name);
        Assert.Equal(HeadhunterzMbid, resolved.MusicBrainzId);
        Assert.Null(corrupt.MusicBrainzId);
        Assert.Equal("Wildstylez, Headhunterz and Noisecontrollers", corrupt.Name);
        Assert.Equal(2, await Task.FromResult(db.Artists.Count()));
        // Rich MusicBrainz credit rows follow the repaired identity.
        var credit = Assert.Single(db.TrackArtists.Where(ta => ta.TrackId == track.Id));
        Assert.Equal(clean.Id, credit.ArtistId);
        Assert.Equal(TrackArtistSource.MusicBrainz, credit.Source);
    }

    [Fact]
    public async Task UnrelatedCredit_DoesNotStealTheMbidFromACompoundRow()
    {
        using var sp = new TestServiceProvider();
        var db = sp.DbContext;
        var corrupt = new Artist
        {
            Id = Guid.NewGuid(),
            Name = "Wildstylez, Headhunterz and Noisecontrollers",
            SortName = "wildstylez, headhunterz and noisecontrollers",
            MusicBrainzId = HeadhunterzMbid
        };
        db.Artists.Add(corrupt);
        await db.SaveChangesAsync();

        var resolved = await ArtistIdentityResolver.GetOrCreateAsync(
            db, "Builder", "builder", HeadhunterzMbid, DateTimeOffset.UtcNow, default);
        await db.SaveChangesAsync();

        Assert.NotEqual(corrupt.Id, resolved.Id);
        Assert.Equal("Builder", resolved.Name);
        Assert.Null(resolved.MusicBrainzId);
        Assert.Equal(HeadhunterzMbid, corrupt.MusicBrainzId);
    }

    [Fact]
    public async Task ExistingIdentity_IsNeverRenamedByADifferentSpelling()
    {
        using var sp = new TestServiceProvider();
        var db = sp.DbContext;
        var abba = new Artist
        {
            Id = Guid.NewGuid(), Name = "ABBA", SortName = "abba", MusicBrainzId = HeadhunterzMbid
        };
        db.Artists.Add(abba);
        await db.SaveChangesAsync();

        var resolved = await ArtistIdentityResolver.GetOrCreateAsync(
            db, "Abba", "abba", HeadhunterzMbid, DateTimeOffset.UtcNow, default);
        await db.SaveChangesAsync();

        Assert.Equal(abba.Id, resolved.Id);
        Assert.Equal("ABBA", resolved.Name);
        Assert.Equal(1, db.Artists.Count());
    }
}
