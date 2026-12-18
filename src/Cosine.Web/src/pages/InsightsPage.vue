<script setup lang="ts">
import { computed, ref, watch } from 'vue';
import {
  BarChart3, CalendarDays, ChevronLeft, ChevronRight, Clock3, Flame, ListMusic, Mic2, Moon, PlayCircle, Sparkles,
} from 'lucide-vue-next';
import { toast } from 'vue-sonner';
import { getInsights, type InsightsRange, type ListeningInsights } from '@/api/insights';
import { getTrack } from '@/api/browsing';
import { usePlayback } from '@/composables/usePlayback';
import EmptyState from '@/components/ui/EmptyState.vue';
import Spinner from '@/components/ui/Spinner.vue';
import InsightCard from '@/components/insights/InsightCard.vue';
import StatCard from '@/components/insights/StatCard.vue';
import ActivityHeatmap from '@/components/insights/ActivityHeatmap.vue';
import ActivityTrendChart, { type TrendPoint } from '@/components/insights/ActivityTrendChart.vue';
import ListeningClock from '@/components/insights/ListeningClock.vue';
import WeekdayBars from '@/components/insights/WeekdayBars.vue';
import TopListCard from '@/components/insights/TopListCard.vue';
import GenreTreemap from '@/components/insights/GenreTreemap.vue';
import GenreStackedArea from '@/components/insights/GenreStackedArea.vue';
import GenreTrendBars from '@/components/insights/GenreTrendBars.vue';
import ExplorationSection from '@/components/insights/ExplorationSection.vue';
import SoundProfileSection from '@/components/insights/SoundProfileSection.vue';
import RecordsSection from '@/components/insights/RecordsSection.vue';
import {
  formatDate, formatDelta, formatHour, formatMinutes, formatMonthYear,
  formatNumber, formatUtcOffset, sourceLabel,
} from '@/lib/insights';

const now = new Date();
const currentYear = now.getFullYear();
const currentMonth = `${currentYear}-${String(now.getMonth() + 1).padStart(2, '0')}`;
const todayIso = `${currentYear}-${String(now.getMonth() + 1).padStart(2, '0')}-${String(now.getDate()).padStart(2, '0')}`;

const range = ref<InsightsRange>('month');
const month = ref(currentMonth);
const year = ref(currentYear);
const granularity = ref<'daily' | 'weekly' | 'monthly'>('daily');
const data = ref<ListeningInsights | null>(null);
const loading = ref(true);
const error = ref('');
const offsetMinutes = ref(-new Date().getTimezoneOffset());
const { playTracks } = usePlayback();

const rangeOptions: { key: InsightsRange; label: string }[] = [
  { key: 'month', label: 'Month' },
  { key: 'year', label: 'Year' },
  { key: 'all', label: 'All time' },
];
const granularityOptions: { key: 'daily' | 'weekly' | 'monthly'; label: string }[] = [
  { key: 'daily', label: 'Daily' },
  { key: 'weekly', label: 'Weekly' },
  { key: 'monthly', label: 'Monthly' },
];

let requestId = 0;

async function load() {
  const id = ++requestId;
  loading.value = true;
  error.value = '';
  data.value = null;
  const tzOffsetMinutes = -new Date().getTimezoneOffset();
  let y = currentYear;
  let m = now.getMonth() + 1;
  if (range.value === 'month') {
    const [py, pm] = month.value.split('-').map(Number);
    y = py!;
    m = pm!;
  } else if (range.value === 'year') {
    y = year.value;
  }
  try {
    const result = await getInsights({ range: range.value, year: y, month: m, tzOffsetMinutes });
    if (id === requestId) {
      data.value = result;
      offsetMinutes.value = result.utcOffsetMinutes;
    }
  } catch (e) {
    if (id === requestId) error.value = e instanceof Error ? e.message : 'Could not load insights';
  } finally {
    if (id === requestId) loading.value = false;
  }
}

