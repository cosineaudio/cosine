using Cosine.Core.Entities;
using Cosine.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Cosine.Infrastructure.Services;

/// <summary>
/// Resolves the persisted artist identity for a credit name, using a MusicBrainz id when it
/// agrees with the name and never renaming an existing artist from track/album tag text.
/// <para>
/// The old resolver matched an existing row by MusicBrainz id and then overwrote its Name with
/// whatever the current file's credit said. One compound tag such as
/// "Wildstylez, Headhunterz and Noisecontrollers" carrying Headhunterz's id renamed Headhunterz
/// itself, and every subsequent Headhunterz track reused that corrupted row by id. The name on
/// a credit is display text; the identity is the row (and its id), so this resolver only ever
/// creates rows or attaches a previously-unowned id - it does not mutate an existing name.
/// </para>
/// </summary>
public static class ArtistIdentityResolver
{
    public static async Task<Artist> GetOrCreateAsync(
        CosineDbContext db, string name, string sortName, string? mbid,
        DateTimeOffset now, CancellationToken ct, bool trustMbidNameMismatch = false)
    {
        var trimmed = name.Trim();
        var nameMatches = await FindAllAsync(db, a => a.Name == trimmed, ct);
        if (nameMatches.Count == 0 && trimmed.Length > 0)
        {
            // Taggers disagree on casing ("Fit For A King" vs MusicBrainz's "Fit for a King").
            // Only after no exact match, so two genuinely distinct same-name rows stay apart.
            var lower = trimmed.ToLower();
            nameMatches = await FindAllAsync(db, a => a.Name.ToLower() == lower, ct);
        }

        // Prefer a name row already carrying the id, then one with no id yet, then any
        // exact-name row. Name is the caller's credit; an existing row with a different id is a
        // different artist who happens to share the name (remixers etc.) and is left untouched.
        var byName = nameMatches.FirstOrDefault(a => mbid is not null && a.MusicBrainzId == mbid)
            ?? nameMatches.FirstOrDefault(a => a.MusicBrainzId is null)
            ?? nameMatches.FirstOrDefault();

        Artist? byMbid = null;
        if (mbid is not null)
        {
            byMbid = (await FindAllAsync(db, a => a.MusicBrainzId == mbid, ct)).FirstOrDefault();
        }

        if (byName is not null)
        {
            if (mbid is not null && byName.MusicBrainzId is null)
            {
                if (byMbid is null || byMbid.Id == byName.Id)
                {
                    byName.MusicBrainzId = mbid;
                    byName.UpdatedAt = now;
                }
                else if (IsCompoundCreditName(byMbid.Name) && NamesContainCredit(byMbid.Name, trimmed))
                {
                    // The id belonged to a row corrupted by an old compound credit. Move the
                    // identity to the clean exact-name row instead of leaving both broken, and
                    // carry its matching credit rows (MusicBrainz enrichment included) over.
                    byMbid.MusicBrainzId = null;
                    byMbid.UpdatedAt = now;
                    byName.MusicBrainzId = mbid;
                    byName.UpdatedAt = now;
                    await RepointMatchingCreditsAsync(db, byMbid.Id, byName, ct);
                }
                // Otherwise the id is owned by a different legitimate artist: leave it there
                // and resolve by the exact name, without duplicating or stealing the id.
            }

            return byName;
        }

        if (byMbid is not null && !IsCompoundCreditName(byMbid.Name)
            && (trustMbidNameMismatch
                || string.Equals(byMbid.Name, trimmed, StringComparison.OrdinalIgnoreCase)))
        {
            // Same immutable identity, perhaps a tag spelling/case variant. Do not rename it.
            return byMbid;
        }

        // Never reuse a corrupted compound row's identity for an unrelated name. If the name is
        // one of its component credits, the id can follow the clean name; otherwise leave the
        // stale owner alone so it can be swept once nothing references it. A non-compound row
        // with a different name and the same id is likewise a different credit on a multi-artist
        // tag ("Builder;Headhunterz" carrying Headhunterz's id): tag resolution creates the
        // clean name without stealing the id; MusicBrainz canonical resolution opts into reuse.
        string? newMbid = mbid;
        if (byMbid is not null && !IsCompoundCreditName(byMbid.Name)
            && !string.Equals(byMbid.Name, trimmed, StringComparison.OrdinalIgnoreCase))
            newMbid = null;
        var repointFrom = false;
        if (byMbid is not null && IsCompoundCreditName(byMbid.Name))
        {
            if (NamesContainCredit(byMbid.Name, trimmed))
            {
                byMbid.MusicBrainzId = null;
                byMbid.UpdatedAt = now;
                repointFrom = true;
            }
            else
            {
                newMbid = null;
            }
        }

        var artist = new Artist
        {
            Id = Guid.NewGuid(),
            Name = trimmed,
            SortName = sortName,
            MusicBrainzId = newMbid,
            CreatedAt = now,
            UpdatedAt = now
        };
        db.Artists.Add(artist);
        if (repointFrom && byMbid is not null)
            await RepointMatchingCreditsAsync(db, byMbid.Id, artist, ct);
        return artist;
    }

