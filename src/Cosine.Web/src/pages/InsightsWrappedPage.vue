<script setup lang="ts">
import { computed, ref, watch } from 'vue';
import { useRoute, useRouter } from 'vue-router';
import { ArrowLeft, Check, ChevronLeft, ChevronRight, Copy, Sparkles } from 'lucide-vue-next';
import { toast } from 'vue-sonner';
import { getInsights, type ListeningInsights } from '@/api/insights';
import CoverArt from '@/components/CoverArt.vue';
import Spinner from '@/components/ui/Spinner.vue';
import EmptyState from '@/components/ui/EmptyState.vue';
import InsightCard from '@/components/insights/InsightCard.vue';
import ActivityTrendChart from '@/components/insights/ActivityTrendChart.vue';
import RadarChart from '@/components/insights/RadarChart.vue';
import RecordsSection from '@/components/insights/RecordsSection.vue';
import {
  derivePersona, formatHour, formatMinutes, formatMonthYear, formatNumber, formatPercent,
  wrappedSummaryText,
} from '@/lib/insights';

const route = useRoute();
const router = useRouter();
const currentYear = new Date().getFullYear();

function parseYear(value: unknown): number {
  const parsed = Number(value);
  return Number.isInteger(parsed) && parsed >= 1970 && parsed <= currentYear ? parsed : currentYear;
}

const year = ref(parseYear(route.query.year));
const data = ref<ListeningInsights | null>(null);
const loading = ref(true);
const error = ref('');
const copied = ref(false);
let requestId = 0;

watch(() => route.query.year, (value) => {
  const parsed = parseYear(value);
  if (parsed !== year.value) year.value = parsed;
});
watch(year, async (value) => {
  const id = ++requestId;
  loading.value = true;
  error.value = '';
  data.value = null;
  try {
    const result = await getInsights({
      range: 'year', year: value, month: 1,
      tzOffsetMinutes: -new Date().getTimezoneOffset(),
    });
    if (id === requestId) data.value = result;
  } catch (e) {
    if (id === requestId) error.value = e instanceof Error ? e.message : 'Could not load your wrapped';
  } finally {
    if (id === requestId) loading.value = false;
  }
}, { immediate: true });

function shiftYear(delta: number) {
  const next = year.value + delta;
  if (next < 1970 || next > currentYear) return;
  year.value = next;
  void router.replace({ query: { ...route.query, year: String(next) } });
}

const persona = computed(() => data.value ? derivePersona(data.value) : null);
const peakHour = computed(() => {
  if (!data.value) return 0;
  let best = 0;
  data.value.activity.hours.forEach((count, hour) => {
    if (count > (data.value!.activity.hours[best] ?? 0)) best = hour;
  });
  return best;
});
const monthlyPoints = computed(() => (data.value?.activity.monthly ?? []).map((b) => ({
  label: formatMonthYear(b.period),
  value: b.plays,
  minutes: b.minutes,
})));
const topKey = computed(() => {
  const keys = data.value?.audio.keys ?? [];
  return [...keys].sort((a, b) => b.count - a.count)[0] ?? null;
});
const hasAudio = computed(() => !!data.value && data.value.audio.available && data.value.audio.analyzedPlayedTracks > 0);

async function copySummary() {
  if (!data.value) return;
  try {
    await navigator.clipboard.writeText(wrappedSummaryText(data.value, year.value));
    copied.value = true;
    toast.success('Summary copied');
    setTimeout(() => { copied.value = false; }, 2000);
  } catch {
    toast.error('Could not copy summary');
  }
}
</script>

