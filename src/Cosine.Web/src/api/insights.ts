import { client } from './client';

export interface InsightsDay {
  date: string;
  plays: number;
  minutes: number;
}

export interface InsightsBucket {
  period: string;
  plays: number;
  minutes: number;
}

export interface InsightsSummary {
  totalPlays: number;
  totalMinutes: number;
  uniqueTracks: number;
  uniqueArtists: number;
  uniqueAlbums: number;
  uniqueGenres: number;
  activeDays: number;
  averagePlaysPerActiveDay: number;
  averageMinutesPerActiveDay: number;
  currentStreakDays: number;
  longestStreakDays: number;
  previousPlays: number | null;
  previousMinutes: number | null;
  previousUniqueTracks: number | null;
  previousUniqueArtists: number | null;
  nightPlays: number;
  nightShare: number;
}

export interface InsightsHistorySpan {
  earliestPlayedAt: string | null;
  totalPlays: number;
}

export interface InsightsActivity {
  daily: InsightsDay[];
  previousDaily: InsightsDay[];
  weekly: InsightsBucket[];
  previousWeekly: InsightsBucket[];
  monthly: InsightsBucket[];
  previousMonthly: InsightsBucket[];
  hours: number[];
  weekdays: number[];
}

export interface InsightsTopEntry {
  id: string;
  name: string;
  subtitle?: string | null;
  artworkId?: string | null;
  playCount: number;
  minutes: number;
  rankChange?: number | null;
}

export interface InsightsTop {
  tracks: InsightsTopEntry[];
  artists: InsightsTopEntry[];
  albums: InsightsTopEntry[];
}

export interface InsightsGenreEntry {
  id: string;
  name: string;
  playCount: number;
  minutes: number;
  share: number;
}

export interface InsightsGenreTrend {
  id: string;
  name: string;
  current: number;
  previous: number;
}

export interface InsightsGenreCount {
  name: string;
  count: number;
}

export interface InsightsGenreMonth {
  period: string;
  genres: InsightsGenreCount[];
}

export interface InsightsGenres {
  top: InsightsGenreEntry[];
  trend: InsightsGenreTrend[];
  timeline: InsightsGenreMonth[];
  diversity: number;
  effectiveGenres: number;
  untaggedPlays: number;
}

export interface InsightsRediscoveredTrack {
  id: string;
  name: string;
  subtitle?: string | null;
  artworkId?: string | null;
  playCount: number;
  gapDays: number;
}

export interface InsightsForgottenFavorite {
  id: string;
  name: string;
  subtitle?: string | null;
  artworkId?: string | null;
  starred: boolean;
  rating?: number | null;
  lastPlayedAt?: string | null;
  daysSinceLastPlay?: number | null;
}

export interface InsightsYearCoverage {
  year: number;
  total: number;
  heard: number;
}

export interface InsightsDiscoveryMonth {
  period: string;
  newTracks: number;
  totalExplored: number;
}

export interface InsightsExploration {
  libraryTracks: number;
  exploredTracks: number;
  exploredPercent: number;
  newTracksInPeriod: number;
  newArtistsInPeriod: number;
  rediscovered: InsightsRediscoveredTrack[];
  forgottenFavorites: InsightsForgottenFavorite[];
  comfortTracks: InsightsTopEntry[];
  yearCoverage: InsightsYearCoverage[];
  timeline: InsightsDiscoveryMonth[];
}

export interface InsightsHistogramBin {
  label: string;
  count: number;
}

export interface InsightsKeyCount {
  root: number;
  mode: string;
  name: string;
  count: number;
}

export interface InsightsFingerprintFacet {
  name: string;
  value: number;
}

export interface InsightsAudioTrackPoint {
  id: string;
  name: string;
  subtitle?: string | null;
  playCount: number;
  bpm: number;
  loudnessDb: number;
}

export interface InsightsAudioTimelinePoint {
  period: string;
  averageBpm: number;
  averageLoudnessDb: number;
}

