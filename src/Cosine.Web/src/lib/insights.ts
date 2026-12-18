import type { ListeningInsights, InsightsTopEntry } from '@/api/insights';

export function formatMinutes(minutes: number | null | undefined): string {
  if (!minutes || !isFinite(minutes) || minutes <= 0) return '0 min';
  return `${Math.round(minutes)} min`;
}

export function formatNumber(value: number | null | undefined): string {
  if (value == null || !isFinite(value)) return '0';
  return Math.round(value).toLocaleString();
}

export function formatCompact(value: number): string {
  return new Intl.NumberFormat(undefined, { notation: 'compact', maximumFractionDigits: 1 }).format(value);
}

export function formatPercent(value: number, digits = 0): string {
  return `${(value).toFixed(digits)}%`;
}

export function formatDate(iso: string | null | undefined, opts: Intl.DateTimeFormatOptions = {}): string {
  if (!iso) return '—';
  const date = /^\d{4}-\d{2}-\d{2}$/.test(iso) ? new Date(`${iso}T00:00:00`) : new Date(iso);
  if (Number.isNaN(date.getTime())) return iso;
  return new Intl.DateTimeFormat(undefined, {
    year: 'numeric', month: 'short', day: 'numeric', ...opts,
  }).format(date);
}

export function formatMonthDay(iso: string | null | undefined): string {
  if (!iso) return '—';
  const date = /^\d{4}-\d{2}-\d{2}$/.test(iso) ? new Date(`${iso}T00:00:00`) : new Date(iso);
  if (Number.isNaN(date.getTime())) return iso;
  return new Intl.DateTimeFormat(undefined, { month: 'short', day: 'numeric' }).format(date);
}

export function formatLongDate(iso: string | null | undefined): string {
  if (!iso) return '—';
  const date = /^\d{4}-\d{2}-\d{2}$/.test(iso) ? new Date(`${iso}T00:00:00`) : new Date(iso);
  if (Number.isNaN(date.getTime())) return iso;
  return new Intl.DateTimeFormat(undefined, {
    weekday: 'long', year: 'numeric', month: 'long', day: 'numeric',
  }).format(date);
}

export function formatMonth(period: string): string {
  if (!/^\d{4}-\d{2}$/.test(period)) return period;
  const date = new Date(`${period}-01T00:00:00Z`);
  return new Intl.DateTimeFormat(undefined, { month: 'short', timeZone: 'UTC' }).format(date);
}

export function formatMonthYear(period: string): string {
  if (!/^\d{4}-\d{2}$/.test(period)) return period;
  const date = new Date(`${period}-01T00:00:00Z`);
  return new Intl.DateTimeFormat(undefined, { month: 'long', year: 'numeric', timeZone: 'UTC' }).format(date);
}

export function formatHour(hour: number): string {
  return `${String(hour).padStart(2, '0')}:00`;
}

export function formatDelta(current: number, previous: number | null | undefined, suffix = ''): string | null {
  if (previous == null || previous === 0) return null;
  const pct = Math.round(((current - previous) / previous) * 100);
  if (!isFinite(pct)) return null;
  return `${pct > 0 ? '+' : ''}${pct}%${suffix}`;
}

export function formatDurationMs(ms: number): string {
  const total = Math.round(ms / 1000);
  const m = Math.floor(total / 60);
  const s = total % 60;
  return `${m}:${String(s).padStart(2, '0')}`;
}

export function formatTimeOfDay(iso: string | null | undefined): string {
  if (!iso) return '—';
  const date = new Date(iso);
  if (Number.isNaN(date.getTime())) return iso;
  return new Intl.DateTimeFormat(undefined, { hour: '2-digit', minute: '2-digit' }).format(date);
}

export function formatUtcOffset(minutes: number): string {
  const sign = minutes >= 0 ? '+' : '-';
  const abs = Math.abs(minutes);
  const h = Math.floor(abs / 60);
  const m = abs % 60;
  return `UTC${sign}${h}${m ? `:${String(m).padStart(2, '0')}` : ''}`;
}

export function sourceLabel(source: string): string {
  switch (source) {
    case 'web': return 'Web player';
    case 'remote': return 'Network speaker';
    case 'subsonic': return 'Subsonic client';
    case 'unknown': return 'Unknown';
    default: return source.charAt(0).toUpperCase() + source.slice(1);
  }
}

export function linkForTopEntry(kind: 'artist' | 'album' | 'track', entry: InsightsTopEntry) {
  if (kind === 'artist') return { name: 'artist', params: { id: entry.id } };
  if (kind === 'album') return { name: 'album', params: { id: entry.id } };
  return null;
}

// -------------------------------------------------------------------- treemap

export interface TreemapRect<T> {
  item: T;
  x: number;
  y: number;
  w: number;
  h: number;
}

interface Area<T> {
  item: T;
  area: number;
}

function worstRatio(row: Area<unknown>[], side: number): number {
  const sum = row.reduce((s, a) => s + a.area, 0);
  if (sum <= 0 || side <= 0) return Infinity;
  const max = Math.max(...row.map((a) => a.area));
  const min = Math.min(...row.map((a) => a.area));
  const side2 = side * side;
  const sum2 = sum * sum;
  return Math.max((side2 * max) / sum2, sum2 / (side2 * min));
}

/**
 * Squarified treemap layout in arbitrary units (the component renders in percentages).
 * Items with non-positive values are dropped. Inputs are sorted largest first.
 */