<template>
  <div class="mx-auto max-w-6xl space-y-5 px-4 pb-24 pt-6 sm:px-6 sm:pt-8">
    <header class="flex flex-wrap items-center justify-between gap-3">
      <RouterLink :to="{ name: 'insights' }" class="flex items-center gap-2 text-sm text-muted transition-colors hover:text-text">
        <ArrowLeft :size="16" :stroke-width="1.75" /> Back to insights
      </RouterLink>
      <div class="flex items-center gap-2">
        <div class="flex items-center rounded-control border border-border bg-surface">
          <button type="button" aria-label="Previous year" :disabled="year <= 1970" class="grid h-9 w-9 place-items-center rounded-l-control text-muted transition-colors hover:bg-surface-2 hover:text-text disabled:pointer-events-none disabled:opacity-25" @click="shiftYear(-1)">
            <ChevronLeft :size="16" />
          </button>
          <span class="flex h-9 min-w-20 items-center justify-center border-x border-border px-3 font-mono text-sm font-medium text-text">{{ year }}</span>
          <button type="button" aria-label="Next year" :disabled="year >= currentYear" class="grid h-9 w-9 place-items-center rounded-r-control text-muted transition-colors hover:bg-surface-2 hover:text-text disabled:pointer-events-none disabled:opacity-25" @click="shiftYear(1)">
            <ChevronRight :size="16" />
          </button>
        </div>
      </div>
    </header>

    <p v-if="error" role="alert" class="text-sm text-danger">{{ error }}</p>
    <div v-if="loading" role="status" class="flex items-center gap-3 py-16 text-muted"><Spinner /> Building your {{ year }} wrapped…</div>

    <template v-if="data && !loading">
      <EmptyState
        v-if="!data.hasHistory"
        :icon="Sparkles"
        :title="`No listening recorded in ${year}`"
        description="Play some music during the year and your wrapped will appear here."
      />

      <template v-else>
        <!-- hero -->
        <section class="relative overflow-hidden rounded-control border border-border bg-surface p-6 sm:p-10">
          <div class="pointer-events-none absolute inset-0 bg-[radial-gradient(circle_at_top_right,rgba(255,255,255,0.10),transparent_50%)]" />
          <div class="relative">
            <p class="label">Cosine wrapped</p>
            <p class="mt-3 font-mono text-6xl font-bold tracking-tighter text-text sm:text-8xl">{{ year }}</p>
            <h1 class="mt-4 font-display text-3xl font-bold tracking-tight text-text sm:text-5xl">{{ persona?.title }}</h1>
            <p class="mt-3 max-w-2xl text-sm leading-relaxed text-muted sm:text-base">{{ persona?.summary }}</p>
            <div class="mt-4 flex flex-wrap gap-2">
              <span v-for="tag in persona?.tags" :key="tag" class="rounded-full border border-border bg-bg/50 px-3 py-1 text-[11px] text-muted">{{ tag }}</span>
            </div>
            <div class="mt-7 grid grid-cols-2 gap-4 border-t border-border pt-6 sm:grid-cols-4">
              <div>
                <p class="label">Plays</p>
                <p class="mt-1 font-mono text-2xl font-semibold text-text sm:text-3xl">{{ formatNumber(data.summary.totalPlays) }}</p>
              </div>
              <div>
                <p class="label">Listening time</p>
                <p class="mt-1 font-mono text-2xl font-semibold text-text sm:text-3xl">{{ formatMinutes(data.summary.totalMinutes) }}</p>
              </div>
              <div>
                <p class="label">Artists</p>
                <p class="mt-1 font-mono text-2xl font-semibold text-text sm:text-3xl">{{ formatNumber(data.summary.uniqueArtists) }}</p>
              </div>
              <div>
                <p class="label">Tracks</p>
                <p class="mt-1 font-mono text-2xl font-semibold text-text sm:text-3xl">{{ formatNumber(data.summary.uniqueTracks) }}</p>
              </div>
            </div>
            <button
              type="button"
              class="mt-6 inline-flex items-center gap-2 rounded-control border border-border px-4 py-2 text-sm text-text transition-colors hover:bg-surface-2"
              @click="copySummary"
            >
              <Check v-if="copied" :size="15" />
              <Copy v-else :size="15" />
              {{ copied ? 'Copied' : 'Copy recap summary' }}
            </button>
          </div>
        </section>

        <!-- top artist + top tracks -->
        <div class="grid gap-4 lg:grid-cols-5">
          <section v-if="data.top.artists[0]" class="flex flex-col justify-between rounded-control border border-border bg-surface p-5 lg:col-span-2">
            <div>
              <p class="label">Artist of the year</p>
              <div class="mt-5 flex flex-col items-center text-center">
                <div class="h-40 w-40 overflow-hidden rounded-full shadow-2xl shadow-black/40">
                  <CoverArt :cover-art="data.top.artists[0].artworkId ?? data.top.artists[0].id" :alt="data.top.artists[0].name" :size="400" shape="circle" />
                </div>
                <RouterLink :to="{ name: 'artist', params: { id: data.top.artists[0].id } }" class="mt-4 font-display text-2xl font-bold tracking-tight text-text hover:underline">
                  {{ data.top.artists[0].name }}
                </RouterLink>
                <p class="mt-2 text-sm text-muted">
                  <span class="font-mono">{{ formatNumber(data.top.artists[0].playCount) }}</span> plays · {{ formatMinutes(data.top.artists[0].minutes) }}
                </p>
              </div>
            </div>
            <ol class="mt-6 space-y-2 border-t border-border pt-5">
              <li v-for="(artist, i) in data.top.artists.slice(1, 5)" :key="artist.id" class="flex items-center gap-3">
                <span class="w-4 font-mono text-[10px] text-faint">{{ i + 2 }}</span>
                <RouterLink :to="{ name: 'artist', params: { id: artist.id } }" class="min-w-0 flex-1 truncate text-sm text-muted hover:text-text hover:underline">{{ artist.name }}</RouterLink>
                <span class="font-mono text-[11px] text-faint">{{ formatNumber(artist.playCount) }}</span>
              </li>
            </ol>
          </section>

          <section class="rounded-control border border-border bg-surface p-5 lg:col-span-3">
            <p class="label">Top tracks of the year</p>
            <ol class="mt-4 space-y-2.5">
              <li v-for="(track, i) in data.top.tracks.slice(0, 5)" :key="track.id" class="flex items-center gap-3">
                <span class="w-6 shrink-0 font-mono text-sm text-faint">{{ String(i + 1).padStart(2, '0') }}</span>
                <div class="h-11 w-11 shrink-0 overflow-hidden rounded-control">
                  <CoverArt :cover-art="track.artworkId" :alt="track.name" :size="120" />
                </div>
                <div class="min-w-0 flex-1">
                  <p class="truncate text-sm font-medium text-text">{{ track.name }}</p>
                  <p class="truncate text-xs text-muted">{{ track.subtitle }}</p>
                </div>
                <div class="shrink-0 text-right">
                  <p class="text-xs text-text"><span class="font-mono">{{ formatNumber(track.playCount) }}</span> plays</p>
                  <p class="mt-0.5 text-[10px] text-faint">{{ formatMinutes(track.minutes) }}</p>
                </div>
              </li>
            </ol>
          </section>
        </div>

        <!-- monthly + heatmap -->
        <div class="grid gap-4 lg:grid-cols-5">
          <InsightCard class="lg:col-span-3" :title="`${year} month by month`">
            <ActivityTrendChart :points="monthlyPoints" :height="190" value-label="plays" />
          </InsightCard>
          <section class="rounded-control border border-border bg-surface p-5 lg:col-span-2">
            <p class="label">By the numbers</p>
            <dl class="mt-4 grid grid-cols-2 gap-x-4 gap-y-5">
              <div>
                <dt class="text-[11px] text-muted">Active days</dt>
                <dd class="mt-1 font-mono text-xl font-semibold text-text">{{ formatNumber(data.summary.activeDays) }}</dd>
              </div>
              <div>
                <dt class="text-[11px] text-muted">Longest streak</dt>
                <dd class="mt-1 text-xl font-semibold text-text"><span class="font-mono">{{ data.summary.longestStreakDays }}</span> d</dd>
              </div>
              <div>
                <dt class="text-[11px] text-muted">Peak hour</dt>
                <dd class="mt-1 font-mono text-xl font-semibold text-text">{{ formatHour(peakHour) }}</dd>
              </div>
              <div>
                <dt class="text-[11px] text-muted">After dark</dt>
                <dd class="mt-1 font-mono text-xl font-semibold text-text">{{ formatPercent(data.summary.nightShare * 100) }}</dd>
              </div>
              <div>
                <dt class="text-[11px] text-muted">Unique albums</dt>
                <dd class="mt-1 font-mono text-xl font-semibold text-text">{{ formatNumber(data.summary.uniqueAlbums) }}</dd>
              </div>
              <div>
                <dt class="text-[11px] text-muted">Genres tagged</dt>
                <dd class="mt-1 font-mono text-xl font-semibold text-text">{{ formatNumber(data.summary.uniqueGenres) }}</dd>
              </div>
            </dl>
          </section>
        </div>

        <!-- albums + genres -->
        <div class="grid gap-4 lg:grid-cols-2">
          <section class="rounded-control border border-border bg-surface p-5">
            <p class="label">Top albums</p>
            <div v-if="data.top.albums.length" class="mt-4 grid grid-cols-3 gap-3">
              <RouterLink
                v-for="(album, i) in data.top.albums.slice(0, 3)"
                :key="album.id"
                :to="{ name: 'album', params: { id: album.id } }"
                class="group min-w-0"
              >
                <div class="overflow-hidden rounded-control">
                  <CoverArt :cover-art="album.artworkId" :alt="album.name" :size="240" />
                </div>
                <p class="mt-2 truncate text-sm font-medium text-text group-hover:underline">{{ album.name }}</p>
                <p class="truncate text-xs text-muted">{{ album.subtitle }}</p>
                <p class="mt-1 text-[10px] text-faint">#{{ i + 1 }} · {{ formatNumber(album.playCount) }} plays</p>
              </RouterLink>
            </div>
            <p v-else class="mt-3 text-sm text-muted">No albums played.</p>
          </section>

          <section class="rounded-control border border-border bg-surface p-5">
            <p class="label">Top genres</p>
            <div v-if="data.genres.top.length" class="mt-4 space-y-3">
              <div v-for="genre in data.genres.top.slice(0, 6)" :key="genre.id">
                <div class="mb-1 flex justify-between gap-3 text-sm">
                  <span class="text-text">{{ genre.name }}</span>
                  <span class="text-xs text-muted"><span class="font-mono">{{ formatNumber(genre.playCount) }}</span> plays · {{ Math.round(genre.share * 100) }}%</span>
                </div>
                <div class="h-1.5 overflow-hidden rounded-full bg-surface-2">
                  <div class="h-full rounded-full bg-text/80" :style="{ width: `${genre.share * 100}%` }" />
                </div>
              </div>
            </div>
            <p v-else class="mt-3 text-sm text-muted">No genre tags found.</p>
          </section>
        </div>

        <!-- sound of the year -->
        <section v-if="hasAudio" class="rounded-control border border-border bg-surface p-5">
          <p class="label">Sound of your year</p>
          <div class="mt-4 grid items-center gap-6 lg:grid-cols-4">
            <div class="space-y-5 lg:col-span-2">
              <div class="grid grid-cols-2 gap-4">
                <div>
                  <p class="text-[11px] text-muted">Average tempo</p>
                  <p class="mt-1 font-mono text-2xl font-semibold text-text">{{ data.audio.averageBpm != null ? `${Math.round(data.audio.averageBpm)}BPM` : '—' }}</p>
                </div>
                <div>
                  <p class="text-[11px] text-muted">Average loudness</p>
                  <p class="mt-1 font-mono text-2xl font-semibold text-text">{{ data.audio.averageLoudnessDb != null ? `${data.audio.averageLoudnessDb.toFixed(1)}dB` : '—' }}</p>
                </div>
                <div>
                  <p class="text-[11px] text-muted">Most common key</p>
                  <p class="mt-1 text-2xl font-semibold text-text">{{ topKey?.count ? topKey.name : '—' }}</p>
                </div>
                <div>
                  <p class="text-[11px] text-muted">Analysed tracks</p>
                  <p class="mt-1 font-mono text-2xl font-semibold text-text">{{ data.audio.analyzedPlayedTracks }} / {{ data.audio.playedTracks }}</p>
                </div>
              </div>
            </div>
            <div class="lg:col-span-2">
              <RadarChart :axes="data.audio.fingerprint" />
            </div>
          </div>
        </section>

        <RecordsSection :records="data.records" wrapped />

        <div class="flex justify-center pt-4">
          <button type="button" class="inline-flex items-center gap-2 rounded-control border border-border px-4 py-2 text-sm text-muted transition-colors hover:bg-surface-2 hover:text-text" @click="copySummary">
            <Check v-if="copied" :size="15" />
            <Copy v-else :size="15" />
            {{ copied ? 'Summary copied' : `Copy ${year} recap summary` }}
          </button>
        </div>
      </template>
    </template>
  </div>
</template>
