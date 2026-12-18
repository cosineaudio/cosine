<script setup lang="ts">
import { computed } from 'vue';
import type { InsightsHistogramBin } from '@/api/insights';
import { formatNumber } from '@/lib/insights';

const props = withDefaults(defineProps<{
  bins: InsightsHistogramBin[];
  /** Unit for the counted value (e.g. plays). */
  unit?: string;
  /** Unit for the bin labels (e.g. BPM, dB), shown as a legend and in the header. */
  valueUnit?: string;
}>(), {
  unit: 'plays',
  valueUnit: '',
});

const max = computed(() => Math.max(1, ...props.bins.map((bin) => bin.count)));
const total = computed(() => props.bins.reduce((sum, bin) => sum + bin.count, 0));
const topBin = computed(() => [...props.bins].sort((a, b) => b.count - a.count)[0] ?? null);

function barHeight(count: number): string {
  return `${Math.max(1.5, (count / max.value) * 100)}%`;
}

function withUnit(label: string, unit: string): string {
  if (!unit) return label;
  if (label.includes(' to ')) {
    const [from, to] = label.split(' to ');
    return `${from}${unit} to ${to}${unit}`;
  }
  return `${label}${unit}`;
}
</script>

<template>
  <div v-if="bins.some((bin) => bin.count > 0)" class="flex h-full min-h-[280px] flex-1 flex-col">
    <div class="mb-4 flex items-baseline justify-between gap-4">
      <p class="label">Most common</p>
      <p class="truncate text-base font-semibold text-text">{{ topBin?.count ? withUnit(topBin.label, valueUnit) : '—' }}</p>
    </div>
    <div class="flex min-h-48 flex-1 items-stretch gap-2" role="img" aria-label="Distribution histogram">
      <div v-for="bin in bins" :key="bin.label" class="flex min-w-0 flex-1 flex-col">
        <div class="relative min-h-0 flex-1">
          <div
            class="absolute inset-x-0 bottom-0 mx-auto w-full max-w-12 rounded-t-[2px] bg-text transition-opacity hover:opacity-80"
            :style="{ height: barHeight(bin.count), opacity: bin.count ? 0.78 : 0.1 }"
            :title="`${withUnit(bin.label, valueUnit)}: ${bin.count} ${unit}`"
            :aria-label="`${withUnit(bin.label, valueUnit)}: ${bin.count} ${unit}`"
          />
        </div>
        <span class="mt-2.5 h-4 truncate text-center text-xs text-muted" :title="bin.label">{{ bin.label }}</span>
      </div>
    </div>
    <div class="mt-4 flex items-center justify-between border-t border-border pt-3 text-xs text-muted">
      <span>{{ valueUnit }}</span>
      <span><span class="font-mono">{{ formatNumber(total) }}</span> {{ unit }}</span>
    </div>
  </div>
  <p v-else class="text-sm text-muted">No distribution data in this range.</p>
</template>