watch(range, () => {
  granularity.value = range.value === 'month' ? 'daily' : 'monthly';
  void load();
}, { immediate: true });
watch([month, year], () => void load());

function shiftMonth(delta: number) {
  const [y, m] = month.value.split('-').map(Number);
  const date = new Date(y!, m! - 1 + delta, 1);
  const value = `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, '0')}`;
  if (value >= '1970-01' && value <= currentMonth) month.value = value;
}
function shiftYear(delta: number) {
  const next = year.value + delta;
  if (next >= 1970 && next <= currentYear) year.value = next;
}

const canPrev = computed(() => range.value === 'month' ? month.value > '1970-01' : year.value > 1970);
const canNext = computed(() => range.value === 'month' ? month.value < currentMonth : year.value < currentYear);
const periodLabel = computed(() => {
  if (range.value === 'month') return formatMonthYear(month.value);
  if (range.value === 'year') return String(year.value);
  return data.value?.periodLabel ?? 'All time';
});
const allTimeSince = computed(() => data.value?.historySpan.earliestPlayedAt
  ? `Since ${formatDate(data.value.historySpan.earliestPlayedAt)}`
  : 'All time');

function stepPeriod(delta: number) {
  if (range.value === 'month') shiftMonth(delta);
  else if (range.value === 'year') shiftYear(delta);
}

const wrappedYear = computed(() => {
  if (range.value === 'month') return Number(month.value.slice(0, 4));
  if (range.value === 'year') return year.value;
  return currentYear;
});

const trend = computed<{ points: TrendPoint[]; previous: { label: string; value: number }[] }>(() => {
  if (!data.value) return { points: [], previous: [] };
  const a = data.value.activity;
  if (granularity.value === 'daily') {
    return {
      points: a.daily.filter((d) => d.date <= todayIso).map((d) => ({
        label: formatDate(d.date, { month: 'short', day: 'numeric', year: undefined }),
        value: d.plays,
        minutes: d.minutes,
      })),
      previous: a.previousDaily.map((d) => ({ label: d.date, value: d.plays })),
    };
  }
  if (granularity.value === 'weekly') {
    return {
      points: a.weekly.map((b) => ({
        label: formatDate(b.period, { month: 'short', day: 'numeric', year: undefined }),
        value: b.plays,
        minutes: b.minutes,
      })),
      previous: a.previousWeekly.map((b) => ({ label: b.period, value: b.plays })),
    };
  }
  return {
    points: a.monthly.map((b) => ({
      label: formatMonthYear(b.period),
      value: b.plays,
      minutes: b.minutes,
    })),
    previous: a.previousMonthly.map((b) => ({ label: b.period, value: b.plays })),
  };
});

const peakHour = computed(() => {
  if (!data.value) return 0;
  let best = 0;
  data.value.activity.hours.forEach((count, hour) => {
    if (count > (data.value!.activity.hours[best] ?? 0)) best = hour;
  });
  return best;
});

const sources = computed(() => data.value?.sources.breakdown ?? []);

function deltaPositive(delta: string | null): boolean | null {
  if (!delta) return null;
  return delta.startsWith('+');
}

async function play(id: string) {
  try {
    await playTracks([await getTrack(id)], 0);
  } catch {
    toast.error('Could not play this track');
  }
}
</script>

