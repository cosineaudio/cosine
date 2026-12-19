using Cosine.Core.Entities;
using Cosine.Infrastructure.Jobs;
using Cosine.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;

namespace Cosine.Tests.Unit;

/// <summary>
/// The scanner's half of multi-artist support: turning a parsed credit into
/// <see cref="TrackArtist"/> rows. <c>TrackArtists</c> was a table the schema declared, three
/// features read, and nothing on any code path ever wrote to - 0 rows against 6 644 tracks on
/// the library this came from - so every consumer of a "credited artist" silently saw nothing.
/// </summary>
public class ScanJobTrackCreditTests
{
    private static Artist AddArtist(Cosine.Infrastructure.Data.CosineDbContext db, string name)
    {
        var artist = new Artist { Id = Guid.NewGuid(), Name = name, SortName = name.ToLowerInvariant() };
        db.Artists.Add(artist);
        return artist;
    }

    private static Track AddTrack(Cosine.Infrastructure.Data.CosineDbContext db, Artist primary, string title)
    {
        var track = new Track
        {
            Id = Guid.NewGuid(),
            Title = title,
            SortTitle = title.ToLowerInvariant(),
            AlbumId = Guid.NewGuid(),
            ArtistId = primary.Id,
            FilePath = $"{title}.flac"
        };
        db.Tracks.Add(track);
        return track;
    }

    private static async Task<List<TrackArtist>> CreditsOf(
        Cosine.Infrastructure.Data.CosineDbContext db, Guid trackId)
        => await db.TrackArtists
            .Where(ta => ta.TrackId == trackId)
            .OrderBy(ta => ta.Ordinal)
            .ToListAsync();

    private static Task SyncAsync(
        Cosine.Infrastructure.Data.CosineDbContext db, Track track, Artist primary,
        string artistTag, string? artistsTag = null, string? title = null, bool isNew = true)
        => ScanJob.SyncTrackArtistsAsync(
            db, track, primary,
            ArtistCreditParsing.Parse(artistTag, artistsTag, title ?? track.Title),
            isNew, DateTimeOffset.UtcNow, default);

    /// <summary>
    /// A solo track still gets a row. "No rows" has to mean "never scanned" rather than "no
    /// guests", otherwise nothing downstream can tell an un-enriched track from a solo one.
    /// </summary>
    [Fact]
    public async Task SoloTrack_GetsExactlyOneCredit()
    {
        using var sp = new TestServiceProvider();
        var db = sp.DbContext;
        var pouya = AddArtist(db, "Pouya");
        var track = AddTrack(db, pouya, "Undecided");
        await db.SaveChangesAsync();

        await SyncAsync(db, track, pouya, "Pouya");
        await db.SaveChangesAsync();

        var credit = Assert.Single(await CreditsOf(db, track.Id));
        Assert.Equal(pouya.Id, credit.ArtistId);
        Assert.Equal(0, credit.Ordinal);
        Assert.Equal("Pouya", credit.CreditedAs);
        Assert.Equal(TrackArtistSource.Tag, credit.Source);
    }

    [Fact]
    public async Task FeaturedArtistInTheArtistTag_BecomesASecondCredit()
    {
        using var sp = new TestServiceProvider();
        var db = sp.DbContext;
        var skrillex = AddArtist(db, "Skrillex");
        var track = AddTrack(db, skrillex, "Make It Bun Dem");
        await db.SaveChangesAsync();

        await SyncAsync(db, track, skrillex, "Skrillex feat. Damian Marley");
        await db.SaveChangesAsync();

        var credits = await CreditsOf(db, track.Id);
        Assert.Equal(2, credits.Count);
        Assert.Equal(skrillex.Id, credits[0].ArtistId);
        Assert.Equal(" feat. ", credits[0].JoinPhrase);
        Assert.Equal("Damian Marley", credits[1].CreditedAs);
        Assert.Equal(1, credits[1].Ordinal);

        // The guest is now an artist in their own right, so their page can exist.
        Assert.Contains(db.Artists, a => a.Name == "Damian Marley");
    }