export interface InsightsAudio {
  available: boolean;
  playedTracks: number;
  analyzedPlayedTracks: number;
  coveragePercent: number;
  averageBpm: number | null;
  averageLoudnessDb: number | null;
  averageKeyStrength: number | null;
  bpm: InsightsHistogramBin[];
  keys: InsightsKeyCount[];
  loudness: InsightsHistogramBin[];
  fingerprint: InsightsFingerprintFacet[];
  scatter: InsightsAudioTrackPoint[];
  timeline: InsightsAudioTimelinePoint[];
}

export interface InsightsSourceEntry {
  source: string;
  playCount: number;
  minutes: number;
  share: number;
}

export interface InsightsSources {
  breakdown: InsightsSourceEntry[];
}

export interface InsightsTrackRecord {
  trackId: string;
  name: string;
  subtitle?: string | null;
  artworkId?: string | null;
  durationMs: number;
}

export interface InsightsTrackStreak {
  trackId: string;
  name: string;
  subtitle?: string | null;
  artworkId?: string | null;
  count: number;
  date: string;
}

export interface InsightsStreak {
  artistId?: string | null;
  name: string;
  count: number;
  date: string;
}

export interface InsightsTrackDay {
  trackId: string;
  name: string;
  subtitle?: string | null;
  artworkId?: string | null;
  count: number;
  date: string;
}

export interface InsightsDayRecord {
  date: string;
  plays: number;
  minutes: number;
  uniqueArtists: number;
}

export interface InsightsArtistDayRecord {
  date: string;
  artistId?: string | null;
  artist: string;
  plays: number;
}

export interface InsightsPlayRecord {
  trackId: string;
  name: string;
  subtitle?: string | null;
  artworkId?: string | null;
  playedAt: string;
}

export interface InsightsRecords {
  longestTrack?: InsightsTrackRecord | null;
  shortestTrack?: InsightsTrackRecord | null;
  consecutiveTrack?: InsightsTrackStreak | null;
  consecutiveArtist?: InsightsStreak | null;
  mostPlayedTrackInADay?: InsightsTrackDay | null;
  busiestDay?: InsightsDayRecord | null;
  mostDiverseDay?: InsightsDayRecord | null;
  topArtistDay?: InsightsArtistDayRecord | null;
  firstPlay?: InsightsPlayRecord | null;
  lastPlay?: InsightsPlayRecord | null;
}

export interface ListeningInsights {
  utcOffsetMinutes: number;
  periodLabel: string;
  hasHistory: boolean;
  summary: InsightsSummary;
  historySpan: InsightsHistorySpan;
  activity: InsightsActivity;
  top: InsightsTop;
  genres: InsightsGenres;
  exploration: InsightsExploration;
  audio: InsightsAudio;
  sources: InsightsSources;
  records: InsightsRecords;
}

export type InsightsRange = 'month' | 'year' | 'all';

export interface InsightsRequest {
  range: InsightsRange;
  year?: number;
  month?: number;
  tzOffsetMinutes?: number;
}

export const getInsights = ({
  range,
  year,
  month,
  tzOffsetMinutes = -new Date().getTimezoneOffset(),
}: InsightsRequest): Promise<ListeningInsights> => {
  const params = new URLSearchParams({
    range,
    tzOffsetMinutes: String(tzOffsetMinutes),
  });
  if (year !== undefined) params.set('year', String(year));
  if (month !== undefined) params.set('month', String(month));
  return client.get<ListeningInsights>(`api/me/insights?${params}`);
};

export interface HealthItem { id: string; kind: string; name: string; detail: string }
export interface HealthCategory {
  key: string; title: string; description: string; count: number; items: HealthItem[];
}
export interface LibraryHealthReport {
  checkedAt: string; totalTracks: number; totalAlbums: number; mediaRootAvailable: boolean; categories: HealthCategory[];
}

export const getLibraryHealth = () => client.get<LibraryHealthReport>('api/admin/library-health');
