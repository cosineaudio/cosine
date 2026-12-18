<script setup lang="ts">
import { computed } from 'vue';
import { Heart } from 'lucide-vue-next';
import type { InsightsExploration } from '@/api/insights';
import CoverArt from '@/components/CoverArt.vue';
import InsightCard from '@/components/insights/InsightCard.vue';
import { formatDate, formatMinutes, formatMonth, formatNumber } from '@/lib/insights';

const props = defineProps<{
  exploration: InsightsExploration;
}>();

const maxNew = computed(() => Math.max(1, ...props.exploration.timeline.map((m) => m.newTracks)));
const timeline = computed(() => props.exploration.timeline);
const unheard = computed(() => Math.max(0, props.exploration.libraryTracks - props.exploration.exploredTracks));

function timelineBarHeight(count: number): string {
  return `${Math.max(2, (count / maxNew.value) * 100)}%`;
}
function lastPlayedLabel(entry: { lastPlayedAt?: string | null; daysSinceLastPlay?: number | null }): string {
  if (!entry.lastPlayedAt) return 'Never played';
  if (entry.daysSinceLastPlay != null) return `Last played ${formatNumber(entry.daysSinceLastPlay)} days ago`;
  return `Last played ${formatDate(entry.lastPlayedAt)}`;
}
</script>

