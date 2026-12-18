<script setup lang="ts">
import { computed, ref } from 'vue';
import type { InsightsAudioTrackPoint } from '@/api/insights';

const props = defineProps<{
  points: InsightsAudioTrackPoint[];
}>();

const width = 820;
const height = 330;
const pad = { top: 24, right: 24, bottom: 52, left: 62 };
const hovered = ref<InsightsAudioTrackPoint | null>(null);

const valid = computed(() => props.points.filter((point) => point.bpm > 0 && point.loudnessDb > -60));
const maxPlays = computed(() => Math.max(1, ...valid.value.map((point) => point.playCount)));

const average = computed(() => {
  if (!valid.value.length) return null;
  let weight = 0, bpm = 0, loudness = 0;
  for (const point of valid.value) {
    const w = Math.max(1, point.playCount);
    weight += w;
    bpm += point.bpm * w;
    loudness += point.loudnessDb * w;
  }
  return weight > 0 ? { bpm: bpm / weight, loudness: loudness / weight } : null;
});

const xDomain = computed(() => {
  if (!valid.value.length) return [60, 180];
  const values = valid.value.map((point) => point.bpm);
  const avg = average.value?.bpm ?? (Math.min(...values) + Math.max(...values)) / 2;
  const delta = Math.max(...values.map((value) => Math.abs(value - avg)));
  const span = Math.max(20, Math.ceil((delta + 4) / 10) * 10);
  return [avg - span, avg + span];
});
const yDomain = computed(() => {
  if (!valid.value.length) return [-20, 0];
  const values = valid.value.map((point) => point.loudnessDb);
  const avg = average.value?.loudness ?? (Math.min(...values) + Math.max(...values)) / 2;
  const delta = Math.max(...values.map((value) => Math.abs(value - avg)));
  const span = Math.max(4, Math.ceil(delta + 1));
  return [avg - span, avg + span];
});

function xFor(bpm: number): number {
  const [min, max] = xDomain.value;
  return pad.left + ((bpm - min) / Math.max(1, max - min)) * (width - pad.left - pad.right);
}
function yFor(loudness: number): number {
  const [min, max] = yDomain.value;
  return pad.top + (1 - (loudness - min) / Math.max(1, max - min)) * (height - pad.top - pad.bottom);
}
function radiusFor(plays: number): number {
  return 3.5 + Math.sqrt(plays / maxPlays.value) * 8;
}

const xTicks = computed(() => {
  const [min, max] = xDomain.value;
  const count = 5;
  return Array.from({ length: count }, (_, i) => {
    const value = min + ((max - min) * i) / (count - 1);
    return { value: Math.round(value), x: xFor(value) };
  });
});
const yTicks = computed(() => {
  const [min, max] = yDomain.value;
  const count = 4;
  return Array.from({ length: count }, (_, i) => {
    const value = min + ((max - min) * i) / (count - 1);
    return { value, y: yFor(value) };
  });
});

const quadrants = computed(() => {
  const avg = average.value;
  if (!avg) return [];
  const midX = xFor(avg.bpm);
  const midY = yFor(avg.loudness);
  const right = width - pad.right;
  const bottom = height - pad.bottom;
  return [
    { x: pad.left, y: pad.top, w: midX - pad.left, h: midY - pad.top, label: 'slower · louder', lx: pad.left + 8, ly: pad.top + 16, anchor: 'start' },
    { x: midX, y: pad.top, w: right - midX, h: midY - pad.top, label: 'faster · louder', lx: right - 8, ly: pad.top + 16, anchor: 'end' },
    { x: pad.left, y: midY, w: midX - pad.left, h: bottom - midY, label: 'slower · quieter', lx: pad.left + 8, ly: bottom - 10, anchor: 'start' },
    { x: midX, y: midY, w: right - midX, h: bottom - midY, label: 'faster · quieter', lx: right - 8, ly: bottom - 10, anchor: 'end' },
  ].map((q, index) => ({ ...q, midX, midY, index }));
});

const tooltip = computed(() => {
  const point = hovered.value;
  if (!point) return null;
  const x = xFor(point.bpm);
  const y = yFor(point.loudnessDb);
  return {
    point,
    left: `${(x / width) * 100}%`,
    top: `${(y / height) * 100}%`,
    transform: `translate(${x > width * 0.68 ? 'calc(-100% - 12px)' : '12px'}, -50%)`,
  };
});
</script>