    [Fact]
    public async Task FeaturedArtistInTheTitle_BecomesASecondCredit()
    {
        using var sp = new TestServiceProvider();
        var db = sp.DbContext;
        var pouya = AddArtist(db, "Pouya");
        var track = AddTrack(db, pouya, "Run It Up (feat. Fat Nick)");
        await db.SaveChangesAsync();

        await SyncAsync(db, track, pouya, "Pouya");
        await db.SaveChangesAsync();

        var credits = await CreditsOf(db, track.Id);
        Assert.Equal(["Pouya", "Fat Nick"], credits.Select(c => c.CreditedAs));
    }

    /// <summary>
    /// The regression that makes the whole feature durable. On a Lidarr-managed library the
    /// tags are strictly worse than what MusicBrainz returned - every track's ARTIST frame
    /// holds the release artist - so a nightly rescan that "resynced" the credit would wipe
    /// every guest, and the next enrichment run would fetch them all over again.
    /// </summary>
    [Fact]
    public async Task RescanDoesNotOverwriteAMusicBrainzCredit()
    {
        using var sp = new TestServiceProvider();
        var db = sp.DbContext;
        var pouya = AddArtist(db, "Pouya");
        var fatNick = AddArtist(db, "Fat Nick");
        var track = AddTrack(db, pouya, "Run It Up");
        db.TrackArtists.AddRange(
            new TrackArtist
            {
                TrackId = track.Id, ArtistId = pouya.Id, Ordinal = 0,
                CreditedAs = "Pouya", JoinPhrase = " & ", Source = TrackArtistSource.MusicBrainz
            },
            new TrackArtist
            {
                TrackId = track.Id, ArtistId = fatNick.Id, Ordinal = 1,
                CreditedAs = "Fat Nick", JoinPhrase = "", Source = TrackArtistSource.MusicBrainz
            });
        await db.SaveChangesAsync();

        // What Lidarr actually writes: the release artist, alone.
        await SyncAsync(db, track, pouya, "Pouya", isNew: false);
        await db.SaveChangesAsync();

        var credits = await CreditsOf(db, track.Id);
        Assert.Equal(["Pouya", "Fat Nick"], credits.Select(c => c.CreditedAs));
        Assert.All(credits, c => Assert.Equal(TrackArtistSource.MusicBrainz, c.Source));
    }

    /// <summary>A tag-sourced credit, by contrast, is the scanner's to correct.</summary>
    [Fact]
    public async Task RetagDroppingAGuest_RemovesTheStaleCredit()
    {
        using var sp = new TestServiceProvider();
        var db = sp.DbContext;
        var skrillex = AddArtist(db, "Skrillex");
        var track = AddTrack(db, skrillex, "Make It Bun Dem");
        await db.SaveChangesAsync();

        await SyncAsync(db, track, skrillex, "Skrillex feat. Damian Marley");
        await db.SaveChangesAsync();
        Assert.Equal(2, (await CreditsOf(db, track.Id)).Count);

        await SyncAsync(db, track, skrillex, "Skrillex", isNew: false);
        await db.SaveChangesAsync();

        var credit = Assert.Single(await CreditsOf(db, track.Id));
        Assert.Equal("Skrillex", credit.CreditedAs);
    }

    [Fact]
    public async Task ReorderedCredit_UpdatesOrdinalsInPlace()
    {
        using var sp = new TestServiceProvider();
        var db = sp.DbContext;
        var a = AddArtist(db, "Alpha");
        var b = AddArtist(db, "Beta");
        var track = AddTrack(db, a, "Split");
        await db.SaveChangesAsync();

        await SyncAsync(db, track, a, "Alpha feat. Beta");
        await db.SaveChangesAsync();

        // Retagged the other way round; the same two artists, swapped.
        await SyncAsync(db, track, b, "Beta feat. Alpha", isNew: false);
        await db.SaveChangesAsync();

        var credits = await CreditsOf(db, track.Id);
        Assert.Equal(["Beta", "Alpha"], credits.Select(c => c.CreditedAs));
        Assert.Equal([0, 1], credits.Select(c => c.Ordinal));
        Assert.Equal(b.Id, credits[0].ArtistId);
    }

