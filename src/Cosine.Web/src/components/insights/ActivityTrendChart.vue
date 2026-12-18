<script setup lang="ts">
import { computed, ref } from 'vue';
import { formatMinutes, formatNumber } from '@/lib/insights';

export interface TrendPoint {
  label: string;
  value: number;
  minutes?: number;
}

const props = withDefaults(defineProps<{
  points: TrendPoint[];
  previous?: { label: string; value: number }[];
  height?: number;
  valueLabel?: string;
  /** Join the unit directly to the number (BPM, dB). Counting/time labels keep a space. */
  attachUnit?: boolean;
}>(), {
  height: 190,
  valueLabel: 'plays',
  attachUnit: false,
});

const width = 800;
const pad = { top: 14, right: 10, bottom: 24, left: 34 };
const hoverIndex = ref<number | null>(null);

const domain = computed(() => {
  const values = [
    ...props.points.map((p) => p.value),
    ...(props.previous ?? []).map((p) => p.value),
  ];
  if (!values.length) return { min: 0, max: 1 };
  const min = Math.min(...values);
  const max = Math.max(...values);
  // Counts sit on a zero baseline; measured units (BPM, dB) use a padded data range
  // so negative loudness values stay inside the plot.
  if (props.valueLabel === 'plays') return { min: 0, max: Math.max(1, max) };
  const span = max - min || 1;
  return { min: min - span * 0.12, max: max + span * 0.12 };
});

function xFor(index: number, count: number): number {
  if (count <= 1) return pad.left + (width - pad.left - pad.right) / 2;
  return pad.left + (index / (count - 1)) * (width - pad.left - pad.right);
}
function yFor(value: number): number {
  const usable = props.height - pad.top - pad.bottom;
  const { min, max } = domain.value;
  return pad.top + usable - ((value - min) / Math.max(1e-6, max - min)) * usable;
}

const primaryPath = computed(() => props.points
  .map((p, i) => `${i === 0 ? 'M' : 'L'}${xFor(i, props.points.length).toFixed(1)},${yFor(p.value).toFixed(1)}`)
  .join(' '));
const areaPath = computed(() => {
  if (!props.points.length) return '';
  const first = xFor(0, props.points.length);
  const last = xFor(props.points.length - 1, props.points.length);
  const baseline = props.height - pad.bottom;
  return `${primaryPath.value} L${last.toFixed(1)},${baseline} L${first.toFixed(1)},${baseline} Z`;
});
const previousPath = computed(() => {
  const prev = props.previous ?? [];
  if (!prev.length) return '';
  return prev
    .map((p, i) => `${i === 0 ? 'M' : 'L'}${xFor(i, prev.length).toFixed(1)},${yFor(p.value).toFixed(1)}`)
    .join(' ');
});

function formatTick(value: number): string {
  if (props.valueLabel === 'plays') return Math.round(value).toLocaleString();
  if (props.valueLabel === 'dB') return value.toFixed(1);
  return Math.round(value).toLocaleString();
}
function formatTooltipValue(value: number): string {
  return props.valueLabel === 'dB' ? value.toFixed(1) : formatNumber(value);
}

const yTicks = computed(() => {
  const { min, max } = domain.value;
  const count = 4;
  return Array.from({ length: count }, (_, i) => {
    const value = min + ((max - min) * i) / (count - 1);
    return { y: yFor(value), label: formatTick(value) };
  });
});

const xLabels = computed(() => {
  const n = props.points.length;
  if (!n) return [];
  const indices = n <= 2 ? [0, n - 1] : [0, Math.floor((n - 1) / 2), n - 1];
  return [...new Set(indices)].map((i) => ({
    x: xFor(i, n),
    label: props.points[i]!.label,
  }));
});

const hoverPoint = computed(() => {
  if (hoverIndex.value == null) return null;
  const point = props.points[hoverIndex.value];
  if (!point) return null;
  const previous = props.previous?.[hoverIndex.value];
  return { point, previous, x: xFor(hoverIndex.value, props.points.length), y: yFor(point.value) };
});

