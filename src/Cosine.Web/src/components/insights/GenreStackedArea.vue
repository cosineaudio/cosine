<script setup lang="ts">
import { computed, ref } from 'vue';
import type { InsightsGenreMonth } from '@/api/insights';
import { formatMonth, formatMonthYear } from '@/lib/insights';

const props = defineProps<{
  timeline: InsightsGenreMonth[];
}>();

const width = 800;
const height = 200;
const pad = { top: 10, right: 10, bottom: 4, left: 10 };
const hoverIndex = ref<number | null>(null);

const seriesNames = computed(() => {
  const totals = new Map<string, number>();
  for (const month of props.timeline) {
    for (const entry of month.genres) {
      totals.set(entry.name, (totals.get(entry.name) ?? 0) + entry.count);
    }
  }
  const names = [...totals.entries()].sort((a, b) => {
    if (a[0] === 'Other') return 1;
    if (b[0] === 'Other') return -1;
    return b[1] - a[1];
  }).map(([name]) => name);
  return names.slice(0, 7);
});

const shades = ['#f5f5f3', '#c7c7c2', '#9d9d97', '#74746f', '#555551', '#3a3a37', '#262626'];

const matrix = computed(() => {
  const names = seriesNames.value;
  return props.timeline.map((month) => {
    const map = new Map(month.genres.map((g) => [g.name, g.count]));
    return names.map((name) => map.get(name) ?? 0);
  });
});

const monthTotals = computed(() => matrix.value.map((row) => row.reduce((s, v) => s + v, 0)));
const maxTotal = computed(() => Math.max(1, ...monthTotals.value));

function xFor(index: number): number {
  const n = props.timeline.length;
  if (n <= 1) return pad.left + (width - pad.left - pad.right) / 2;
  return pad.left + (index / (n - 1)) * (width - pad.left - pad.right);
}
function yFor(total: number): number {
  const usable = height - pad.top - pad.bottom;
  return pad.top + usable - (total / maxTotal.value) * usable;
}

const seriesPaths = computed(() => {
  const n = props.timeline.length;
  if (n < 2) return [];
  return seriesNames.value.map((name, seriesIndex) => {
    const topPoints: [number, number][] = [];
    const bottomPoints: [number, number][] = [];
    let cumulative: number[] = new Array(n).fill(0);
    for (let i = 0; i < n; i++) {
      for (let s = 0; s <= seriesIndex; s++) cumulative[i]! += matrix.value[i]![s] ?? 0;
      topPoints.push([xFor(i), yFor(cumulative[i]!)]);
      if (seriesIndex === 0) {
        bottomPoints.push([xFor(i), yFor(0)]);
      } else {
        let prevCum = 0;
        for (let s = 0; s < seriesIndex; s++) prevCum += matrix.value[i]![s] ?? 0;
        bottomPoints.push([xFor(i), yFor(prevCum)]);
      }
    }
    const line = topPoints.map(([x, y], i) => `${i === 0 ? 'M' : 'L'}${x.toFixed(1)},${y.toFixed(1)}`).join(' ');
    const back = bottomPoints.reverse().map(([x, y]) => `L${x.toFixed(1)},${y.toFixed(1)}`).join(' ');
    return {
      name,
      d: `${line} ${back} Z`,
      fill: shades[Math.min(seriesIndex, shades.length - 1)]!,
    };
  });
});

function onMove(event: MouseEvent) {
  const rect = (event.currentTarget as HTMLElement).getBoundingClientRect();
  if (!rect.width || props.timeline.length <= 1) return;
  const ratio = Math.min(1, Math.max(0, (event.clientX - rect.left) / rect.width));
  hoverIndex.value = Math.round(ratio * (props.timeline.length - 1));
}

const hovered = computed(() => {
  if (hoverIndex.value == null) return null;
  const month = props.timeline[hoverIndex.value];
  if (!month) return null;
  return {
    month,
    rows: seriesNames.value
      .map((name, i) => ({ name, count: matrix.value[hoverIndex.value!]![i] ?? 0 }))
      .filter((row) => row.count > 0),
    x: xFor(hoverIndex.value),
  };
});
</script>

<template>
  <div v-if="timeline.length > 1" class="relative flex h-full flex-1 flex-col">
    <div
      class="relative min-h-[200px] w-full flex-1"
      @mousemove="onMove"
      @mouseleave="hoverIndex = null"
    >
      <svg
        :viewBox="`0 0 ${width} ${height}`"
        preserveAspectRatio="none"
        class="absolute inset-0 h-full w-full"
        role="img"
        aria-label="Genre composition over time"
      >
        <path
          v-for="series in seriesPaths"
          :key="series.name"
          :d="series.d"
          :fill="series.fill"
          fill-opacity="0.88"
          stroke="var(--color-bg)"
          stroke-width="0.6"
          vector-effect="non-scaling-stroke"
        />
        <line
          v-if="hovered"
          :x1="hovered.x"
          :x2="hovered.x"
          :y1="pad.top"
          :y2="height - pad.bottom"
          stroke="var(--color-text)"
          stroke-width="1"
          stroke-dasharray="3 3"
          vector-effect="non-scaling-stroke"
        />
      </svg>
    </div>
    <div class="relative mt-1.5 h-4 text-[11px] text-muted">
      <template v-for="(month, i) in timeline" :key="month.period">
        <span
          v-if="i === 0 || i === timeline.length - 1 || (timeline.length <= 12 && i % 2 === 0)"
          class="absolute whitespace-nowrap"
          :style="{
            left: `${(xFor(i) / width) * 100}%`,
            transform: i === 0 ? 'translateX(0)' : i === timeline.length - 1 ? 'translateX(-100%)' : 'translateX(-50%)',
          }"
        >
          {{ formatMonth(month.period) }} {{ i === 0 || i === timeline.length - 1 ? month.period.slice(0, 4) : '' }}
        </span>
      </template>
    </div>
    <div class="mt-2 flex flex-wrap gap-x-4 gap-y-1.5 text-xs text-muted">
      <span v-for="(name, i) in seriesNames" :key="name" class="flex items-center gap-1.5">
        <span class="h-2.5 w-2.5 rounded-[2px]" :style="{ backgroundColor: shades[Math.min(i, shades.length - 1)] }" />
        {{ name }}
      </span>
    </div>
    <div
      v-if="hovered"
      class="pointer-events-none absolute top-2 z-10 min-w-44 max-w-64 rounded-control border border-border bg-bg/95 px-3 py-2.5 text-xs shadow-lg shadow-black/40"
      :style="{ left: `${(hovered.x / width) * 100}%`, transform: hovered.x > width * 0.7 ? 'translateX(-105%)' : 'translateX(10px)' }"
    >
      <p class="whitespace-nowrap text-xs text-muted">{{ formatMonthYear(hovered.month.period) }}</p>
      <div v-for="row in hovered.rows" :key="row.name" class="mt-1 flex items-center justify-between gap-4">
        <span class="min-w-0 truncate text-muted">{{ row.name }}</span>
        <span class="shrink-0 whitespace-nowrap text-text"><span class="font-mono">{{ row.count }}</span> plays</span>
      </div>
    </div>
  </div>
  <p v-else class="text-sm text-muted">Pick a year or all-time range to see how genre mix changes over time.</p>
</template>