    /// <summary>
    /// The row key is (track, artist), so a tag crediting the same artist twice would be a
    /// duplicate-key failure that takes the whole 500-file scan batch down with it.
    /// </summary>
    [Fact]
    public async Task ArtistCreditedTwice_YieldsOneRow()
    {
        using var sp = new TestServiceProvider();
        var db = sp.DbContext;
        var skrillex = AddArtist(db, "Skrillex");
        var track = AddTrack(db, skrillex, "Doubled");
        await db.SaveChangesAsync();

        await SyncAsync(db, track, skrillex, "Skrillex feat. Skrillex");
        await db.SaveChangesAsync();

        Assert.Single(await CreditsOf(db, track.Id));
    }

    /// <summary>
    /// ATL surfaces Lidarr's multi-valued ARTIST tag as "FirstArtist;SecondArtist". The whole
    /// string must not be created as an artist; both performers become artists and credit rows.
    /// </summary>
    [Fact]
    public async Task SemicolonJoinedArtistTag_CreatesBothCreditsAndNoCompoundArtist()
    {
        using var sp = new TestServiceProvider();
        var db = sp.DbContext;
        var first = AddArtist(db, "FirstArtist");
        var track = AddTrack(db, first, "Collab");
        await db.SaveChangesAsync();

        await SyncAsync(db, track, first, "FirstArtist;SecondArtist");
        await db.SaveChangesAsync();

        var credits = await CreditsOf(db, track.Id);
        Assert.Equal(["FirstArtist", "SecondArtist"], credits.Select(c => c.CreditedAs));
        Assert.Equal(";", credits[0].JoinPhrase);
        Assert.Contains(db.Artists, a => a.Name == "SecondArtist");
        Assert.DoesNotContain(db.Artists, a => a.Name.Contains(';'));
    }

    /// <summary>
    /// A comma/and ARTIST tag like "Wildstylez, Headhunterz and Noisecontrollers" must yield
    /// three real artists and three credit rows, not one compound artist row.
    /// </summary>
    [Fact]
    public async Task CommaAndJoinedArtistTag_CreatesEveryCreditAndNoCompoundArtist()
    {
        using var sp = new TestServiceProvider();
        var db = sp.DbContext;
        var wildstylez = AddArtist(db, "Wildstylez");
        var track = AddTrack(db, wildstylez, "Collab");
        await db.SaveChangesAsync();

        await SyncAsync(db, track, wildstylez, "Wildstylez, Headhunterz and Noisecontrollers");
        await db.SaveChangesAsync();

        var credits = await CreditsOf(db, track.Id);
        Assert.Equal(["Wildstylez", "Headhunterz", "Noisecontrollers"], credits.Select(c => c.CreditedAs));
        Assert.Equal([", ", " and ", ""], credits.Select(c => c.JoinPhrase));
        Assert.Contains(db.Artists, a => a.Name == "Headhunterz");
        Assert.Contains(db.Artists, a => a.Name == "Noisecontrollers");
        Assert.DoesNotContain(db.Artists, a => a.Name.Contains(',') || a.Name.Contains(" and "));
    }

    /// <summary>
    /// The compound string must not survive as an artist. Before this, "Skrillex feat. Damian
    /// Marley" was created as a single Artist row and sat in the artist index forever.
    /// </summary>
    [Fact]
    public async Task CompoundArtistTag_DoesNotBecomeAnArtist()
    {
        using var sp = new TestServiceProvider();
        var db = sp.DbContext;
        var skrillex = AddArtist(db, "Skrillex");
        var track = AddTrack(db, skrillex, "Make It Bun Dem");
        await db.SaveChangesAsync();

        await SyncAsync(db, track, skrillex, "Skrillex feat. Damian Marley");
        await db.SaveChangesAsync();

        Assert.DoesNotContain(db.Artists, a => a.Name.Contains("feat."));
    }