<template>
  <div v-if="valid.length" class="relative" @mouseleave="hovered = null">
    <svg :viewBox="`0 0 ${width} ${height}`" class="h-auto w-full overflow-visible" role="img" aria-label="Tempo and loudness scatter plot of top played tracks">
      <g v-for="tick in yTicks" :key="tick.value">
        <line :x1="pad.left" :x2="width - pad.right" :y1="tick.y" :y2="tick.y" stroke="var(--color-border)" stroke-width="1" stroke-dasharray="2 4" />
        <text :x="pad.left - 10" :y="tick.y + 3" text-anchor="end" class="fill-muted" font-size="11">{{ tick.value.toFixed(1) }}</text>
      </g>
      <g v-for="tick in xTicks" :key="tick.value">
        <line :x1="tick.x" :x2="tick.x" :y1="pad.top" :y2="height - pad.bottom" stroke="var(--color-border)" stroke-width="1" stroke-dasharray="2 4" />
        <text :x="tick.x" :y="height - pad.bottom + 20" text-anchor="middle" class="fill-muted" font-size="11">{{ tick.value }}</text>
      </g>
      <text
        :x="16"
        :y="pad.top + (height - pad.top - pad.bottom) / 2"
        text-anchor="middle"
        class="fill-muted"
        font-size="11"
        :transform="`rotate(-90 16 ${pad.top + (height - pad.top - pad.bottom) / 2})`"
      >
        Loudness (dB)
      </text>
      <text :x="pad.left + (width - pad.left - pad.right) / 2" :y="height - 8" text-anchor="middle" class="fill-muted" font-size="11">
        Tempo (BPM)
      </text>

      <g v-if="average" pointer-events="none">
        <rect
          v-for="q in quadrants"
          :key="`quad-${q.index}`"
          :x="q.x"
          :y="q.y"
          :width="Math.max(0, q.w)"
          :height="Math.max(0, q.h)"
          fill="#ffffff"
          :fill-opacity="q.index % 2 === 0 ? 0.025 : 0.05"
        />
        <line :x1="quadrants[0]!.midX" :x2="quadrants[0]!.midX" :y1="pad.top" :y2="height - pad.bottom" stroke="var(--color-muted)" stroke-width="1" stroke-dasharray="4 4" stroke-opacity="0.55" />
        <line :x1="pad.left" :x2="width - pad.right" :y1="quadrants[0]!.midY" :y2="quadrants[0]!.midY" stroke="var(--color-muted)" stroke-width="1" stroke-dasharray="4 4" stroke-opacity="0.55" />
        <text
          v-for="q in quadrants"
          :key="`quad-label-${q.index}`"
          :x="q.lx"
          :y="q.ly"
          :text-anchor="q.anchor"
          class="fill-muted"
          font-size="10"
          fill-opacity="0.7"
        >
          {{ q.label }}
        </text>
      </g>

      <circle
        v-for="point in valid"
        :key="point.id"
        :cx="xFor(point.bpm)"
        :cy="yFor(point.loudnessDb)"
        :r="radiusFor(point.playCount)"
        fill="#ffffff"
        :fill-opacity="hovered?.id === point.id ? 1 : 0.55"
        stroke="var(--color-bg)"
        stroke-width="1"
        class="cursor-pointer"
        @mouseenter="hovered = point"
        @mouseleave="hovered = null"
      />

    </svg>

    <div
      v-if="tooltip"
      class="pointer-events-none absolute z-10 min-w-44 rounded-control border border-border bg-bg/95 px-3 py-2.5 text-xs shadow-xl shadow-black/40"
      :style="{ left: tooltip.left, top: tooltip.top, transform: tooltip.transform }"
    >
      <p class="truncate font-medium text-text">{{ tooltip.point.name }}</p>
      <p v-if="tooltip.point.subtitle" class="mt-0.5 truncate text-[11px] text-muted">{{ tooltip.point.subtitle }}</p>
      <p class="mt-2 text-muted">
        <span class="font-mono">{{ Math.round(tooltip.point.bpm) }}</span>BPM ·
        <span class="font-mono">{{ tooltip.point.loudnessDb.toFixed(1) }}</span>dB
      </p>
      <p class="mt-0.5 text-muted"><span class="font-mono">{{ tooltip.point.playCount }}</span> plays</p>
    </div>
  </div>
  <p v-else class="text-sm text-muted">No analysed tracks with tempo and loudness data.</p>
</template>