function onMove(event: MouseEvent) {
  const target = event.currentTarget as HTMLElement;
  const rect = target.getBoundingClientRect();
  if (!rect.width || !props.points.length) return;
  const ratio = Math.min(1, Math.max(0, (event.clientX - rect.left) / rect.width));
  const plotRatio = Math.min(1, Math.max(0, (ratio * width - pad.left) / (width - pad.left - pad.right)));
  hoverIndex.value = Math.round(plotRatio * Math.max(0, props.points.length - 1));
}
</script>

<template>
  <div v-if="points.length" class="relative" @mousemove="onMove" @mouseleave="hoverIndex = null">
    <div class="mb-1 flex justify-end text-xs text-muted">{{ valueLabel }}</div>
    <svg :viewBox="`0 0 ${width} ${height}`" class="h-auto w-full overflow-visible" role="img" :aria-label="`${valueLabel} over time`">
      <g v-for="(tick, index) in yTicks" :key="index">
        <line :x1="pad.left" :x2="width - pad.right" :y1="tick.y" :y2="tick.y" stroke="var(--color-border)" stroke-width="1" stroke-dasharray="2 4" />
        <text :x="pad.left - 6" :y="tick.y + 3" text-anchor="end" class="fill-muted font-mono" font-size="11">{{ tick.label }}</text>
      </g>
      <path v-if="previousPath" :d="previousPath" fill="none" stroke="var(--color-faint)" stroke-width="1.5" stroke-dasharray="4 4" />
      <path :d="areaPath" fill="#ffffff" fill-opacity="0.08" />
      <path :d="primaryPath" fill="none" stroke="var(--color-text)" stroke-width="1.8" stroke-linejoin="round" stroke-linecap="round" />
      <text
        v-for="label in xLabels"
        :key="`${label.x}-${label.label}`"
        :x="label.x"
        :y="height - 5"
        :text-anchor="label.x <= pad.left + 1 ? 'start' : label.x >= width - pad.right - 1 ? 'end' : 'middle'"
        class="fill-muted"
        font-size="11"
      >
        {{ label.label }}
      </text>
      <g v-if="hoverPoint">
        <line :x1="hoverPoint.x" :x2="hoverPoint.x" :y1="pad.top" :y2="height - pad.bottom" stroke="var(--color-muted)" stroke-width="1" />
        <circle :cx="hoverPoint.x" :cy="hoverPoint.y" r="3.5" fill="var(--color-text)" stroke="var(--color-bg)" stroke-width="1.5" />
      </g>
    </svg>
    <div
      v-if="hoverPoint"
      class="pointer-events-none absolute top-2 z-10 min-w-44 max-w-64 rounded-control border border-border bg-bg/95 px-3 py-2.5 text-xs shadow-lg shadow-black/40"
      :style="{ left: `${hoverPoint.x / width * 100}%`, transform: hoverPoint.x > width * 0.7 ? 'translateX(-105%)' : 'translateX(10px)' }"
    >
      <p class="truncate text-xs text-muted">{{ hoverPoint.point.label }}</p>
      <div class="mt-1 flex items-center justify-between gap-4">
        <span class="shrink-0 text-muted">{{ valueLabel === 'plays' ? 'Plays' : 'Average' }}</span>
        <span class="shrink-0 whitespace-nowrap text-text">{{ formatTooltipValue(hoverPoint.point.value) }}{{ attachUnit ? '' : ' ' }}{{ valueLabel }}</span>
      </div>
      <div v-if="hoverPoint.point.minutes != null" class="mt-1 flex items-center justify-between gap-4">
        <span class="shrink-0 text-muted">Minutes</span>
        <span class="shrink-0 whitespace-nowrap text-text">{{ formatMinutes(hoverPoint.point.minutes) }}</span>
      </div>
      <div v-if="hoverPoint.previous" class="mt-1 flex items-center justify-between gap-4">
        <span class="shrink-0 text-muted">Previous</span>
        <span class="shrink-0 whitespace-nowrap text-muted">{{ formatTooltipValue(hoverPoint.previous.value) }}{{ attachUnit ? '' : ' ' }}{{ valueLabel }}</span>
      </div>
    </div>
  </div>
  <p v-else class="py-8 text-center text-sm text-muted">No activity in this range.</p>
</template>
