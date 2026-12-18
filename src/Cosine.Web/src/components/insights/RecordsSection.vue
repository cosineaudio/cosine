<script setup lang="ts">
import { computed } from 'vue';
import {
  CalendarDays, ClockArrowUp, Flag, Hourglass, Mic2, PlayCircle,
  Repeat, Shuffle, Sparkles, Timer,
} from 'lucide-vue-next';
import type { InsightsRecords } from '@/api/insights';
import { formatDate, formatDurationMs, formatLongDate, formatMinutes, formatMonthDay, formatNumber, formatTimeOfDay } from '@/lib/insights';

const props = defineProps<{
  records: InsightsRecords;
  wrapped?: boolean;
}>();

interface RecordCard {
  key: string;
  label: string;
  value: string;
  detail: string;
  icon: typeof Timer;
}

const cards = computed<RecordCard[]>(() => {
  const r = props.records;
  const list: RecordCard[] = [];
  const dateLabel = (value: string) => props.wrapped ? formatMonthDay(value) : formatDate(value);
  const longDateLabel = (value: string) => props.wrapped ? formatMonthDay(value) : formatLongDate(value);
  if (r.longestTrack) {
    list.push({
      key: 'longest',
      label: props.wrapped ? 'Longest track' : 'Longest track played',
      value: r.longestTrack.name,
      detail: `${r.longestTrack.subtitle ?? 'Unknown artist'} · ${formatDurationMs(r.longestTrack.durationMs)}`,
      icon: Timer,
    });
  }
  if (r.shortestTrack && r.shortestTrack.trackId !== r.longestTrack?.trackId) {
    list.push({
      key: 'shortest',
      label: props.wrapped ? 'Shortest track' : 'Shortest track played',
      value: r.shortestTrack.name,
      detail: `${r.shortestTrack.subtitle ?? 'Unknown artist'} · ${formatDurationMs(r.shortestTrack.durationMs)}`,
      icon: Hourglass,
    });
  }
  if (r.consecutiveTrack) {
    list.push({
      key: 'consecutive-track',
      label: 'Same track in a row',
      value: `${r.consecutiveTrack.count}× in a row`,
      detail: `${r.consecutiveTrack.name} · ${dateLabel(r.consecutiveTrack.date)}`,
      icon: Repeat,
    });
  }
  if (r.consecutiveArtist) {
    list.push({
      key: 'consecutive-artist',
      label: 'Artist marathon',
      value: `${r.consecutiveArtist.count} plays in a row`,
      detail: `${r.consecutiveArtist.name} · ${dateLabel(r.consecutiveArtist.date)}`,
      icon: Mic2,
    });
  }
  if (r.mostPlayedTrackInADay) {
    list.push({
      key: 'track-day',
      label: 'Track on repeat',
      value: `${r.mostPlayedTrackInADay.count}× in one day`,
      detail: `${r.mostPlayedTrackInADay.name} · ${dateLabel(r.mostPlayedTrackInADay.date)}`,
      icon: PlayCircle,
    });
  }
  if (r.busiestDay) {
    list.push({
      key: 'busiest-day',
      label: 'Busiest day',
      value: `${formatNumber(r.busiestDay.plays)} plays`,
      detail: `${formatMinutes(r.busiestDay.minutes)} · ${longDateLabel(r.busiestDay.date)}`,
      icon: CalendarDays,
    });
  }
  if (r.mostDiverseDay) {
    list.push({
      key: 'diverse-day',
      label: 'Most diverse day',
      value: `${formatNumber(r.mostDiverseDay.uniqueArtists)} artists`,
      detail: `${r.mostDiverseDay.plays} plays · ${longDateLabel(r.mostDiverseDay.date)}`,
      icon: Shuffle,
    });
  }
  if (r.topArtistDay) {
    list.push({
      key: 'artist-day',
      label: 'Artist takeover',
      value: `${formatNumber(r.topArtistDay.plays)} plays`,
      detail: `${r.topArtistDay.artist} · ${dateLabel(r.topArtistDay.date)}`,
      icon: Sparkles,
    });
  }
  if (r.firstPlay) {
    list.push({
      key: 'first-play',
      label: props.wrapped ? 'First play' : 'First play in period',
      value: r.firstPlay.name,
      detail: `${formatTimeOfDay(r.firstPlay.playedAt)} · ${dateLabel(r.firstPlay.playedAt)}`,
      icon: ClockArrowUp,
    });
  }
  if (r.lastPlay) {
    list.push({
      key: 'last-play',
      label: props.wrapped ? 'Last play' : 'Last play in period',
      value: r.lastPlay.name,
      detail: `${formatTimeOfDay(r.lastPlay.playedAt)} · ${dateLabel(r.lastPlay.playedAt)}`,
      icon: Flag,
    });
  }
  return list;
});
</script>

<template>
  <div v-if="cards.length">
    <div class="mb-3 flex items-center gap-2">
      <h2 class="font-display text-lg font-semibold tracking-tight text-text">Records & fun facts</h2>
    </div>
    <div class="grid gap-3 sm:grid-cols-2 lg:grid-cols-5">
      <div v-for="card in cards" :key="card.key" class="rounded-control border border-border bg-surface p-4">
        <div class="flex items-center justify-between gap-2">
          <p class="label">{{ card.label }}</p>
          <component :is="card.icon" :size="14" :stroke-width="1.75" class="shrink-0 text-faint" />
        </div>
        <p class="mt-2 truncate font-display text-base font-semibold text-text" :title="card.value">{{ card.value }}</p>
        <p class="mt-1 line-clamp-2 text-xs leading-relaxed text-muted">{{ card.detail }}</p>
      </div>
    </div>
  </div>
</template>