<template>
  <div class="mx-auto max-w-screen-2xl space-y-5 px-4 pb-20 pt-6 sm:px-6 sm:pt-8" :aria-busy="loading">
    <header class="flex flex-col gap-4 xl:flex-row xl:items-end xl:justify-between">
      <div class="min-w-0">
        <p class="label">Listening insights</p>
        <h1 class="mt-2 font-display font-bold tracking-tight text-text" :style="{ fontSize: 'var(--text-display-l)', lineHeight: '1' }">
          {{ periodLabel }}
        </h1>
        <p class="mt-2 text-xs text-muted">
          Local time ({{ formatUtcOffset(offsetMinutes) }})
          <span v-if="data"> · {{ formatNumber(data.summary.totalPlays) }} plays in range</span>
        </p>
      </div>
      <div class="flex flex-wrap items-center gap-2">
        <div class="inline-flex rounded-control border border-border bg-surface p-0.5" role="group" aria-label="Insights range">
          <button
            v-for="option in rangeOptions"
            :key="option.key"
            type="button"
            :aria-pressed="range === option.key"
            class="rounded-[3px] px-3 py-1.5 text-xs font-medium transition-colors"
            :class="range === option.key ? 'bg-accent text-accent-ink' : 'text-muted hover:bg-surface-2 hover:text-text'"
            @click="range = option.key"
          >
            {{ option.label }}
          </button>
        </div>
        <div v-if="range !== 'all'" class="flex items-center rounded-control border border-border bg-surface" role="group" aria-label="Selected period">
          <button
            type="button"
            aria-label="Previous period"
            :disabled="!canPrev"
            class="grid h-9 w-9 shrink-0 place-items-center rounded-l-control text-muted transition-colors hover:bg-surface-2 hover:text-text disabled:pointer-events-none disabled:opacity-25"
            @click="stepPeriod(-1)"
          >
            <ChevronLeft :size="16" :stroke-width="1.75" />
          </button>
          <span class="flex h-9 min-w-32 items-center justify-center border-x border-border px-3 text-sm font-medium text-text" aria-live="polite">
            {{ range === 'month' ? formatMonthYear(month) : year }}
          </span>
          <button
            type="button"
            aria-label="Next period"
            :disabled="!canNext"
            class="grid h-9 w-9 shrink-0 place-items-center rounded-r-control text-muted transition-colors hover:bg-surface-2 hover:text-text disabled:pointer-events-none disabled:opacity-25"
            @click="stepPeriod(1)"
          >
            <ChevronRight :size="16" :stroke-width="1.75" />
          </button>
        </div>
        <span v-else class="flex h-9 items-center rounded-control border border-border bg-surface px-3 text-sm text-muted">
          {{ allTimeSince }}
        </span>
        <RouterLink
          :to="{ name: 'wrapped', query: { year: String(wrappedYear) } }"
          class="flex h-9 items-center gap-2 rounded-control bg-accent px-3.5 text-sm font-medium text-accent-ink transition-transform hover:scale-[1.02] active:scale-95"
        >
          <Sparkles :size="15" :stroke-width="2" />
          Wrapped
        </RouterLink>
      </div>
    </header>

    <p v-if="error" role="alert" class="text-sm text-danger">
      {{ error }} <button type="button" class="underline" @click="load">Retry</button>
    </p>

    <div v-if="loading" role="status" class="flex items-center gap-3 py-12 text-muted">
      <Spinner /> Loading your listening…
    </div>

    <template v-if="data && !loading">
      <EmptyState
        v-if="!data.hasHistory"
        :icon="BarChart3"
        title="No listening recorded in this period"
        :description="range === 'all' ? 'Play some music and your listening history will take shape here.' : 'Play some music or choose another period to see your listening patterns.'"
      />

      <template v-else>
        <div class="grid grid-cols-2 gap-4 lg:grid-cols-4">
          <StatCard
            label="Plays"
            :value="formatNumber(data.summary.totalPlays)"
            :icon="PlayCircle"
            :delta="formatDelta(data.summary.totalPlays, data.summary.previousPlays)"
            :positive="deltaPositive(formatDelta(data.summary.totalPlays, data.summary.previousPlays))"
            :hint="data.summary.previousPlays != null ? 'vs previous' : undefined"
          />
          <StatCard
            label="Listening time"
            :value="formatMinutes(data.summary.totalMinutes)"
            :icon="Clock3"
            :delta="formatDelta(data.summary.totalMinutes, data.summary.previousMinutes)"
            :positive="deltaPositive(formatDelta(data.summary.totalMinutes, data.summary.previousMinutes))"
            :hint="data.summary.previousMinutes != null ? 'vs previous' : undefined"
          />
          <StatCard
            label="Artists"
            :value="formatNumber(data.summary.uniqueArtists)"
            :icon="Mic2"
            :delta="formatDelta(data.summary.uniqueArtists, data.summary.previousUniqueArtists)"
            :positive="deltaPositive(formatDelta(data.summary.uniqueArtists, data.summary.previousUniqueArtists))"
            :hint="data.summary.previousUniqueArtists != null ? 'vs previous' : undefined"
          />
          <StatCard
            label="Tracks"
            :value="formatNumber(data.summary.uniqueTracks)"
            :icon="ListMusic"
            :delta="formatDelta(data.summary.uniqueTracks, data.summary.previousUniqueTracks)"
            :positive="deltaPositive(formatDelta(data.summary.uniqueTracks, data.summary.previousUniqueTracks))"
            :hint="data.summary.previousUniqueTracks != null ? 'vs previous' : undefined"
          />
        </div>

        <div class="grid grid-cols-2 gap-4 lg:grid-cols-4">
          <div class="rounded-control border border-border bg-surface p-4">
            <div class="flex items-center justify-between gap-2">
              <p class="label">Active days</p>
              <CalendarDays :size="15" :stroke-width="1.75" class="shrink-0 text-muted" />
            </div>
            <p class="mt-2 font-mono text-2xl font-semibold text-text">{{ formatNumber(data.summary.activeDays) }}</p>
            <p class="mt-1 text-xs text-muted"><span class="font-mono">{{ data.summary.averagePlaysPerActiveDay }}</span> plays · {{ formatMinutes(data.summary.averageMinutesPerActiveDay) }} / active day</p>
          </div>
          <div class="rounded-control border border-border bg-surface p-4">
            <div class="flex items-center justify-between gap-2">
              <p class="label">Streak</p>
              <Flame :size="15" :stroke-width="1.75" class="shrink-0 text-muted" />
            </div>
            <p class="mt-2 text-2xl font-semibold text-text"><span class="font-mono">{{ data.summary.currentStreakDays }}</span><span class="ml-1 text-xs font-normal text-muted">days</span></p>
            <p class="mt-1 text-xs text-muted">Longest: <span class="font-mono">{{ data.summary.longestStreakDays }}</span> days</p>
          </div>
          <div class="rounded-control border border-border bg-surface p-4">
            <div class="flex items-center justify-between gap-2">
              <p class="label">Peak hour</p>
              <Clock3 :size="15" :stroke-width="1.75" class="shrink-0 text-muted" />
            </div>
            <p class="mt-2 font-mono text-2xl font-semibold text-text">{{ formatHour(peakHour) }}</p>
            <p class="mt-1 text-xs text-muted"><span class="font-mono">{{ formatNumber(data.activity.hours[peakHour] ?? 0) }}</span> plays</p>
          </div>
          <div class="rounded-control border border-border bg-surface p-4">
            <div class="flex items-center justify-between gap-2">
              <p class="label">After dark</p>
              <Moon :size="15" :stroke-width="1.75" class="shrink-0 text-muted" />
            </div>
            <p class="mt-2 font-mono text-2xl font-semibold text-text">{{ Math.round(data.summary.nightShare * 100) }}%</p>
            <p class="mt-1 text-xs text-muted"><span class="font-mono">{{ formatNumber(data.summary.nightPlays) }}</span> plays</p>
          </div>
        </div>

        <InsightCard title="Listening activity">
          <ActivityHeatmap :days="data.activity.daily" :title="`Listening activity for ${periodLabel}`" />
        </InsightCard>

        <InsightCard title="Listening over time">
          <template #action>
            <div class="inline-flex rounded-control border border-border bg-bg p-0.5" role="group" aria-label="Trend granularity">
              <button
                v-for="option in granularityOptions"
                :key="option.key"
                type="button"
                :aria-pressed="granularity === option.key"
                class="rounded-[2px] px-2.5 py-1 text-[11px] font-medium transition-colors"
                :class="granularity === option.key ? 'bg-surface-2 text-text' : 'text-muted hover:text-text'"
                @click="granularity = option.key"
              >
                {{ option.label }}
              </button>
            </div>
          </template>
          <ActivityTrendChart :points="trend.points" :previous="trend.previous" value-label="plays" />
        </InsightCard>

        <div class="grid gap-4 lg:grid-cols-2">
          <InsightCard title="Listening clock">
            <ListeningClock :hours="data.activity.hours" />
          </InsightCard>
          <InsightCard title="By weekday">
            <WeekdayBars :weekdays="data.activity.weekdays" />
          </InsightCard>
        </div>

        <div class="grid gap-4 lg:grid-cols-3">
          <TopListCard title="Top tracks" kind="track" :entries="data.top.tracks" @play="play" />
          <TopListCard title="Top artists" kind="artist" :entries="data.top.artists" />
          <TopListCard title="Top albums" kind="album" :entries="data.top.albums" />
        </div>

        <div class="grid gap-4 lg:grid-cols-2">
          <InsightCard title="Genre mix" class="flex flex-col">
            <div class="flex flex-1 flex-col">
              <div class="min-h-64 flex-1">
                <GenreTreemap :entries="data.genres.top" />
              </div>
              <div class="mt-4 grid grid-cols-3 gap-3 border-t border-border pt-4 text-xs">
                <div>
                  <p class="label">Effective genres</p>
                  <p class="mt-1 font-mono text-base font-semibold text-text">{{ data.genres.effectiveGenres.toFixed(1) }}</p>
                </div>
                <div>
                  <p class="label">Diversity</p>
                  <p class="mt-1 font-mono text-base font-semibold text-text">{{ data.genres.diversity.toFixed(2) }}</p>
                </div>
                <div>
                  <p class="label">Untagged plays</p>
                  <p class="mt-1 font-mono text-base font-semibold text-text">{{ formatNumber(data.genres.untaggedPlays) }}</p>
                </div>
              </div>
            </div>
          </InsightCard>
          <InsightCard title="Genre over time" class="flex flex-col">
            <GenreStackedArea v-if="data.genres.timeline.length > 1" :timeline="data.genres.timeline" />
            <GenreTrendBars v-else :trend="data.genres.trend" />
          </InsightCard>
        </div>

        <ExplorationSection :exploration="data.exploration" />
        <SoundProfileSection :audio="data.audio" />
        <RecordsSection :records="data.records" />

        <InsightCard v-if="sources.length" title="Where you listen">
          <div class="grid gap-3 sm:grid-cols-2 lg:grid-cols-3">
            <div v-for="entry in sources" :key="entry.source" class="rounded-control border border-border bg-bg/40 p-3.5">
              <div class="flex items-center justify-between gap-2 text-sm">
                <span class="font-medium text-text">{{ sourceLabel(entry.source) }}</span>
                <span class="font-mono text-xs text-muted">{{ Math.round(entry.share * 100) }}%</span>
              </div>
              <div class="mt-2 h-1.5 overflow-hidden rounded-full bg-surface-2">
                <div class="h-full rounded-full bg-text/80" :style="{ width: `${entry.share * 100}%` }" />
              </div>
              <p class="mt-2 text-xs text-muted">{{ formatNumber(entry.playCount) }} plays · {{ formatMinutes(entry.minutes) }}</p>
            </div>
          </div>
        </InsightCard>
      </template>

      <ExplorationSection
        v-if="!data.hasHistory && data.exploration.libraryTracks > 0"
        :exploration="data.exploration"
      />

      <p class="pt-2 text-[11px] text-muted">
        <template v-if="data.historySpan.earliestPlayedAt">
          {{ formatDate(data.historySpan.earliestPlayedAt) }} · {{ formatNumber(data.historySpan.totalPlays) }} plays on record
        </template>
      </p>
    </template>
  </div>
</template>
