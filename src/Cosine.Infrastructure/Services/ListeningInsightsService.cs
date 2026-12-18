using System.Globalization;
using System.Text.Json;
using Cosine.Audio;
using Cosine.Audio.Dsp;
using Cosine.Core.Interfaces;
using Cosine.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;

namespace Cosine.Infrastructure.Services;

public sealed class ListeningInsightsService : IListeningInsightsService
{
    private static readonly string[] PitchClasses =
        ["C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B"];

    private static readonly DistributedCacheEntryOptions CacheOptions = new()
    {
        AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10),
    };

    private readonly CosineDbContext _db;
    private readonly IVectorSupport? _vectors;
    private readonly IDistributedCache? _cache;

    public ListeningInsightsService(
        CosineDbContext db, IVectorSupport? vectors = null, IDistributedCache? cache = null)
    {
        _db = db;
        _vectors = vectors;
        _cache = cache;
    }

    public static string VersionKey(Guid userId) => $"cosine:insights:version:{userId:N}";

    public async Task<ListeningInsights> GetAsync(Guid userId, InsightsQuery query, CancellationToken ct = default)
    {
        // Insights are a handful of aggregate passes over play history, so cache the whole
        // response in Redis. A per-user version token folded into the key lets RecordPlay
        // invalidate every period/timezone entry at once without scanning Redis keys.
        string? cacheKey = null;
        if (_cache is not null)
        {
            try
            {
                var version = await _cache.GetStringAsync(VersionKey(userId), ct) ?? "0";
                var offset = Math.Clamp(query.UtcOffsetMinutes, -840, 840);
                cacheKey = $"cosine:insights:v1:{userId:N}:{version}:{query.Range}:{query.Year}:{query.Month}:{offset}";
                var cached = await _cache.GetStringAsync(cacheKey, ct);
                if (!string.IsNullOrEmpty(cached))
                {
                    try
                    {
                        if (JsonSerializer.Deserialize<ListeningInsights>(cached) is { } hit)
                            return hit;
                    }
                    catch (JsonException)
                    {
                        // Corrupt/old payload shape: drop it and recompute.
                    }
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch
            {
                // A Redis hiccup must not fail the page; compute and try to populate below.
            }
        }

        var result = await ComputeAsync(userId, query, ct);

        if (_cache is not null && cacheKey is not null)
        {
            try
            {
                await _cache.SetStringAsync(cacheKey, JsonSerializer.Serialize(result), CacheOptions, ct);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch
            {
                // Best-effort cache write.
            }
        }

        return result;
    }

    private async Task<ListeningInsights> ComputeAsync(
        Guid userId, InsightsQuery query, CancellationToken ct = default)
    {
        var offset = query.Offset;
        var nowUtc = DateTimeOffset.UtcNow;
        var localNow = nowUtc.ToOffset(offset);
        var localToday = DateOnly.FromDateTime(localNow.DateTime);

        var earliestEver = await _db.PlayHistory.AsNoTracking()
            .Where(p => p.UserId == userId)
            .OrderBy(p => p.PlayedAt)
            .Select(p => (DateTimeOffset?)p.PlayedAt)
            .FirstOrDefaultAsync(ct);

        DateTimeOffset from;
        DateTimeOffset until;
        if (query.Range == InsightsRange.Month)
        {
            from = new DateTimeOffset(query.Year, query.Month, 1, 0, 0, 0, offset);
            until = from.AddMonths(1);
        }
        else if (query.Range == InsightsRange.Year)
        {
            from = new DateTimeOffset(query.Year, 1, 1, 0, 0, 0, offset);
            until = from.AddYears(1);
        }
        else if (earliestEver is { } earliest)
        {
            var earliestLocal = earliest.ToOffset(offset);
            from = new DateTimeOffset(
                earliestLocal.Year, earliestLocal.Month, earliestLocal.Day, 0, 0, 0, offset);
            until = new DateTimeOffset(
                localToday.Year, localToday.Month, localToday.Day, 0, 0, 0, offset).AddDays(1);
        }
        else
        {
            from = new DateTimeOffset(localNow.Year, localNow.Month, 1, 0, 0, 0, offset);
            until = from.AddMonths(1);
        }

        var displayFirst = DateOnly.FromDateTime(from.DateTime);
        var calendarLast = query.Range == InsightsRange.All
            ? localToday
            : DateOnly.FromDateTime(until.ToOffset(offset).AddTicks(-1).DateTime);
        var displayLast = calendarLast > localToday ? localToday : calendarLast;
        if (displayLast < displayFirst)
            displayLast = displayFirst;

        var fromUtc = from.ToUniversalTime();
        var untilUtc = until.ToUniversalTime();

        var periodLabel = query.Range switch
        {
            InsightsRange.Month => new DateTime(query.Year, query.Month, 1)
                .ToString("MMMM yyyy", CultureInfo.InvariantCulture),
            InsightsRange.Year => query.Year.ToString(CultureInfo.InvariantCulture),
            _ => "All time",
        };

        DateTimeOffset? previousFrom = null;
        DateTimeOffset? previousUntil = null;
        if (query.Range == InsightsRange.Month)
        {
            previousFrom = from.AddMonths(-1);
            previousUntil = from;
        }
        else if (query.Range == InsightsRange.Year)
        {
            previousFrom = from.AddYears(-1);
            previousUntil = from;
        }

        var current = await LoadPlaysAsync(userId, fromUtc, untilUtc, ct);
        var previousFromUtc = previousFrom?.ToUniversalTime();
        var previousUntilUtc = previousUntil?.ToUniversalTime();
        var previous = previousFromUtc is { } pf && previousUntilUtc is { } pu
            ? await LoadPlaysAsync(userId, pf, pu, ct)
            : [];

        var relevantTrackIds = current.Select(f => f.TrackId)
            .Concat(previous.Select(f => f.TrackId))
            .Distinct()
            .ToList();

        var credits = await LoadCreditsAsync(relevantTrackIds, ct);
        var genresByTrack = await LoadGenresAsync(relevantTrackIds, ct);

        var trackMeta = new Dictionary<Guid, TrackMeta>();
        foreach (var fact in previous.Concat(current))
        {
            trackMeta.TryAdd(fact.TrackId, new TrackMeta(
                fact.TrackId,
                fact.Title,
                DisplayArtist(fact, credits),
                fact.AlbumId,
                fact.ArtistId,
                fact.AlbumName));
        }

        var allPlayTimes = await _db.PlayHistory.AsNoTracking()
            .Where(p => p.UserId == userId)
            .OrderBy(p => p.PlayedAt)
            .Select(p => p.PlayedAt)
            .ToListAsync(ct);

        var allTrackStats = await _db.PlayHistory.AsNoTracking()
            .Where(p => p.UserId == userId)
            .GroupBy(p => p.TrackId)
            .Select(g => new TrackStat(g.Key, g.Count(), g.Min(x => x.PlayedAt), g.Max(x => x.PlayedAt)))
            .ToListAsync(ct);
        var allTrackStatsById = allTrackStats.ToDictionary(s => s.TrackId);

        var allLocalDates = allPlayTimes
            .Select(t => DateOnly.FromDateTime(t.ToOffset(offset).DateTime))
            .Distinct()
            .OrderBy(d => d)
            .ToList();
        var (currentStreak, longestStreak) = ComputeStreaks(allLocalDates, localToday);

        var historySpan = new InsightsHistorySpan(
            allPlayTimes.Count > 0 ? allPlayTimes[0] : null,
            allPlayTimes.Count);

        // ------------------------------------------------------------------ activity
        var hours = new int[24];
        var weekdays = new int[7];
        var nightPlays = 0;
        foreach (var fact in current)
        {
            var local = fact.PlayedAt.ToOffset(offset);
            var dayIndex = ((int)local.DayOfWeek + 6) % 7;
            hours[local.Hour]++;
            weekdays[dayIndex]++;
            if (local.Hour >= 22 || local.Hour < 6) nightPlays++;
        }

        var currentDayMap = AggregateDays(current, offset);
        var previousDayMap = AggregateDays(previous, offset);
        var daily = FillDays(currentDayMap, displayFirst, calendarLast);
        var previousDaily = previousFrom is { } prevFromValue
            ? FillDays(
                previousDayMap,
                DateOnly.FromDateTime(prevFromValue.DateTime),
                DateOnly.FromDateTime(previousUntil!.Value.ToOffset(offset).AddTicks(-1).DateTime))
            : [];
        var weekly = BuildBuckets(current, offset, displayFirst, displayLast, BucketKind.Week);
        var monthly = BuildBuckets(current, offset, displayFirst, displayLast, BucketKind.Month);
        var previousWeekly = previousFrom is { } prevFromW
            ? BuildBuckets(
                previous, offset,
                DateOnly.FromDateTime(prevFromW.DateTime),
                DateOnly.FromDateTime(previousUntil!.Value.ToOffset(offset).AddTicks(-1).DateTime),
                BucketKind.Week)
            : [];
        var previousMonthly = previousFrom is { } prevFromM
            ? BuildBuckets(
                previous, offset,
                DateOnly.FromDateTime(prevFromM.DateTime),
                DateOnly.FromDateTime(previousUntil!.Value.ToOffset(offset).AddTicks(-1).DateTime),
                BucketKind.Month)
            : [];

        var activity = new InsightsActivity(
            daily,
            previousDaily,
            weekly,
            previousWeekly,
            monthly,
            previousMonthly,
            hours,
            weekdays);

        // ------------------------------------------------------------------ top lists
        var curTracks = AggregateTracks(current);
        var prevTracks = AggregateTracks(previous);
        var curArtists = AggregateArtists(current, credits);
        var prevArtists = AggregateArtists(previous, credits);
        var curAlbums = AggregateAlbums(current);
        var prevAlbums = AggregateAlbums(previous);

        var totalPlays = current.Count;
        var hasPrevious = previousFrom is not null;

        var trackMetadataById = current.GroupBy(f => f.TrackId)
            .ToDictionary(g => g.Key, g => g.First());
        var albumMetadataById = current.GroupBy(f => f.AlbumId)
            .ToDictionary(g => g.Key, g => g.First());
        var artistNames = new Dictionary<Guid, string>();
        foreach (var fact in previous.Concat(current))
        {
            foreach (var (id, name) in ArtistsOf(fact, credits))
                artistNames.TryAdd(id, name);
        }

        var topTracks = BuildTopEntries(
            curTracks, prevTracks, 10,
            id => trackMetadataById.TryGetValue(id, out var fact)
                ? (fact.Title, DisplayArtist(fact, credits), (Guid?)fact.AlbumId)
                : (id.ToString(), null, null));

        var topArtists = BuildTopEntries(
            curArtists, prevArtists, 10,
            id => (artistNames.GetValueOrDefault(id, id.ToString()), (string?)null, (Guid?)id));

        var topAlbums = BuildTopEntries(
            curAlbums, prevAlbums, 10,
            id => albumMetadataById.TryGetValue(id, out var fact)
                ? (fact.AlbumName, fact.ArtistName, (Guid?)fact.AlbumId)
                : (id.ToString(), null, null));

        var top = new InsightsTop(topTracks, topArtists, topAlbums);

        // ------------------------------------------------------------------ genres
        var (curGenres, untaggedPlays) = AggregateGenres(current, genresByTrack);
        var (prevGenres, _) = AggregateGenres(previous, genresByTrack);
        var genreNames = new Dictionary<Guid, string>();
        foreach (var list in genresByTrack.Values)
            foreach (var g in list) genreNames.TryAdd(g.Id, g.Name);

        var topGenreEntries = curGenres
            .OrderByDescending(kv => kv.Value.Plays)
            .ThenByDescending(kv => kv.Value.Minutes)
            .ThenBy(kv => genreNames.GetValueOrDefault(kv.Key, ""), StringComparer.OrdinalIgnoreCase)
            .Take(10)
            .Select(kv => new InsightsGenreEntry(
                kv.Key,
                genreNames.GetValueOrDefault(kv.Key, "Unknown"),
                kv.Value.Plays,
                Round1(kv.Value.Minutes),
                totalPlays > 0 ? kv.Value.Plays / (double)totalPlays : 0))
            .ToList();

        var trendIds = curGenres.OrderByDescending(kv => kv.Value.Plays).Take(10).Select(kv => kv.Key)
            .Concat(prevGenres.OrderByDescending(kv => kv.Value.Plays).Take(10).Select(kv => kv.Key))
            .Distinct()
            .ToList();
        var genreTrend = trendIds
            .Select(id => new InsightsGenreTrend(
                id,
                genreNames.GetValueOrDefault(id, "Unknown"),
                curGenres.GetValueOrDefault(id)?.Plays ?? 0,
                prevGenres.GetValueOrDefault(id)?.Plays ?? 0))
            .OrderByDescending(t => t.Current)
            .ThenByDescending(t => t.Previous)
            .Take(12)
            .ToList();

        var diversity = Entropy(curGenres.Values);
        var genreTimeline = BuildGenreTimeline(
            current, offset, displayFirst, displayLast, topGenreEntries.Take(5).Select(g => g.Id).ToList(),
            genresByTrack, genreNames);

        var genres = new InsightsGenres(
            topGenreEntries,
            genreTrend,
            genreTimeline,
            Round1(diversity),
            Round1(Math.Exp(diversity)),
            untaggedPlays);

        // ------------------------------------------------------------------ summary
        var activeDays = currentDayMap.Count;
        var uniqueArtistIds = current.SelectMany(f => ArtistsOf(f, credits).Select(a => a.Id)).Distinct().Count();
        long? previousPlays = hasPrevious ? previous.Count : null;
        double? previousMinutes = hasPrevious ? Round1(previous.Sum(Minutes)) : null;
        int? previousUniqueTracks = hasPrevious ? previous.Select(f => f.TrackId).Distinct().Count() : null;
        int? previousUniqueArtists = hasPrevious
            ? previous.SelectMany(f => ArtistsOf(f, credits).Select(a => a.Id)).Distinct().Count()
            : null;

        var summary = new InsightsSummary(
            totalPlays,
            Round1(current.Sum(Minutes)),
            current.Select(f => f.TrackId).Distinct().Count(),
            uniqueArtistIds,
            current.Select(f => f.AlbumId).Distinct().Count(),
            curGenres.Count,
            activeDays,
            activeDays > 0 ? Math.Round(totalPlays / (double)activeDays, 1) : 0,
            activeDays > 0 ? Round1(current.Sum(Minutes) / activeDays) : 0,
            currentStreak,
            longestStreak,
            previousPlays,
            previousMinutes,
            previousUniqueTracks,
            previousUniqueArtists,
            nightPlays,
            totalPlays > 0 ? Math.Round(nightPlays / (double)totalPlays, 3) : 0);

        // ------------------------------------------------------------------ exploration
        var exploration = await BuildExplorationAsync(
            userId, query, current, fromUtc, untilUtc, displayFirst, displayLast, offset, nowUtc,
            trackMeta, allTrackStatsById, credits, allPlayTimes, genresByTrack, ct);

        // ------------------------------------------------------------------ audio
        var audio = await BuildAudioAsync(
            current, offset, displayFirst, displayLast, trackMeta, credits, ct);

        // ------------------------------------------------------------------ sources
        var sourceBreakdown = current
            .GroupBy(f => string.IsNullOrWhiteSpace(f.Source) ? "unknown" : f.Source!.ToLowerInvariant())
            .Select(g => new InsightsSourceEntry(
                g.Key,
                g.Count(),
                Round1(g.Sum(Minutes)),
                totalPlays > 0 ? g.Count() / (double)totalPlays : 0))
            .OrderByDescending(s => s.PlayCount)
            .ToList();

        // ------------------------------------------------------------------ records
        var records = BuildRecords(current, offset, credits);

        return new ListeningInsights(
            Math.Clamp(query.UtcOffsetMinutes, -840, 840),
            periodLabel,
            totalPlays > 0,
            summary,
            historySpan,
            activity,
            top,
            genres,
            exploration,
            audio,
            new InsightsSources(sourceBreakdown),
            records);
    }

    // ---------------------------------------------------------------------- loading

    private async Task<List<PlayFact>> LoadPlaysAsync(
        Guid userId, DateTimeOffset from, DateTimeOffset until, CancellationToken ct)
    {
        var rows = await _db.PlayHistory.AsNoTracking()
            .Where(p => p.UserId == userId && p.PlayedAt >= from && p.PlayedAt < until)
            .Select(p => new
            {
                p.PlayedAt,
                p.TrackId,
                p.Source,
                p.Track.Title,
                p.Track.DurationMs,
                p.Track.AlbumId,
                AlbumName = p.Track.Album.Name,
                p.Track.ArtistId,
                ArtistName = p.Track.Artist.Name,
            })
            .ToListAsync(ct);

        return rows.Select(r => new PlayFact
        {
            PlayedAt = r.PlayedAt,
            TrackId = r.TrackId,
            Source = r.Source,
            Title = r.Title,
            DurationMs = r.DurationMs,
            AlbumId = r.AlbumId,
            AlbumName = r.AlbumName,
            ArtistId = r.ArtistId,
            ArtistName = r.ArtistName,
        }).ToList();
    }

    private async Task<Dictionary<Guid, List<CreditFact>>> LoadCreditsAsync(
        IReadOnlyList<Guid> trackIds, CancellationToken ct)
    {
        var result = new Dictionary<Guid, List<CreditFact>>();
        if (trackIds.Count == 0) return result;

        var rows = await _db.TrackArtists.AsNoTracking()
            .Where(ta => trackIds.Contains(ta.TrackId))
            .OrderBy(ta => ta.Ordinal)
            .Select(ta => new
            {
                ta.TrackId,
                ta.ArtistId,
                ArtistName = ta.Artist.Name,
                ta.CreditedAs,
                ta.JoinPhrase,
            })
            .ToListAsync(ct);

        foreach (var row in rows)
        {
            if (!result.TryGetValue(row.TrackId, out var list))
                result[row.TrackId] = list = [];
            list.Add(new CreditFact(row.ArtistId, row.ArtistName, row.CreditedAs, row.JoinPhrase));
        }
        return result;
    }

    private async Task<Dictionary<Guid, List<GenreFact>>> LoadGenresAsync(
        IReadOnlyList<Guid> trackIds, CancellationToken ct)
    {
        var result = new Dictionary<Guid, List<GenreFact>>();
        if (trackIds.Count == 0) return result;

        var rows = await _db.TrackGenres.AsNoTracking()
            .Where(tg => trackIds.Contains(tg.TrackId))
            .Select(tg => new { tg.TrackId, tg.GenreId, tg.Genre.Name })
            .ToListAsync(ct);

        foreach (var row in rows)
        {
            if (!result.TryGetValue(row.TrackId, out var list))
                result[row.TrackId] = list = [];
            list.Add(new GenreFact(row.GenreId, row.Name));
        }
        return result;
    }

    // ---------------------------------------------------------------------- exploration

    private async Task<InsightsExploration> BuildExplorationAsync(
        Guid userId,
        InsightsQuery query,
        IReadOnlyList<PlayFact> current,
        DateTimeOffset from,
        DateTimeOffset until,
        DateOnly displayFirst,
        DateOnly displayLast,
        TimeSpan offset,
        DateTimeOffset nowUtc,
        IReadOnlyDictionary<Guid, TrackMeta> trackMeta,
        IReadOnlyDictionary<Guid, TrackStat> allTrackStats,
        IReadOnlyDictionary<Guid, List<CreditFact>> credits,
        IReadOnlyList<DateTimeOffset> allPlayTimes,
        IReadOnlyDictionary<Guid, List<GenreFact>> genresByTrack,
        CancellationToken ct)
    {
        var libraryTracks = await _db.Tracks.CountAsync(ct);
        var exploredTracks = allTrackStats.Count;
        var exploredPercent = libraryTracks > 0 ? Round1(exploredTracks * 100.0 / libraryTracks) : 0;

        var newTracks = allTrackStats.Values.Count(s => s.First >= from && s.First < until);

        var priorArtistIds = await _db.PlayHistory.AsNoTracking()
            .Where(p => p.UserId == userId && p.PlayedAt < from)
            .Join(_db.Tracks, p => p.TrackId, t => t.Id, (p, t) => t.ArtistId)
            .Distinct()
            .ToListAsync(ct);
        var priorArtistSet = priorArtistIds.ToHashSet();
        var currentArtistIds = current
            .SelectMany(f => ArtistsOf(f, credits).Select(a => a.Id))
            .Distinct()
            .ToList();
        var newArtists = currentArtistIds.Count(id => !priorArtistSet.Contains(id));

        // Rediscovered: first play in this period came after a 90+ day gap.
        var rediscovered = new List<InsightsRediscoveredTrack>();
        if (query.Range != InsightsRange.All && current.Count > 0 && from > DateTimeOffset.MinValue)
        {
            var priorLastRows = await _db.PlayHistory.AsNoTracking()
                .Where(p => p.UserId == userId && p.PlayedAt < from)
                .GroupBy(p => p.TrackId)
                .Select(g => new { TrackId = g.Key, Last = g.Max(x => x.PlayedAt) })
                .ToListAsync(ct);
            var priorLast = priorLastRows.ToDictionary(r => r.TrackId, r => r.Last);
            var currentFirstByTrack = current
                .GroupBy(f => f.TrackId)
                .ToDictionary(g => g.Key, g => g.Min(x => x.PlayedAt));

            foreach (var (trackId, firstPlay) in currentFirstByTrack)
            {
                if (!priorLast.TryGetValue(trackId, out var lastBefore)) continue;
                var gap = firstPlay - lastBefore;
                if (gap.TotalDays < 90) continue;
                if (!trackMeta.TryGetValue(trackId, out var meta)) continue;
                rediscovered.Add(new InsightsRediscoveredTrack(
                    trackId,
                    meta.Name,
                    meta.Subtitle,
                    meta.AlbumId,
                    current.Count(f => f.TrackId == trackId),
                    (int)Math.Floor(gap.TotalDays)));
            }
            rediscovered = rediscovered.OrderByDescending(r => r.GapDays).Take(8).ToList();
        }

        // Forgotten favourites: starred or rated 4-5 tracks not played in 90+ days.
        var starredIds = await _db.Stars.AsNoTracking()
            .Where(s => s.UserId == userId && s.ItemType == "track")
            .Select(s => s.ItemId)
            .ToListAsync(ct);
        var starredSet = starredIds.ToHashSet();
        var ratingRows = await _db.Ratings.AsNoTracking()
            .Where(r => r.UserId == userId && r.ItemType == "track" && r.Value >= 4)
            .Select(r => new { r.ItemId, r.Value })
            .ToListAsync(ct);
        var ratingMap = ratingRows.GroupBy(r => r.ItemId).ToDictionary(g => g.Key, g => g.Max(x => x.Value));
        var favoriteIds = starredSet.Concat(ratingMap.Keys).Distinct().ToList();

        var favoriteRows = favoriteIds.Count == 0
            ? []
            : await _db.Tracks.AsNoTracking()
                .Where(t => favoriteIds.Contains(t.Id))
                .Select(t => new
                {
                    t.Id,
                    t.Title,
                    t.AlbumId,
                    AlbumName = t.Album.Name,
                    ArtistName = t.Artist.Name,
                    t.DurationMs,
                })
                .ToListAsync(ct);
        var favoriteById = favoriteRows.ToDictionary(t => t.Id);

        var forgotten = new List<InsightsForgottenFavorite>();
        foreach (var id in favoriteIds)
        {
            if (!favoriteById.TryGetValue(id, out var track)) continue;
            allTrackStats.TryGetValue(id, out var stat);
            DateTimeOffset? last = stat?.Last;
            if (last is not null && last >= nowUtc.AddDays(-90)) continue;
            forgotten.Add(new InsightsForgottenFavorite(
                id,
                track.Title,
                track.ArtistName,
                track.AlbumId,
                starredSet.Contains(id),
                ratingMap.TryGetValue(id, out var rating) ? rating : null,
                last,
                last is null ? null : (int)Math.Floor((nowUtc - last.Value).TotalDays)));
        }
        forgotten = forgotten
            .OrderBy(f => f.LastPlayedAt.HasValue ? 1 : 0)
            .ThenBy(f => f.LastPlayedAt ?? DateTimeOffset.MinValue)
            .ThenByDescending(f => f.Rating ?? 0)
            .Take(8)
            .ToList();

        var comfort = favoriteIds
            .Where(id => allTrackStats.ContainsKey(id) && favoriteById.ContainsKey(id))
            .OrderByDescending(id => allTrackStats[id].Count)
            .Take(6)
            .Select(id =>
            {
                var track = favoriteById[id];
                var stat = allTrackStats[id];
                return new InsightsTopEntry(
                    id,
                    track.Title,
                    track.ArtistName,
                    track.AlbumId,
                    stat.Count,
                    Round1((track.DurationMs ?? 0) / 60000.0 * stat.Count),
                    null);
            })
            .ToList();

        // Unheard/listened share by release year.
        var yearRows = await _db.Tracks.AsNoTracking()
            .Select(t => new { t.Id, Year = t.Year ?? t.Album.Year })
            .ToListAsync(ct);
        var yearCoverage = yearRows
            .Where(r => r.Year is > 0)
            .GroupBy(r => r.Year!.Value)
            .Select(g => new InsightsYearCoverage(
                g.Key,
                g.Count(),
                g.Count(r => allTrackStats.ContainsKey(r.Id))))
            .OrderBy(y => y.Year)
            .ToList();

        // Discovery timeline over the most recent 24 months of history.
        var discoveryTimeline = new List<InsightsDiscoveryMonth>();
        if (allTrackStats.Count > 0)
        {
            var firstPlays = allTrackStats.Values.Select(s => s.First).ToList();
            var endMonth = MonthStart(firstPlays.Max(), offset);
            var startMonth = endMonth.AddMonths(-23);
            var firstMonthByTrack = firstPlays.Select(p => MonthStart(p, offset)).ToList();
            for (var month = startMonth; month <= endMonth; month = month.AddMonths(1))
            {
                var newCount = firstMonthByTrack.Count(m => m == month);
                var totalExplored = firstMonthByTrack.Count(m => m <= month);
                discoveryTimeline.Add(new InsightsDiscoveryMonth(
                    month.ToString("yyyy-MM", CultureInfo.InvariantCulture),
                    newCount,
                    totalExplored));
            }
        }

        return new InsightsExploration(
            libraryTracks,
            exploredTracks,
            exploredPercent,
            newTracks,
            newArtists,
            rediscovered,
            forgotten,
            comfort,
            yearCoverage,
            discoveryTimeline);
    }

    // ---------------------------------------------------------------------- audio

    private async Task<InsightsAudio> BuildAudioAsync(
        IReadOnlyList<PlayFact> current,
        TimeSpan offset,
        DateOnly displayFirst,
        DateOnly displayLast,
        IReadOnlyDictionary<Guid, TrackMeta> trackMeta,
        IReadOnlyDictionary<Guid, List<CreditFact>> credits,
        CancellationToken ct)
    {
        var playedTrackIds = current.Select(f => f.TrackId).Distinct().ToList();
        var emptyBins = new List<InsightsHistogramBin>();
        var emptyKeys = new List<InsightsKeyCount>();
        var emptyFingerprint = new List<InsightsFingerprintFacet>();

        if (_vectors?.IsAvailable != true || playedTrackIds.Count == 0)
        {
            return new InsightsAudio(
                _vectors?.IsAvailable == true,
                playedTrackIds.Count,
                0,
                0,
                null,
                null,
                null,
                emptyBins,
                emptyKeys,
                emptyBins,
                emptyFingerprint,
                [],
                []);
        }

        try
        {
            var featureRows = await _db.TrackAudioFeatures.AsNoTracking()
                .Where(f => playedTrackIds.Contains(f.TrackId))
                .Select(f => new
                {
                    f.TrackId,
                    f.Bpm,
                    f.KeyRoot,
                    f.KeyMode,
                    f.KeyStrength,
                    f.LoudnessDb,
                    f.Raw,
                    f.Normalized,
                })
                .ToListAsync(ct);

            var featureByTrack = featureRows.ToDictionary(f => f.TrackId);
            var playCounts = current.GroupBy(f => f.TrackId).ToDictionary(g => g.Key, g => g.Count());

            var totalWeight = 0;
            var bpmWeight = 0;
            var loudnessWeight = 0;
            var bpmSum = 0.0;
            var loudnessSum = 0.0;
            var keyStrengthSum = 0.0;

            var bpmBins = new[]
            {
                ("<80", 0.0, 80.0), ("80–99", 80.0, 100.0), ("100–119", 100.0, 120.0),
                ("120–139", 120.0, 140.0), ("140–159", 140.0, 160.0), ("160+", 160.0, double.MaxValue),
            };
            var bpmCounts = new int[bpmBins.Length];
            var loudnessBins = new[]
            {
                ("≤-16", double.NegativeInfinity, -16.0), ("-16 to -12", -16.0, -12.0),
                ("-12 to -8", -12.0, -8.0), ("-8 to -4", -8.0, -4.0), ("≥-4", -4.0, double.PositiveInfinity),
            };
            var loudnessCounts = new int[loudnessBins.Length];

            var keyCounts = new int[24];
            var facetSums = new double[FeatureLayout.Facets.Count];
            var facetWeights = new double[FeatureLayout.Facets.Count];
            var normalizedFacetSums = new double[FeatureLayout.Facets.Count];
            var normalizedFacetWeights = new double[FeatureLayout.Facets.Count];

            foreach (var feature in featureRows)
            {
                var weight = playCounts.GetValueOrDefault(feature.TrackId);
                if (weight <= 0) continue;
                totalWeight += weight;

                if (feature.Bpm > 0)
                {
                    bpmWeight += weight;
                    bpmSum += feature.Bpm * weight;
                    for (var i = 0; i < bpmBins.Length; i++)
                    {
                        if (feature.Bpm >= bpmBins[i].Item2 && feature.Bpm < bpmBins[i].Item3)
                        {
                            bpmCounts[i] += weight;
                            break;
                        }
                    }
                }

                if (feature.LoudnessDb > -60)
                {
                    loudnessWeight += weight;
                    loudnessSum += feature.LoudnessDb * weight;
                    for (var i = 0; i < loudnessBins.Length; i++)
                    {
                        if (feature.LoudnessDb >= loudnessBins[i].Item2 && feature.LoudnessDb < loudnessBins[i].Item3)
                        {
                            loudnessCounts[i] += weight;
                            break;
                        }
                    }
                }

                keyStrengthSum += feature.KeyStrength * weight;
                var root = Math.Clamp(feature.KeyRoot, 0, 11);
                var mode = feature.KeyMode == (int)KeyMode.Minor ? 1 : 0;
                keyCounts[mode * 12 + root] += weight;

                if (feature.Normalized is not null)
                {
                    // Normalized vectors are z-scored per dimension across the library and scaled
                    // per facet by sqrt(weight). Undoing that scale gives a per-facet deviation
                    // from the library average (1.0 = average), so all facets are comparable.
                    var normalized = feature.Normalized.ToArray();
                    for (var i = 0; i < FeatureLayout.Facets.Count; i++)
                    {
                        var facet = FeatureLayout.Facets[i];
                        if (normalized.Length < facet.Offset + facet.Length || facet.Length <= 0 || facet.Weight <= 0) continue;
                        var sumSquares = 0.0;
                        for (var d = facet.Offset; d < facet.Offset + facet.Length; d++)
                            sumSquares += normalized[d] * normalized[d];
                        var rms = Math.Sqrt(sumSquares / facet.Length);
                        normalizedFacetSums[i] += (rms / Math.Sqrt(facet.Weight)) * weight;
                        normalizedFacetWeights[i] += weight;
                    }
                }
                else if (feature.Raw is not null)
                {
                    var raw = feature.Raw.ToArray();
                    for (var i = 0; i < FeatureLayout.Facets.Count; i++)
                    {
                        var facet = FeatureLayout.Facets[i];
                        if (raw.Length < facet.Offset + facet.Length || facet.Length <= 0) continue;
                        var sumSquares = 0.0;
                        for (var d = facet.Offset; d < facet.Offset + facet.Length; d++)
                            sumSquares += raw[d] * raw[d];
                        var rms = Math.Sqrt(sumSquares / facet.Length);
                        facetSums[i] += rms * weight;
                        facetWeights[i] += weight;
                    }
                }
            }

            var analyzedTracks = featureRows.Count;
            var coverage = playedTrackIds.Count > 0
                ? Round1(analyzedTracks * 100.0 / playedTrackIds.Count)
                : 0;

            var bpmHistogram = bpmBins
                .Select((b, i) => new InsightsHistogramBin(b.Item1, bpmCounts[i]))
                .ToList();
            var loudnessHistogram = loudnessBins
                .Select((b, i) => new InsightsHistogramBin(b.Item1, loudnessCounts[i]))
                .ToList();

            var keys = new List<InsightsKeyCount>(24);
            for (var mode = 0; mode < 2; mode++)
            {
                for (var root = 0; root < 12; root++)
                {
                    var modeName = mode == 0 ? "major" : "minor";
                    keys.Add(new InsightsKeyCount(
                        root,
                        modeName,
                        $"{PitchClasses[root]} {modeName}",
                        keyCounts[mode * 12 + root]));
                }
            }

            var rawAverages = new double[FeatureLayout.Facets.Count];
            for (var i = 0; i < rawAverages.Length; i++)
                rawAverages[i] = facetWeights[i] > 0 ? facetSums[i] / facetWeights[i] : 0;
            var maxRaw = rawAverages.Length > 0 ? rawAverages.Max() : 0;
            var normalizedRatios = new double[FeatureLayout.Facets.Count];
            var ratioSum = 0.0;
            var ratioCount = 0;
            for (var i = 0; i < normalizedRatios.Length; i++)
            {
                if (normalizedFacetWeights[i] <= 0) continue;
                normalizedRatios[i] = normalizedFacetSums[i] / normalizedFacetWeights[i];
                ratioSum += normalizedRatios[i];
                ratioCount++;
            }
            var meanRatio = ratioCount > 0 ? ratioSum / ratioCount : 1;
            var fingerprint = FeatureLayout.Facets
                .Select((facet, i) =>
                {
                    double value;
                    if (normalizedFacetWeights[i] > 0 && meanRatio > 0)
                    {
                        value = Math.Clamp(50 + (normalizedRatios[i] / meanRatio - 1) * 120, 5, 95);
                    }
                    else
                    {
                        value = maxRaw > 0 ? rawAverages[i] / maxRaw * 100 : 0;
                    }
                    return new InsightsFingerprintFacet(facet.Name, Round1(value));
                })
                .ToList();

            var scatter = playCounts
                .Where(kv => featureByTrack.ContainsKey(kv.Key))
                .OrderByDescending(kv => kv.Value)
                .Take(48)
                .Select(kv =>
                {
                    var feature = featureByTrack[kv.Key];
                    var meta = trackMeta.GetValueOrDefault(kv.Key);
                    return new InsightsAudioTrackPoint(
                        kv.Key,
                        meta?.Name ?? kv.Key.ToString(),
                        meta?.Subtitle,
                        kv.Value,
                        Round1(feature.Bpm),
                        Round1(feature.LoudnessDb));
                })
                .ToList();

            // Tempo/loudness timeline by month.
            var timelineBuckets = new Dictionary<string, (int BpmWeight, double BpmSum, int LoudWeight, double LoudSum)>();
            foreach (var fact in current)
            {
                if (!featureByTrack.TryGetValue(fact.TrackId, out var feature)) continue;
                var period = MonthStart(fact.PlayedAt, offset).ToString("yyyy-MM", CultureInfo.InvariantCulture);
                timelineBuckets.TryGetValue(period, out var bucket);
                if (feature.Bpm > 0)
                {
                    bucket.BpmWeight++;
                    bucket.BpmSum += feature.Bpm;
                }
                if (feature.LoudnessDb > -60)
                {
                    bucket.LoudWeight++;
                    bucket.LoudSum += feature.LoudnessDb;
                }
                timelineBuckets[period] = bucket;
            }
            var timeline = timelineBuckets
                .OrderBy(kv => kv.Key, StringComparer.Ordinal)
                .Select(kv => new InsightsAudioTimelinePoint(
                    kv.Key,
                    kv.Value.BpmWeight > 0 ? Round1(kv.Value.BpmSum / kv.Value.BpmWeight) : 0,
                    kv.Value.LoudWeight > 0 ? Round1(kv.Value.LoudSum / kv.Value.LoudWeight) : 0))
                .ToList();

            return new InsightsAudio(
                true,
                playedTrackIds.Count,
                analyzedTracks,
                coverage,
                bpmWeight > 0 ? Round1(bpmSum / bpmWeight) : null,
                loudnessWeight > 0 ? Round1(loudnessSum / loudnessWeight) : null,
                totalWeight > 0 ? Round1(keyStrengthSum / totalWeight) : null,
                bpmHistogram,
                keys,
                loudnessHistogram,
                fingerprint,
                scatter,
                timeline);
        }
        catch
        {
            // Audio analysis is optional and can be absent or unmigrated; never fail insights over it.
            return new InsightsAudio(
                false,
                playedTrackIds.Count,
                0,
                0,
                null,
                null,
                null,
                emptyBins,
                emptyKeys,
                emptyBins,
                emptyFingerprint,
                [],
                []);
        }
    }

    // ---------------------------------------------------------------------- records

    private static InsightsRecords BuildRecords(
        IReadOnlyList<PlayFact> current,
        TimeSpan offset,
        IReadOnlyDictionary<Guid, List<CreditFact>> credits)
    {
        if (current.Count == 0)
            return new InsightsRecords(null, null, null, null, null, null, null, null, null, null);

        var ordered = current.OrderBy(f => f.PlayedAt).ToList();
        var byTrack = ordered.GroupBy(f => f.TrackId).ToDictionary(g => g.Key, g => g.First());

        InsightsTrackRecord TrackRecord(PlayFact f) => new(
            f.TrackId, f.Title, DisplayArtist(f, credits), f.DurationMs ?? 0);

        var timed = byTrack.Values.Where(f => f.DurationMs is > 0).ToList();
        var longest = timed.OrderByDescending(f => f.DurationMs).FirstOrDefault();
        var shortest = timed.OrderBy(f => f.DurationMs).FirstOrDefault();

        // Consecutive same track / same primary artist.
        int bestTrackCount = 0;
        Guid bestTrackId = Guid.Empty;
        DateTimeOffset bestTrackAt = default;
        int runTrackCount = 0;
        Guid runTrackId = Guid.Empty;
        DateTimeOffset runTrackAt = default;

        int bestArtistCount = 0;
        Guid bestArtistId = Guid.Empty;
        string bestArtistName = "";
        DateTimeOffset bestArtistAt = default;
        int runArtistCount = 0;
        Guid runArtistId = Guid.Empty;
        DateTimeOffset runArtistAt = default;

        foreach (var fact in ordered)
        {
            if (fact.TrackId == runTrackId)
            {
                runTrackCount++;
            }
            else
            {
                runTrackId = fact.TrackId;
                runTrackCount = 1;
                runTrackAt = fact.PlayedAt;
            }
            if (runTrackCount > bestTrackCount)
            {
                bestTrackCount = runTrackCount;
                bestTrackId = runTrackId;
                bestTrackAt = runTrackAt;
            }

            if (fact.ArtistId == runArtistId)
            {
                runArtistCount++;
            }
            else
            {
                runArtistId = fact.ArtistId;
                runArtistCount = 1;
                runArtistAt = fact.PlayedAt;
            }
            if (runArtistCount > bestArtistCount)
            {
                bestArtistCount = runArtistCount;
                bestArtistId = runArtistId;
                bestArtistName = fact.ArtistName;
                bestArtistAt = runArtistAt;
            }
        }

        var dayStats = ordered
            .GroupBy(f => LocalDate(f.PlayedAt, offset))
            .Select(g => new InsightsDayRecord(
                g.Key.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                g.Count(),
                Round1(g.Sum(Minutes)),
                g.Select(f => f.ArtistId).Distinct().Count()))
            .ToList();
        var busiestDay = dayStats.OrderByDescending(d => d.Plays).ThenBy(d => d.Date).FirstOrDefault();
        var diverseDay = dayStats.OrderByDescending(d => d.UniqueArtists).ThenBy(d => d.Date).FirstOrDefault();

        var trackDay = ordered
            .GroupBy(f => (Date: LocalDate(f.PlayedAt, offset), f.TrackId))
            .OrderByDescending(g => g.Count())
            .ThenBy(g => g.Key.Date)
            .First();
        var trackDayFact = trackDay.First();

        var artistDay = ordered
            .GroupBy(f => (Date: LocalDate(f.PlayedAt, offset), f.ArtistId))
            .OrderByDescending(g => g.Count())
            .ThenBy(g => g.Key.Date)
            .First();
        var artistDayFact = artistDay.First();
        var artistDayName = ArtistsOf(artistDayFact, credits).FirstOrDefault().Name ?? artistDayFact.ArtistName;

        var first = ordered[0];
        var last = ordered[^1];
        var bestTrackFact = byTrack.GetValueOrDefault(bestTrackId);

        return new InsightsRecords(
            longest is null ? null : TrackRecord(longest),
            shortest is null ? null : TrackRecord(shortest),
            bestTrackFact is null
                ? null
                : new InsightsTrackStreak(
                    bestTrackFact.Title,
                    bestTrackCount,
                    LocalDate(bestTrackAt, offset).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
            bestArtistId == Guid.Empty
                ? null
                : new InsightsStreak(
                    artistDayName is { Length: > 0 } ? artistDayName : bestArtistName,
                    bestArtistCount,
                    LocalDate(bestArtistAt, offset).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
            new InsightsTrackDay(
                trackDayFact.Title,
                trackDay.Count(),
                trackDay.Key.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
            busiestDay,
            diverseDay,
            new InsightsArtistDayRecord(
                artistDay.Key.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                ArtistsOf(artistDayFact, credits).FirstOrDefault().Name ?? artistDayFact.ArtistName,
                artistDay.Count()),
            new InsightsPlayRecord(
                first.Title,
                first.PlayedAt.ToString("O", CultureInfo.InvariantCulture)),
            new InsightsPlayRecord(
                last.Title,
                last.PlayedAt.ToString("O", CultureInfo.InvariantCulture)));
    }

    // ---------------------------------------------------------------------- aggregation helpers

    private static List<InsightsTopEntry> BuildTopEntries(
        Dictionary<Guid, Agg> current,
        Dictionary<Guid, Agg> previous,
        int topN,
        Func<Guid, (string Name, string? Subtitle, Guid? ArtworkId)> describe)
    {
        var previousRanks = BuildRanks(previous);
        var result = new List<InsightsTopEntry>();
        var ordered = current
            .OrderByDescending(kv => kv.Value.Plays)
            .ThenByDescending(kv => kv.Value.Minutes)
            .ThenBy(kv => describe(kv.Key).Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        for (var i = 0; i < Math.Min(topN, ordered.Count); i++)
        {
            var (id, agg) = ordered[i];
            var (name, subtitle, artworkId) = describe(id);
            int? rankChange = previousRanks.TryGetValue(id, out var prevRank)
                ? prevRank - (i + 1)
                : null;
            result.Add(new InsightsTopEntry(
                id,
                name,
                subtitle,
                artworkId,
                agg.Plays,
                Round1(agg.Minutes),
                rankChange));
        }
        return result;
    }

    private static Dictionary<Guid, int> BuildRanks(Dictionary<Guid, Agg> stats)
        => stats
            .OrderByDescending(kv => kv.Value.Plays)
            .ThenByDescending(kv => kv.Value.Minutes)
            .Select((kv, i) => (kv.Key, Rank: i + 1))
            .ToDictionary(x => x.Key, x => x.Rank);

    private static Dictionary<Guid, Agg> AggregateTracks(IEnumerable<PlayFact> facts)
    {
        var result = new Dictionary<Guid, Agg>();
        foreach (var fact in facts)
        {
            if (!result.TryGetValue(fact.TrackId, out var agg))
                result[fact.TrackId] = agg = new Agg();
            agg.Add(1, Minutes(fact));
        }
        return result;
    }

    private static Dictionary<Guid, Agg> AggregateAlbums(IEnumerable<PlayFact> facts)
    {
        var result = new Dictionary<Guid, Agg>();
        foreach (var fact in facts)
        {
            if (!result.TryGetValue(fact.AlbumId, out var agg))
                result[fact.AlbumId] = agg = new Agg();
            agg.Add(1, Minutes(fact));
        }
        return result;
    }

    private static Dictionary<Guid, Agg> AggregateArtists(
        IEnumerable<PlayFact> facts,
        IReadOnlyDictionary<Guid, List<CreditFact>> credits)
    {
        var result = new Dictionary<Guid, Agg>();
        foreach (var fact in facts)
        {
            foreach (var (artistId, _) in ArtistsOf(fact, credits))
            {
                if (!result.TryGetValue(artistId, out var agg))
                    result[artistId] = agg = new Agg();
                agg.Add(1, Minutes(fact));
            }
        }
        return result;
    }

    private static (Dictionary<Guid, Agg> Stats, int Untagged) AggregateGenres(
        IEnumerable<PlayFact> facts,
        IReadOnlyDictionary<Guid, List<GenreFact>> genresByTrack)
    {
        var result = new Dictionary<Guid, Agg>();
        var untagged = 0;
        foreach (var fact in facts)
        {
            var genres = genresByTrack.GetValueOrDefault(fact.TrackId);
            if (genres is null || genres.Count == 0)
            {
                untagged++;
                continue;
            }
            var distinct = genres.GroupBy(g => g.Id).Select(g => g.First()).ToList();
            var minutes = Minutes(fact) / distinct.Count;
            foreach (var genre in distinct)
            {
                if (!result.TryGetValue(genre.Id, out var agg))
                    result[genre.Id] = agg = new Agg();
                agg.Add(1, minutes);
            }
        }
        return (result, untagged);
    }

    private static List<InsightsGenreMonth> BuildGenreTimeline(
        IReadOnlyList<PlayFact> current,
        TimeSpan offset,
        DateOnly displayFirst,
        DateOnly displayLast,
        IReadOnlyList<Guid> topGenreIds,
        IReadOnlyDictionary<Guid, List<GenreFact>> genresByTrack,
        IReadOnlyDictionary<Guid, string> genreNames)
    {
        var months = new List<DateOnly>();
        for (var m = new DateOnly(displayFirst.Year, displayFirst.Month, 1);
             m <= new DateOnly(displayLast.Year, displayLast.Month, 1);
             m = m.AddMonths(1))
            months.Add(m);
        if (months.Count > 24)
            months = months.Skip(months.Count - 24).ToList();

        var factsByMonth = current
            .GroupBy(f => MonthStart(f.PlayedAt, offset))
            .ToDictionary(g => g.Key, g => g.ToList());
        var topSet = topGenreIds.ToHashSet();
        var result = new List<InsightsGenreMonth>();

        foreach (var month in months)
        {
            var counts = new Dictionary<Guid, int>();
            var tagged = 0;
            if (factsByMonth.TryGetValue(month, out var facts))
            {
                foreach (var fact in facts)
                {
                    var genres = genresByTrack.GetValueOrDefault(fact.TrackId);
                    if (genres is null) continue;
                    foreach (var genre in genres.Select(g => g.Id).Distinct())
                    {
                        tagged++;
                        if (topSet.Contains(genre))
                            counts[genre] = counts.GetValueOrDefault(genre) + 1;
                    }
                }
            }

            var entries = topGenreIds
                .Where(id => counts.GetValueOrDefault(id) > 0)
                .Select(id => new InsightsGenreCount(genreNames.GetValueOrDefault(id, "Unknown"), counts[id]))
                .ToList();
            var used = entries.Sum(e => e.Count);
            if (tagged > used)
                entries.Add(new InsightsGenreCount("Other", tagged - used));
            result.Add(new InsightsGenreMonth(
                month.ToString("yyyy-MM", CultureInfo.InvariantCulture), entries));
        }
        return result;
    }

    private static Dictionary<DateOnly, Agg> AggregateDays(IEnumerable<PlayFact> facts, TimeSpan offset)
    {
        var result = new Dictionary<DateOnly, Agg>();
        foreach (var fact in facts)
        {
            var date = LocalDate(fact.PlayedAt, offset);
            if (!result.TryGetValue(date, out var agg))
                result[date] = agg = new Agg();
            agg.Add(1, Minutes(fact));
        }
        return result;
    }

    private static List<InsightsDay> FillDays(
        Dictionary<DateOnly, Agg> map, DateOnly start, DateOnly end)
    {
        var result = new List<InsightsDay>();
        for (var date = start; date <= end; date = date.AddDays(1))
        {
            var agg = map.GetValueOrDefault(date);
            result.Add(new InsightsDay(
                date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                agg?.Plays ?? 0,
                Round1(agg?.Minutes ?? 0)));
        }
        return result;
    }

    private enum BucketKind { Week, Month }

    private static List<InsightsBucket> BuildBuckets(
        IReadOnlyList<PlayFact> facts,
        TimeSpan offset,
        DateOnly displayFirst,
        DateOnly displayLast,
        BucketKind kind)
    {
        var map = new Dictionary<DateOnly, Agg>();
        foreach (var fact in facts)
        {
            var date = LocalDate(fact.PlayedAt, offset);
            var key = kind == BucketKind.Week
                ? WeekStart(date)
                : new DateOnly(date.Year, date.Month, 1);
            if (!map.TryGetValue(key, out var agg))
                map[key] = agg = new Agg();
            agg.Add(1, Minutes(fact));
        }

        var result = new List<InsightsBucket>();
        var first = kind == BucketKind.Week
            ? WeekStart(displayFirst)
            : new DateOnly(displayFirst.Year, displayFirst.Month, 1);
        var last = kind == BucketKind.Week
            ? WeekStart(displayLast)
            : new DateOnly(displayLast.Year, displayLast.Month, 1);
        for (var key = first; key <= last; key = kind == BucketKind.Week ? key.AddDays(7) : key.AddMonths(1))
        {
            var agg = map.GetValueOrDefault(key);
            result.Add(new InsightsBucket(
                key.ToString(kind == BucketKind.Week ? "yyyy-MM-dd" : "yyyy-MM", CultureInfo.InvariantCulture),
                agg?.Plays ?? 0,
                Round1(agg?.Minutes ?? 0)));
        }
        return result;
    }

    private static (int Current, int Longest) ComputeStreaks(IReadOnlyList<DateOnly> dates, DateOnly today)
    {
        if (dates.Count == 0) return (0, 0);

        var longest = 1;
        var run = 1;
        for (var i = 1; i < dates.Count; i++)
        {
            if (dates[i] == dates[i - 1].AddDays(1))
                run++;
            else
                run = 1;
            if (run > longest) longest = run;
        }

        var last = dates[^1];
        if (last != today && last != today.AddDays(-1))
            return (0, longest);

        var current = 1;
        for (var i = dates.Count - 1; i > 0; i--)
        {
            if (dates[i] == dates[i - 1].AddDays(1))
                current++;
            else
                break;
        }
        return (current, longest);
    }

    private static double Entropy(IEnumerable<Agg> stats)
    {
        var counts = stats.Select(s => s.Plays).Where(p => p > 0).ToList();
        var total = counts.Sum();
        if (total <= 0) return 0;
        var entropy = 0.0;
        foreach (var count in counts)
        {
            var p = count / (double)total;
            entropy -= p * Math.Log(p);
        }
        return entropy;
    }

    private static double Minutes(PlayFact fact)
        => (fact.DurationMs ?? 0) / 60000.0;

    private static double Round1(double value) => Math.Round(value, 1, MidpointRounding.AwayFromZero);

    private static DateOnly LocalDate(DateTimeOffset value, TimeSpan offset)
    {
        var local = value.ToOffset(offset);
        return new DateOnly(local.Year, local.Month, local.Day);
    }

    private static DateOnly MonthStart(DateTimeOffset value, TimeSpan offset)
    {
        var local = value.ToOffset(offset);
        return new DateOnly(local.Year, local.Month, 1);
    }

    private static DateOnly WeekStart(DateOnly date)
        => date.AddDays(-(((int)date.DayOfWeek + 6) % 7));

    private static string DisplayArtist(
        PlayFact fact, IReadOnlyDictionary<Guid, List<CreditFact>> credits)
    {
        if (credits.TryGetValue(fact.TrackId, out var list) && list.Count > 0)
        {
            return ArtistCreditParsing.Display(
                list.Select(c => (c.CreditedAs, c.JoinPhrase)).ToList(),
                fact.ArtistName);
        }
        return fact.ArtistName;
    }

    private static IReadOnlyList<(Guid Id, string Name)> ArtistsOf(
        PlayFact fact, IReadOnlyDictionary<Guid, List<CreditFact>> credits)
    {
        if (credits.TryGetValue(fact.TrackId, out var list) && list.Count > 0)
        {
            return list
                .GroupBy(c => c.ArtistId)
                .Select(g => (g.Key, g.First().ArtistName))
                .ToList();
        }
        return [(fact.ArtistId, fact.ArtistName)];
    }

    // ---------------------------------------------------------------------- private types

    private sealed class PlayFact
    {
        public DateTimeOffset PlayedAt { get; set; }
        public Guid TrackId { get; set; }
        public string? Source { get; set; }
        public string Title { get; set; } = string.Empty;
        public long? DurationMs { get; set; }
        public Guid AlbumId { get; set; }
        public string AlbumName { get; set; } = string.Empty;
        public Guid ArtistId { get; set; }
        public string ArtistName { get; set; } = string.Empty;
    }

    private sealed record CreditFact(
        Guid ArtistId, string ArtistName, string CreditedAs, string JoinPhrase);

    private sealed record GenreFact(Guid Id, string Name);

    private sealed record TrackMeta(
        Guid Id, string Name, string Subtitle, Guid AlbumId, Guid ArtistId, string AlbumName);

    private sealed record TrackStat(
        Guid TrackId, int Count, DateTimeOffset First, DateTimeOffset Last);

    private sealed class Agg
    {
        public int Plays { get; private set; }
        public double Minutes { get; private set; }

        public void Add(int plays, double minutes)
        {
            Plays += plays;
            Minutes += minutes;
        }
    }
}
