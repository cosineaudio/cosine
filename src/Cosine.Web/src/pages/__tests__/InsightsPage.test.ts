import { beforeEach, describe, expect, it, vi } from 'vitest';
import { flushPromises, mount } from '@vue/test-utils';
import InsightsPage from '../InsightsPage.vue';
import { getInsights, type ListeningInsights } from '@/api/insights';

vi.mock('@/api/insights', () => ({ getInsights: vi.fn() }));
vi.mock('@/composables/usePlayback', () => ({ usePlayback: () => ({ playTracks: vi.fn() }) }));

function emptyInsights(overrides: Partial<ListeningInsights> = {}): ListeningInsights {
  return {
    utcOffsetMinutes: 0,
    periodLabel: 'October 2026',
    hasHistory: false,
    summary: {
      totalPlays: 0, totalMinutes: 0, uniqueTracks: 0, uniqueArtists: 0, uniqueAlbums: 0,
      uniqueGenres: 0, activeDays: 0, averagePlaysPerActiveDay: 0, averageMinutesPerActiveDay: 0,
      currentStreakDays: 0, longestStreakDays: 0, previousPlays: 0, previousMinutes: 0,
      previousUniqueTracks: 0, previousUniqueArtists: 0, nightPlays: 0, nightShare: 0,
    },
    historySpan: { earliestPlayedAt: null, totalPlays: 0 },
    activity: {
      daily: [{ date: '2026-10-01', plays: 0, minutes: 0 }],
      previousDaily: [], weekly: [], previousWeekly: [], monthly: [], previousMonthly: [],
      hours: Array.from({ length: 24 }, () => 0),
      weekdays: Array.from({ length: 7 }, () => 0),
    },
    top: { tracks: [], artists: [], albums: [] },
    genres: { top: [], trend: [], timeline: [], diversity: 0, effectiveGenres: 0, untaggedPlays: 0 },
    exploration: {
      libraryTracks: 100, exploredTracks: 25, exploredPercent: 25,
      newTracksInPeriod: 0, newArtistsInPeriod: 0,
      rediscovered: [], forgottenFavorites: [], comfortTracks: [], yearCoverage: [], timeline: [],
    },
    audio: {
      available: false, playedTracks: 0, analyzedPlayedTracks: 0, coveragePercent: 0,
      averageBpm: null, averageLoudnessDb: null, averageKeyStrength: null,
      bpm: [], keys: [], loudness: [], fingerprint: [], scatter: [], timeline: [],
    },
    sources: { breakdown: [] },
    records: {
      longestTrack: null, shortestTrack: null, consecutiveTrack: null, consecutiveArtist: null,
      mostPlayedTrackInADay: null, busiestDay: null, mostDiverseDay: null, topArtistDay: null,
      firstPlay: null, lastPlay: null,
    },
    ...overrides,
  };
}

const options = { global: { stubs: { RouterLink: { template: '<a><slot /></a>' } } } };

beforeEach(() => {
  vi.resetAllMocks();
  vi.mocked(getInsights).mockResolvedValue(emptyInsights());
});

describe('InsightsPage', () => {
  it('shows an honest empty period and retained-history exploration', async () => {
    const wrapper = mount(InsightsPage, options);
    await flushPromises();

    expect(wrapper.text()).toContain('No listening recorded in this period');
    expect(wrapper.get('[role="progressbar"]').attributes('aria-valuenow')).toBe('25');
    expect(wrapper.text()).toContain('25 of 100 tracks heard');
    expect(wrapper.text()).not.toContain('Listening activity');
    expect(getInsights).toHaveBeenCalledWith(expect.objectContaining({
      range: 'month',
      tzOffsetMinutes: expect.any(Number),
    }));
  });

  it('requests year and all-time ranges and steps the year', async () => {
    const wrapper = mount(InsightsPage, options);
    await flushPromises();
    const now = new Date();
    const currentYear = now.getFullYear();

    await wrapper.findAll('button').find((b) => b.text() === 'Year')!.trigger('click');
    await flushPromises();
    expect(getInsights).toHaveBeenLastCalledWith(expect.objectContaining({ range: 'year', year: currentYear }));

    await wrapper.get('[aria-label="Previous period"]').trigger('click');
    await flushPromises();
    expect(getInsights).toHaveBeenLastCalledWith(expect.objectContaining({ range: 'year', year: currentYear - 1 }));

    await wrapper.findAll('button').find((b) => b.text() === 'All time')!.trigger('click');
    await flushPromises();
    expect(getInsights).toHaveBeenLastCalledWith(expect.objectContaining({ range: 'all' }));
  });

  it('offers retry when the request fails', async () => {
    vi.mocked(getInsights).mockRejectedValueOnce(new Error('Could not load insights'));
    const wrapper = mount(InsightsPage, options);
    await flushPromises();
    expect(wrapper.get('[role="alert"]').text()).toContain('Could not load insights');
    await wrapper.get('[role="alert"] button').trigger('click');
    await flushPromises();
    expect(wrapper.find('[role="alert"]').exists()).toBe(false);
    expect(wrapper.text()).toContain('Explore your library');
  });

  it('renders the full insight sections when history exists', async () => {
    const rich = emptyInsights({
      hasHistory: true,
      periodLabel: 'October 2026',
      summary: {
        ...emptyInsights().summary,
        totalPlays: 42, totalMinutes: 126, uniqueTracks: 12, uniqueArtists: 8,
        uniqueAlbums: 5, uniqueGenres: 4, activeDays: 12,
        averagePlaysPerActiveDay: 3.5, averageMinutesPerActiveDay: 10.5,
        currentStreakDays: 3, longestStreakDays: 14, previousPlays: 30, previousMinutes: 90,
        previousUniqueTracks: 10, previousUniqueArtists: 7,
        nightPlays: 8, nightShare: 0.19,
      },
      exploration: { ...emptyInsights().exploration, exploredTracks: 25, exploredPercent: 25, libraryTracks: 100 },
      top: {
        tracks: [{ id: 't1', name: 'Track One', subtitle: 'Artist', artworkId: 'a1', playCount: 5, minutes: 15 }],
        artists: [{ id: 'ar1', name: 'Artist', subtitle: null, artworkId: 'ar1', playCount: 5, minutes: 15 }],
        albums: [{ id: 'al1', name: 'Album', subtitle: 'Artist', artworkId: 'al1', playCount: 5, minutes: 15 }],
      },
      genres: {
        ...emptyInsights().genres,
        top: [{ id: 'g1', name: 'Rock', playCount: 10, minutes: 30, share: 0.24 }],
      },
      records: {
        ...emptyInsights().records,
        busiestDay: { date: '2026-10-03', plays: 12, minutes: 36, uniqueArtists: 5 },
      },
    });
    vi.mocked(getInsights).mockResolvedValue(rich);
    const wrapper = mount(InsightsPage, options);
    await flushPromises();

    const text = wrapper.text();
    expect(text).toContain('Listening activity');
    expect(text).toContain('Listening over time');
    expect(text).toContain('Top tracks');
    expect(text).toContain('Genre mix');
    expect(text).toContain('Explore your library');
    expect(text).toContain('Sound profile');
    expect(text).toContain('Records & fun facts');
    expect(text).toContain('Track One');
  });
});
