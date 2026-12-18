<script setup lang="ts">
import { computed } from 'vue';
import { Play, TrendingDown, TrendingUp } from 'lucide-vue-next';
import type { InsightsTopEntry } from '@/api/insights';
import CoverArt from '@/components/CoverArt.vue';
import { formatMinutes, formatNumber } from '@/lib/insights';

const props = withDefaults(defineProps<{
  title: string;
  subtitle?: string;
  kind: 'track' | 'artist' | 'album';
  entries: InsightsTopEntry[];
  emptyText?: string;
}>(), {
  emptyText: 'Nothing played in this range.',
});

const emit = defineEmits<{ play: [id: string] }>();

const maxPlays = computed(() => Math.max(1, ...props.entries.map((e) => e.playCount)));

function targetFor(entry: InsightsTopEntry) {
  if (props.kind === 'artist') return { name: 'artist', params: { id: entry.id } };
  if (props.kind === 'album') return { name: 'album', params: { id: entry.id } };
  return null;
}
</script>

<template>
  <section class="rounded-control border border-border bg-surface p-4 sm:p-5">
    <header class="mb-4">
      <h2 class="font-display text-base font-semibold tracking-tight text-text sm:text-lg">{{ title }}</h2>
      <p v-if="subtitle" class="mt-1 text-xs text-muted">{{ subtitle }}</p>
    </header>
    <p v-if="!entries.length" class="text-sm text-muted">{{ emptyText }}</p>
    <ol v-else class="space-y-1">
      <li v-for="(entry, i) in entries" :key="entry.id">
        <component
          :is="kind === 'track' ? 'button' : 'RouterLink'"
          :type="kind === 'track' ? 'button' : undefined"
          :to="kind === 'track' ? undefined : targetFor(entry)"
          class="group relative flex w-full items-center gap-3 overflow-hidden rounded-control px-2 py-2 text-left transition-colors hover:bg-surface-2"
          :class="kind === 'track' ? 'cursor-pointer' : ''"
          :aria-label="kind === 'track' ? `Play ${entry.name}` : undefined"
          @click="kind === 'track' && emit('play', entry.id)"
        >
          <div
            class="absolute inset-y-0 left-0 -z-0 bg-white/[0.045] transition-[width]"
            :style="{ width: `${(entry.playCount / maxPlays) * 100}%` }"
          />
          <span class="relative w-5 shrink-0 font-mono text-xs text-muted">{{ String(i + 1).padStart(2, '0') }}</span>
          <div class="relative h-9 w-9 shrink-0 overflow-hidden rounded-control">
            <CoverArt :cover-art="entry.artworkId" :alt="entry.name" :size="80" :shape="kind === 'artist' ? 'circle' : 'square'" />
            <span v-if="kind === 'track'" class="absolute inset-0 grid place-items-center bg-black/55 opacity-0 transition-opacity group-hover:opacity-100">
              <Play :size="14" fill="currentColor" />
            </span>
          </div>
          <div class="relative min-w-0 flex-1">
            <p class="truncate text-sm font-medium text-text">{{ entry.name }}</p>
            <p v-if="entry.subtitle" class="truncate text-xs text-muted">{{ entry.subtitle }}</p>
          </div>
          <div class="relative flex shrink-0 items-center gap-2 text-right">
            <div>
              <p class="text-xs tabular-nums text-text"><span class="font-mono">{{ formatNumber(entry.playCount) }}</span> <span class="text-faint">{{ entry.playCount === 1 ? 'play' : 'plays' }}</span></p>
              <p class="mt-0.5 text-[11px] text-muted">{{ formatMinutes(entry.minutes) }}</p>
            </div>
            <component
              :is="entry.rankChange > 0 ? TrendingUp : TrendingDown"
              v-if="entry.rankChange != null && entry.rankChange !== 0"
              :size="13"
              :class="entry.rankChange > 0 ? 'text-text/80' : 'text-faint'"
              :aria-label="`${Math.abs(entry.rankChange)} places ${entry.rankChange > 0 ? 'up' : 'down'}`"
            />
            <span v-else-if="entry.rankChange === 0" class="w-3 text-center text-[10px] text-faint" aria-label="Same rank">–</span>
          </div>
        </component>
      </li>
    </ol>
  </section>
</template>