export function squarify<T>(
  items: T[],
  valueOf: (item: T) => number,
  x = 0,
  y = 0,
  w = 100,
  h = 100,
): TreemapRect<T>[] {
  const positive = items
    .map((item) => ({ item, value: valueOf(item) }))
    .filter((entry) => entry.value > 0)
    .sort((a, b) => b.value - a.value);
  if (!positive.length || w <= 0 || h <= 0) return [];

  const total = positive.reduce((s, e) => s + e.value, 0);
  const scale = (w * h) / total;
  const remaining: Area<T>[] = positive.map((e) => ({ item: e.item, area: e.value * scale }));
  const out: TreemapRect<T>[] = [];

  let rx = x, ry = y, rw = w, rh = h;
  let index = 0;
  while (index < remaining.length && rw > 0 && rh > 0) {
    const side = Math.min(rw, rh);
    const row: Area<T>[] = [];
    let best = Infinity;
    while (index < remaining.length) {
      const candidate = [...row, remaining[index]];
      const ratio = worstRatio(candidate as Area<unknown>[], side);
      if (row.length === 0 || ratio <= best) {
        row.push(remaining[index]);
        best = ratio;
        index++;
      } else {
        break;
      }
    }

    const rowArea = row.reduce((s, a) => s + a.area, 0);
    if (rw >= rh) {
      // Column along the left edge.
      const colW = rowArea / rh;
      let cy = ry;
      for (const cell of row) {
        const cellH = colW > 0 ? cell.area / colW : 0;
        out.push({ item: cell.item, x: rx, y: cy, w: colW, h: cellH });
        cy += cellH;
      }
      rx += colW;
      rw -= colW;
    } else {
      // Row along the top edge.
      const rowH = rowArea / rw;
      let cx = rx;
      for (const cell of row) {
        const cellW = rowH > 0 ? cell.area / rowH : 0;
        out.push({ item: cell.item, x: cx, y: ry, w: cellW, h: rowH });
        cx += cellW;
      }
      ry += rowH;
      rh -= rowH;
    }
  }
  return out;
}

// -------------------------------------------------------------------- personas

export interface InsightsPersona {
  title: string;
  summary: string;
  tags: string[];
}

export function derivePersona(data: ListeningInsights): InsightsPersona {
  const { hours, weekdays: weekdayTotals } = data.activity;
  const bands = [
    { key: 'night', label: 'Night Owl', range: [22, 23, 0, 1, 2, 3, 4, 5] },
    { key: 'morning', label: 'Early Bird', range: [6, 7, 8, 9, 10, 11] },
    { key: 'afternoon', label: 'Afternoon Drifter', range: [12, 13, 14, 15, 16, 17] },
    { key: 'evening', label: 'Evening Listener', range: [18, 19, 20, 21] },
  ];
  const bandTotals = bands.map((band) => ({
    ...band,
    total: band.range.reduce((sum, h) => sum + (hours[h] ?? 0), 0),
  }));
  const topBand = bandTotals.sort((a, b) => b.total - a.total)[0];

  const weekend = (weekdayTotals[5] ?? 0) + (weekdayTotals[6] ?? 0);
  const weekday = weekdayTotals.slice(0, 5).reduce((sum, value) => sum + value, 0);

  const tags: string[] = [];
  const eff = data.genres.effectiveGenres;
  if (eff >= 8) tags.push('Genre Nomad');
  else if (eff >= 4) tags.push('Taste Explorer');
  else if (data.genres.top.length) tags.push(`Loyal to ${data.genres.top[0]!.name}`);

  if (data.exploration.exploredPercent >= 70) tags.push('Library Deep-Diver');
  else if (data.exploration.exploredPercent >= 35) tags.push('Curious Listener');
  else tags.push('Comfort-Zone Regular');

  if (weekend > weekday * 1.15 && weekend > 0) tags.push('Weekend Heavy');
  else if (weekday > weekend * 1.15 && weekday > 0) tags.push('Weekday Commuter');

  if (data.summary.longestStreakDays >= 14) tags.push(`${data.summary.longestStreakDays}-day streak`);

  const title = topBand?.total ? topBand.label : 'Eclectic Listener';
  let summary = topBand?.total
    ? 'Most of your listening happens in the ' + topBand.key + '.'
    : 'Your listening has no single dominant time of day.';
  if (data.audio.available && data.audio.averageBpm != null) {
    summary += ` Your average track cruises at ${Math.round(data.audio.averageBpm)}BPM.`;
  }
  return { title, summary, tags };
}

export function wrappedSummaryText(data: ListeningInsights, year: number): string {
  const s = data.summary;
  const persona = derivePersona(data);
  const lines = [
    `My ${year} in listening on Cosine`,
    `${formatNumber(s.totalPlays)} plays · ${formatMinutes(s.totalMinutes)} · ${formatNumber(s.uniqueArtists)} artists`,
    data.top.artists[0] ? `Top artist: ${data.top.artists[0].name} (${data.top.artists[0].playCount} plays)` : null,
    data.top.tracks[0] ? `Top track: ${data.top.tracks[0].name} — ${data.top.tracks[0].subtitle ?? ''}` : null,
    data.top.albums[0] ? `Top album: ${data.top.albums[0].name} — ${data.top.albums[0].subtitle ?? ''}` : null,
    data.genres.top[0] ? `Top genre: ${data.genres.top[0].name} (${data.genres.top[0].playCount} plays)` : null,
    persona.title ? `Listening persona: ${persona.title}` : null,
  ];
  return lines.filter(Boolean).join('\n');
}