<template>
  <div class="space-y-4">
    <InsightCard title="Explore your library">
      <div class="flex flex-wrap items-end justify-between gap-3">
        <p class="font-mono text-3xl font-semibold tracking-tight text-text sm:text-4xl">{{ exploration.exploredPercent }}<span class="text-lg text-muted">%</span></p>
        <p class="text-sm text-muted">
          <span class="font-medium text-text">{{ formatNumber(exploration.exploredTracks) }}</span> of
          {{ formatNumber(exploration.libraryTracks) }} tracks heard
        </p>
      </div>
      <div class="mt-3 h-2 overflow-hidden rounded-full bg-surface-2" role="progressbar" aria-label="Library exploration" :aria-valuenow="Math.round(exploration.exploredPercent)" aria-valuemin="0" aria-valuemax="100">
        <div class="h-full rounded-full bg-accent transition-[width] duration-500" :style="{ width: `${Math.min(100, exploration.exploredPercent)}%` }" />
      </div>

      <div class="mt-5 grid grid-cols-2 gap-3 sm:grid-cols-4">
        <div class="rounded-control border border-border bg-bg/40 p-3">
          <p class="label">New tracks</p>
          <p class="mt-1.5 font-mono text-xl font-semibold text-text">+{{ formatNumber(exploration.newTracksInPeriod) }}</p>
        </div>
        <div class="rounded-control border border-border bg-bg/40 p-3">
          <p class="label">New artists</p>
          <p class="mt-1.5 font-mono text-xl font-semibold text-text">+{{ formatNumber(exploration.newArtistsInPeriod) }}</p>
        </div>
        <div class="rounded-control border border-border bg-bg/40 p-3">
          <p class="label">Unheard</p>
          <p class="mt-1.5 font-mono text-xl font-semibold text-text">{{ formatNumber(unheard) }}</p>
        </div>
        <div class="rounded-control border border-border bg-bg/40 p-3">
          <p class="label">Rediscovered</p>
          <p class="mt-1.5 font-mono text-xl font-semibold text-text">{{ formatNumber(exploration.rediscovered.length) }}</p>
        </div>
      </div>

      <div v-if="timeline.length" class="mt-6">
        <p class="label mb-2">New tracks discovered</p>
        <div class="flex h-24 items-end gap-1" role="img" aria-label="New tracks discovered per month">
          <div
            v-for="month in timeline"
            :key="month.period"
            class="group flex h-full min-w-0 flex-1 items-end"
            :title="`${month.period}: ${month.newTracks} new tracks · ${month.totalExplored} total explored`"
          >
            <div
              class="w-full rounded-t-[2px] bg-text transition-opacity"
              :class="month.newTracks ? 'opacity-75 hover:opacity-100' : 'opacity-15'"
              :style="{ height: timelineBarHeight(month.newTracks) }"
            />
          </div>
        </div>
        <div class="mt-1.5 flex justify-between text-[11px] text-muted">
          <span>{{ formatMonth(timeline[0]!.period) }} {{ timeline[0]!.period.slice(0, 4) }}</span>
          <span v-if="timeline.length > 2">{{ formatMonth(timeline[Math.floor(timeline.length / 2)]!.period) }} {{ timeline[Math.floor(timeline.length / 2)]!.period.slice(0, 4) }}</span>
          <span>{{ formatMonth(timeline[timeline.length - 1]!.period) }} {{ timeline[timeline.length - 1]!.period.slice(0, 4) }}</span>
        </div>
      </div>
    </InsightCard>

    <div class="grid gap-4 lg:grid-cols-3">
      <InsightCard title="Rediscovered">
        <p v-if="!exploration.rediscovered.length" class="text-sm text-muted">None this period.</p>
        <ul v-else class="space-y-2">
          <li v-for="entry in exploration.rediscovered.slice(0, 5)" :key="entry.id" class="flex items-center gap-3">
            <div class="h-9 w-9 shrink-0 overflow-hidden rounded-control">
              <CoverArt :cover-art="entry.artworkId" :alt="entry.name" :size="80" />
            </div>
            <div class="min-w-0 flex-1">
              <p class="truncate text-sm font-medium text-text">{{ entry.name }}</p>
              <p class="truncate text-xs text-muted">{{ entry.subtitle }}</p>
            </div>
            <p class="shrink-0 text-right text-xs text-muted">
              <span class="font-mono">{{ formatNumber(entry.gapDays) }}</span> d gap<br><span class="font-mono">{{ entry.playCount }}</span> {{ entry.playCount === 1 ? 'play' : 'plays' }}
            </p>
          </li>
        </ul>
      </InsightCard>

      <InsightCard title="Forgotten favourites">
        <p v-if="!exploration.forgottenFavorites.length" class="text-sm text-muted">None forgotten.</p>
        <ul v-else class="space-y-2">
          <li v-for="entry in exploration.forgottenFavorites.slice(0, 5)" :key="entry.id" class="flex items-center gap-3">
            <div class="h-9 w-9 shrink-0 overflow-hidden rounded-control">
              <CoverArt :cover-art="entry.artworkId" :alt="entry.name" :size="80" />
            </div>
            <div class="min-w-0 flex-1">
              <RouterLink v-if="entry.artworkId" :to="{ name: 'album', params: { id: entry.artworkId } }" class="block truncate text-sm font-medium text-text hover:underline">
                {{ entry.name }}
              </RouterLink>
              <p v-else class="truncate text-sm font-medium text-text">{{ entry.name }}</p>
              <p class="truncate text-xs text-muted">{{ entry.subtitle }} · {{ lastPlayedLabel(entry) }}</p>
            </div>
            <span v-if="entry.rating" class="shrink-0 font-mono text-xs text-muted">{{ entry.rating }}★</span>
            <Heart v-else-if="entry.starred" :size="12" fill="currentColor" class="shrink-0 text-muted" aria-label="Starred" />
          </li>
        </ul>
      </InsightCard>

      <InsightCard title="Comfort listening">
        <p v-if="!exploration.comfortTracks.length" class="text-sm text-muted">No rated favourites yet.</p>
        <ul v-else class="space-y-2">
          <li v-for="(entry, i) in exploration.comfortTracks.slice(0, 5)" :key="entry.id" class="flex items-center gap-3">
            <span class="w-4 shrink-0 font-mono text-xs text-muted">{{ i + 1 }}</span>
            <div class="h-9 w-9 shrink-0 overflow-hidden rounded-control">
              <CoverArt :cover-art="entry.artworkId" :alt="entry.name" :size="80" />
            </div>
            <div class="min-w-0 flex-1">
              <p class="truncate text-sm font-medium text-text">{{ entry.name }}</p>
              <p class="truncate text-xs text-muted">{{ entry.subtitle }}</p>
            </div>
            <p class="shrink-0 text-right text-xs text-muted">
              <span class="font-mono">{{ formatNumber(entry.playCount) }}</span> plays<br><span class="text-faint">{{ formatMinutes(entry.minutes) }}</span>
            </p>
          </li>
        </ul>
      </InsightCard>
    </div>

    <InsightCard v-if="exploration.yearCoverage.length" title="Coverage by release year">
      <div class="mb-2 flex justify-end text-xs text-muted">heard / tracks</div>
      <div class="max-h-72 overflow-y-auto pr-1">
        <div class="grid gap-x-8 gap-y-2.5 sm:grid-cols-2">
          <div v-for="year in exploration.yearCoverage" :key="year.year" class="flex items-center gap-3">
            <span class="w-10 shrink-0 font-mono text-xs text-muted">{{ year.year }}</span>
            <div class="h-1.5 min-w-0 flex-1 overflow-hidden rounded-full bg-surface-2">
              <div class="h-full rounded-full bg-text/80" :style="{ width: `${(year.heard / Math.max(1, year.total)) * 100}%` }" />
            </div>
            <span class="w-14 shrink-0 text-right font-mono text-xs text-muted">{{ year.heard }}/{{ year.total }}</span>
          </div>
        </div>
      </div>
    </InsightCard>
  </div>
</template>
