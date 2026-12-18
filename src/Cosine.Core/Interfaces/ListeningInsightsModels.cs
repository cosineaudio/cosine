namespace Cosine.Core.Interfaces;

public enum InsightsRange
{
    Month,
    Year,
    All
}

public sealed record InsightsQuery(
    InsightsRange Range,
    int Year,
    int Month,
    int UtcOffsetMinutes = 0)
{
    public TimeSpan Offset => TimeSpan.FromMinutes(Math.Clamp(UtcOffsetMinutes, -840, 840));
}

public sealed record ListeningInsights(
    int UtcOffsetMinutes,
    string PeriodLabel,
    bool HasHistory,
    InsightsSummary Summary,
    InsightsHistorySpan HistorySpan,
    InsightsActivity Activity,
    InsightsTop Top,
    InsightsGenres Genres,
    InsightsExploration Exploration,
    InsightsAudio Audio,
    InsightsSources Sources,
    InsightsRecords Records);

public sealed record InsightsSummary(
    long TotalPlays,
    double TotalMinutes,
    int UniqueTracks,
    int UniqueArtists,
    int UniqueAlbums,
    int UniqueGenres,
    int ActiveDays,
    double AveragePlaysPerActiveDay,
    double AverageMinutesPerActiveDay,
    int CurrentStreakDays,
    int LongestStreakDays,
    long? PreviousPlays,
    double? PreviousMinutes,
    int? PreviousUniqueTracks,
    int? PreviousUniqueArtists,
    int NightPlays,
    double NightShare);

public sealed record InsightsHistorySpan(
    DateTimeOffset? EarliestPlayedAt,
    long TotalPlays);

public sealed record InsightsDay(string Date, int Plays, double Minutes);

public sealed record InsightsBucket(string Period, int Plays, double Minutes);

public sealed record InsightsActivity(
    IReadOnlyList<InsightsDay> Daily,
    IReadOnlyList<InsightsDay> PreviousDaily,
    IReadOnlyList<InsightsBucket> Weekly,
    IReadOnlyList<InsightsBucket> PreviousWeekly,
    IReadOnlyList<InsightsBucket> Monthly,
    IReadOnlyList<InsightsBucket> PreviousMonthly,
    IReadOnlyList<int> Hours,
    IReadOnlyList<int> Weekdays);

public sealed record InsightsTopEntry(
    Guid Id,
    string Name,
    string? Subtitle,
    Guid? ArtworkId,
    int PlayCount,
    double Minutes,
    int? RankChange);

public sealed record InsightsTop(
    IReadOnlyList<InsightsTopEntry> Tracks,
    IReadOnlyList<InsightsTopEntry> Artists,
    IReadOnlyList<InsightsTopEntry> Albums);

public sealed record InsightsGenreEntry(
    Guid Id,
    string Name,
    int PlayCount,
    double Minutes,
    double Share);

public sealed record InsightsGenreTrend(Guid Id, string Name, int Current, int Previous);

public sealed record InsightsGenreCount(string Name, int Count);

public sealed record InsightsGenreMonth(string Period, IReadOnlyList<InsightsGenreCount> Genres);

public sealed record InsightsGenres(
    IReadOnlyList<InsightsGenreEntry> Top,
    IReadOnlyList<InsightsGenreTrend> Trend,
    IReadOnlyList<InsightsGenreMonth> Timeline,
    double Diversity,
    double EffectiveGenres,
    long UntaggedPlays);

public sealed record InsightsRediscoveredTrack(
    Guid Id,
    string Name,
    string? Subtitle,
    Guid? ArtworkId,
    int PlayCount,
    int GapDays);

public sealed record InsightsForgottenFavorite(
    Guid Id,
    string Name,
    string? Subtitle,
    Guid? ArtworkId,
    bool Starred,
    int? Rating,
    DateTimeOffset? LastPlayedAt,
    int? DaysSinceLastPlay);

public sealed record InsightsYearCoverage(int Year, int Total, int Heard);

public sealed record InsightsDiscoveryMonth(string Period, int NewTracks, int TotalExplored);

public sealed record InsightsExploration(
    int LibraryTracks,
    int ExploredTracks,
    double ExploredPercent,
    int NewTracksInPeriod,
    int NewArtistsInPeriod,
    IReadOnlyList<InsightsRediscoveredTrack> Rediscovered,
    IReadOnlyList<InsightsForgottenFavorite> ForgottenFavorites,
    IReadOnlyList<InsightsTopEntry> ComfortTracks,
    IReadOnlyList<InsightsYearCoverage> YearCoverage,
    IReadOnlyList<InsightsDiscoveryMonth> Timeline);

public sealed record InsightsHistogramBin(string Label, int Count);

public sealed record InsightsKeyCount(int Root, string Mode, string Name, int Count);

public sealed record InsightsFingerprintFacet(string Name, double Value);

public sealed record InsightsAudioTrackPoint(
    Guid Id,
    string Name,
    string? Subtitle,
    int PlayCount,
    double Bpm,
    double LoudnessDb);

public sealed record InsightsAudioTimelinePoint(
    string Period,
    double AverageBpm,
    double AverageLoudnessDb);

public sealed record InsightsAudio(
    bool Available,
    int PlayedTracks,
    int AnalyzedPlayedTracks,
    double CoveragePercent,
    double? AverageBpm,
    double? AverageLoudnessDb,
    double? AverageKeyStrength,
    IReadOnlyList<InsightsHistogramBin> Bpm,
    IReadOnlyList<InsightsKeyCount> Keys,
    IReadOnlyList<InsightsHistogramBin> Loudness,
    IReadOnlyList<InsightsFingerprintFacet> Fingerprint,
    IReadOnlyList<InsightsAudioTrackPoint> Scatter,
    IReadOnlyList<InsightsAudioTimelinePoint> Timeline);

public sealed record InsightsSourceEntry(string Source, int PlayCount, double Minutes, double Share);

public sealed record InsightsSources(IReadOnlyList<InsightsSourceEntry> Breakdown);

public sealed record InsightsTrackRecord(
    Guid TrackId,
    string Name,
    string? Subtitle,
    long DurationMs);

public sealed record InsightsTrackStreak(
    string Name,
    int Count,
    string Date);

public sealed record InsightsStreak(string Name, int Count, string Date);

public sealed record InsightsTrackDay(
    string Name,
    int Count,
    string Date);

public sealed record InsightsDayRecord(string Date, int Plays, double Minutes, int UniqueArtists);

public sealed record InsightsArtistDayRecord(string Date, string Artist, int Plays);

public sealed record InsightsPlayRecord(
    string Name,
    string PlayedAt);

public sealed record InsightsRecords(
    InsightsTrackRecord? LongestTrack,
    InsightsTrackRecord? ShortestTrack,
    InsightsTrackStreak? ConsecutiveTrack,
    InsightsStreak? ConsecutiveArtist,
    InsightsTrackDay? MostPlayedTrackInADay,
    InsightsDayRecord? BusiestDay,
    InsightsDayRecord? MostDiverseDay,
    InsightsArtistDayRecord? TopArtistDay,
    InsightsPlayRecord? FirstPlay,
    InsightsPlayRecord? LastPlay);