    /// <summary>
    /// Moves existing TrackArtist credit rows from a corrupted compound row to the clean
    /// artist, but only those whose CreditedAs actually names the clean artist - a track's
    /// unrelated primary credit must not be dragged along just because an old resolver keyed
    /// it by the same MusicBrainz id.
    /// </summary>
    private static async Task RepointMatchingCreditsAsync(
        CosineDbContext db, Guid fromArtistId, Artist target, CancellationToken ct)
    {
        var rows = await db.TrackArtists.Where(ta => ta.ArtistId == fromArtistId).ToListAsync(ct);
        foreach (var entry in db.ChangeTracker.Entries<TrackArtist>())
        {
            if (entry.State == EntityState.Deleted || entry.Entity.ArtistId != fromArtistId)
                continue;
            var local = entry.Entity;
            if (rows.All(r => r.TrackId != local.TrackId))
                rows.Add(local);
        }

        var targetTrackIds = (await db.TrackArtists
                .Where(ta => ta.ArtistId == target.Id)
                .Select(ta => ta.TrackId)
                .ToListAsync(ct))
            .ToHashSet();
        foreach (var entry in db.ChangeTracker.Entries<TrackArtist>())
        {
            if (entry.State != EntityState.Deleted && entry.Entity.ArtistId == target.Id)
                targetTrackIds.Add(entry.Entity.TrackId);
        }

        foreach (var row in rows.Where(r =>
                     string.Equals(r.CreditedAs, target.Name, StringComparison.OrdinalIgnoreCase)))
        {
            db.TrackArtists.Remove(row);
            if (!targetTrackIds.Add(row.TrackId))
                continue;

            db.TrackArtists.Add(new TrackArtist
            {
                TrackId = row.TrackId,
                ArtistId = target.Id,
                Ordinal = row.Ordinal,
                CreditedAs = row.CreditedAs,
                JoinPhrase = row.JoinPhrase,
                Source = row.Source
            });
        }
    }

    public static bool IsCompoundCreditName(string name)
    {
        var trimmed = name.Trim();
        if (trimmed.Length == 0) return false;
        return ArtistCreditParsing.Parse(trimmed).Count > 1;
    }

    private static bool NamesContainCredit(string compound, string name)
        => ArtistCreditParsing.Parse(compound)
            .Any(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase));

    private static async Task<List<Artist>> FindAllAsync(
        CosineDbContext db, System.Linq.Expressions.Expression<Func<Artist, bool>> predicate,
        CancellationToken ct)
    {
        var dbRows = await db.Artists.Where(predicate).ToListAsync(ct);
        var seen = dbRows.Select(a => a.Id).ToHashSet();
        foreach (var local in db.Artists.Local)
        {
            if (seen.Contains(local.Id))
                continue;
            var matches = predicate.Compile()(local);
            if (matches)
            {
                dbRows.Add(local);
                seen.Add(local.Id);
            }
        }
        return dbRows;
    }
}