    /// <summary>
    /// ALBUMARTIST lists every album-level artist. Each becomes an AlbumArtist row so the
    /// album appears in every credited artist's discography; ordinal 0 matches Album.ArtistId.
    /// </summary>
    [Fact]
    public async Task AlbumArtists_SyncEveryCreditedAlbumArtist()
    {
        using var sp = new TestServiceProvider();
        var db = sp.DbContext;
        var headhunterz = AddArtist(db, "Headhunterz");
        var crystalLake = AddArtist(db, "Crystal Lake");
        var album = new Album
        {
            Id = Guid.NewGuid(), Name = "Live Your Life", SortName = "live your life",
            ArtistId = headhunterz.Id
        };
        db.Albums.Add(album);
        await db.SaveChangesAsync();

        var credits = ArtistCreditParsing.Parse("Headhunterz;Crystal Lake");
        await ScanJob.SyncAlbumArtistsAsync(
            db, album, headhunterz, credits, DateTimeOffset.UtcNow, default);
        await db.SaveChangesAsync();

        var rows = await db.AlbumArtists
            .Where(aa => aa.AlbumId == album.Id).OrderBy(aa => aa.Ordinal).ToListAsync();
        Assert.Equal([headhunterz.Id, crystalLake.Id], rows.Select(r => r.ArtistId));
        Assert.Equal(["Headhunterz", "Crystal Lake"], rows.Select(r => r.CreditedAs));
        Assert.Equal([";", ""], rows.Select(r => r.JoinPhrase));

        // A later track carrying only the primary artist updates in place, not duplicates.
        await ScanJob.SyncAlbumArtistsAsync(
            db, album, headhunterz, ArtistCreditParsing.Parse("Headhunterz"),
            DateTimeOffset.UtcNow, default);
        await db.SaveChangesAsync();
        Assert.Single(await db.AlbumArtists.Where(aa => aa.AlbumId == album.Id).ToListAsync());
    }

    /// <summary>
    /// Identity repair repoints a MusicBrainz credit row in the same change tracker that the
    /// scan then syncs. Sync must see that pending row instead of inserting a duplicate with
    /// the same (TrackId, ArtistId) key - the "another instance with the same key is already
    /// being tracked" failure during a repair scan.
    /// </summary>
    [Fact]
    public async Task RepairedCredit_DoesNotDuplicateTrackArtistInTheSameUnitOfWork()
    {
        using var sp = new TestServiceProvider();
        var db = sp.DbContext;
        const string mbid = "79dbc936-adf2-4a29-8e01-c1fbe5613b0a";
        var corrupt = new Artist
        {
            Id = Guid.NewGuid(), Name = "Wildstylez, Headhunterz and Noisecontrollers",
            SortName = "wildstylez, headhunterz and noisecontrollers", MusicBrainzId = mbid
        };
        var clean = AddArtist(db, "Headhunterz");
        db.Artists.Add(corrupt);
        var track = AddTrack(db, corrupt, "Live Your Life");
        await db.SaveChangesAsync();
        db.TrackArtists.Add(new TrackArtist
        {
            TrackId = track.Id, ArtistId = corrupt.Id, Ordinal = 0,
            CreditedAs = "Headhunterz", Source = TrackArtistSource.MusicBrainz
        });
        await db.SaveChangesAsync();

        var resolved = await Cosine.Infrastructure.Services.ArtistIdentityResolver.GetOrCreateAsync(
            db, "Headhunterz", "headhunterz", mbid, DateTimeOffset.UtcNow, default);
        await SyncAsync(db, track, resolved, "Headhunterz", isNew: false);
        await db.SaveChangesAsync();

        var credit = Assert.Single(db.TrackArtists.Where(ta => ta.TrackId == track.Id));
        Assert.Equal(clean.Id, credit.ArtistId);
        Assert.Equal(TrackArtistSource.MusicBrainz, credit.Source);
    }
}