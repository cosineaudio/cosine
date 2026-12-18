import { describe, expect, it } from 'vitest';
import { formatMinutes, squarify, sourceLabel } from '../insights';

describe('insights helpers', () => {
  it('formats listening durations across units', () => {
    expect(formatMinutes(0)).toBe('0 min');
    expect(formatMinutes(45)).toBe('45 min');
    expect(formatMinutes(135)).toBe('135 min');
    expect(formatMinutes(60)).toBe('60 min');
    expect(formatMinutes(60 * 30)).toBe('1800 min');
  });

  it('lays out treemap tiles inside the box and drops non-positive values', () => {
    const rects = squarify(
      [{ name: 'a', value: 50 }, { name: 'b', value: 30 }, { name: 'c', value: 20 }, { name: 'zero', value: 0 }],
      (item) => item.value,
      0, 0, 100, 100,
    );
    expect(rects.map((r) => r.item.name)).toEqual(['a', 'b', 'c']);
    const area = rects.reduce((sum, r) => sum + r.w * r.h, 0);
    expect(area).toBeCloseTo(10000, 3);
    for (const rect of rects) {
      expect(rect.x).toBeGreaterThanOrEqual(-1e-6);
      expect(rect.y).toBeGreaterThanOrEqual(-1e-6);
      expect(rect.x + rect.w).toBeLessThanOrEqual(100 + 1e-6);
      expect(rect.y + rect.h).toBeLessThanOrEqual(100 + 1e-6);
    }
  });

  it('labels play sources', () => {
    expect(sourceLabel('web')).toBe('Web player');
    expect(sourceLabel('remote')).toBe('Network speaker');
    expect(sourceLabel('subsonic')).toBe('Subsonic client');
    expect(sourceLabel('roku')).toBe('Roku');
  });
});
