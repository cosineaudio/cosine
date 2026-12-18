<script setup lang="ts">
import { computed, ref } from 'vue';
import type { InsightsDay } from '@/api/insights';
import { formatDate, formatMinutes } from '@/lib/insights';

const props = defineProps<{
  days: InsightsDay[];
  title?: string;
}>();

const WEEKDAYS = ['Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat', 'Sun'];

const hovered = ref<InsightsDay | null>(null);

const dayMap = computed(() => new Map(props.days.map((d) => [d.date, d])));
const maxPlays = computed(() => Math.max(1, ...props.days.map((d) => d.plays)));

function parseDate(iso: string): Date {
  return new Date(`${iso}T00:00:00`);
}
function iso(date: Date): string {
  const y = date.getFullYear();
  const m = String(date.getMonth() + 1).padStart(2, '0');
  const d = String(date.getDate()).padStart(2, '0');
  return `${y}-${m}-${d}`;
}
function mondayOf(date: Date): Date {
  const result = new Date(date);
  result.setDate(date.getDate() - ((date.getDay() + 6) % 7));
  return result;
}

interface Cell { date: string; plays: number; minutes: number }
interface Week { start: string; cells: (Cell | null)[] }

const weeks = computed<Week[]>(() => {
  if (!props.days.length) return [];
  const first = parseDate(props.days[0]!.date);
  const last = parseDate(props.days[props.days.length - 1]!.date);
  const result: Week[] = [];
  for (let start = mondayOf(first); start <= last; start.setDate(start.getDate() + 7)) {
    const cells: (Cell | null)[] = [];
    for (let offset = 0; offset < 7; offset++) {
      const date = new Date(start);
      date.setDate(start.getDate() + offset);
      const key = iso(date);
      const day = dayMap.value.get(key);
      cells.push(day ? { date: key, plays: day.plays, minutes: day.minutes } : null);
    }
    result.push({ start: iso(start), cells });
  }
  return result;
});

/** Short ranges (a month) use a full-width calendar; a year stays a compact week strip. */
const isCalendar = computed(() => weeks.value.length > 0 && weeks.value.length <= 8);

const monthLabels = computed(() => {
  const labels: { col: number; label: string }[] = [];
  let lastMonth = -1;
  weeks.value.forEach((week, col) => {
    for (const cell of week.cells) {
      if (!cell) continue;
      const date = parseDate(cell.date);
      if (date.getMonth() !== lastMonth) {
        if (date.getDate() <= 7) {
          labels.push({
            col,
            label: new Intl.DateTimeFormat(undefined, { month: 'short' }).format(date),
          });
        }
        lastMonth = date.getMonth();
      }
      break;
    }
  });
  return labels;
});

const focusDay = computed(() => hovered.value ?? props.days.find((d) => d.plays > 0) ?? props.days[0] ?? null);

function cellLabel(cell: Cell): string {
  return `${formatDate(cell.date)}: ${cell.plays} ${cell.plays === 1 ? 'play' : 'plays'}, ${formatMinutes(cell.minutes)}`;
}
function cellStyle(cell: Cell | null) {
  if (!cell || cell.plays === 0) return { backgroundColor: 'var(--color-surface-2)' };
  const intensity = Math.pow(cell.plays / maxPlays.value, 0.6);
  return { backgroundColor: `rgba(255,255,255,${0.16 + intensity * 0.74})` };
}
</script>

<template>
  <div>
    <div v-if="isCalendar">
      <div class="grid grid-cols-7 gap-[3px]">
        <span v-for="day in WEEKDAYS" :key="day" class="pb-1 text-center text-xs text-muted">{{ day }}</span>
      </div>
      <div class="grid grid-cols-7 gap-[3px]" role="img" :aria-label="title ?? 'Listening activity calendar'">
        <template v-for="week in weeks" :key="week.start">
          <div
            v-for="(cell, row) in week.cells"
            :key="`${week.start}-${row}`"
            class="h-9 rounded-[3px] transition-colors sm:h-11"
            :class="cell ? 'cursor-crosshair hover:ring-1 hover:ring-text/60' : 'opacity-0'"
            :style="cell ? cellStyle(cell) : undefined"
            :title="cell ? cellLabel(cell) : undefined"
            :aria-label="cell ? cellLabel(cell) : undefined"
            @mouseenter="cell && (hovered = cell)"
            @mouseleave="hovered = null"
          />
        </template>
      </div>
    </div>

    <div v-else class="overflow-x-auto pb-1">
      <div class="flex min-w-full gap-2" :style="{ minWidth: `max(100%, ${weeks.length * 5}px)` }">
        <div class="flex w-7 shrink-0 flex-col justify-between py-0.5 pt-6 text-[11px] leading-none text-muted">
          <span>Mon</span>
          <span>Wed</span>
          <span>Fri</span>
          <span>Sun</span>
        </div>
        <div class="min-w-0 flex-1">
          <div class="relative mb-1 h-4">
            <span
              v-for="label in monthLabels"
              :key="`${label.col}-${label.label}`"
              class="absolute top-0 whitespace-nowrap text-xs text-muted"
              :style="{ left: `${weeks.length ? (label.col / weeks.length) * 100 : 0}%` }"
            >
              {{ label.label }}
            </span>
          </div>
          <div
            class="grid gap-[3px]"
            :style="{
              gridAutoFlow: 'column',
              gridTemplateColumns: `repeat(${weeks.length}, minmax(0, 1fr))`,
              gridTemplateRows: 'repeat(7, auto)',
            }"
            role="img"
            :aria-label="title ?? 'Listening activity calendar'"
          >
            <template v-for="week in weeks" :key="week.start">
              <div
                v-for="(cell, row) in week.cells"
                :key="`${week.start}-${row}`"
                class="aspect-square w-full rounded-[2px] transition-colors"
                :class="cell ? 'cursor-crosshair hover:ring-1 hover:ring-text/60' : 'opacity-0'"
                :style="cell ? cellStyle(cell) : undefined"
                :title="cell ? cellLabel(cell) : undefined"
                :aria-label="cell ? cellLabel(cell) : undefined"
                @mouseenter="cell && (hovered = cell)"
                @mouseleave="hovered = null"
              />
            </template>
          </div>
        </div>
      </div>
    </div>

    <div class="mt-3 flex flex-wrap items-center justify-between gap-2 text-xs text-muted">
      <span v-if="focusDay">
        {{ formatDate(focusDay.date) }} · {{ focusDay.plays }} {{ focusDay.plays === 1 ? 'play' : 'plays' }} · {{ formatMinutes(focusDay.minutes) }}
      </span>
      <span class="flex items-center gap-1.5 text-[11px] text-muted">
        Less
        <span class="h-2.5 w-2.5 rounded-[2px]" style="background: var(--color-surface-2)" />
        <span class="h-2.5 w-2.5 rounded-[2px]" style="background: rgba(255,255,255,0.3)" />
        <span class="h-2.5 w-2.5 rounded-[2px]" style="background: rgba(255,255,255,0.55)" />
        <span class="h-2.5 w-2.5 rounded-[2px]" style="background: rgba(255,255,255,0.78)" />
        <span class="h-2.5 w-2.5 rounded-[2px]" style="background: rgba(255,255,255,0.95)" />
        More
      </span>
    </div>
  </div>
</template>
