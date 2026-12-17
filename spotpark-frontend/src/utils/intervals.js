// Time intervals as { start, end } in milliseconds (end exclusive).

/** Sorts and joins overlapping / touching intervals. */
export function mergeIntervals(list) {
  const sorted = list.filter((i) => i.end > i.start).sort((a, b) => a.start - b.start);
  const merged = [];
  for (const i of sorted) {
    const last = merged.at(-1);
    if (last && i.start <= last.end) last.end = Math.max(last.end, i.end);
    else merged.push({ ...i });
  }
  return merged;
}

/** Parts of `base` not covered by `cut` (both merged lists). */
export function subtractIntervals(base, cut) {
  const result = [];
  for (const b of base) {
    let pieces = [{ ...b }];
    for (const c of cut) {
      pieces = pieces.flatMap((p) => {
        if (c.end <= p.start || c.start >= p.end) return [p];
        const left = { start: p.start, end: c.start };
        const right = { start: c.end, end: p.end };
        return [left, right].filter((x) => x.end > x.start);
      });
    }
    result.push(...pieces);
  }
  return result;
}

/** Clips ISO-dated API items to [from, to] and converts them to ms intervals. */
export function toIntervals(items, from, to) {
  return items.map((x) => ({
    start: Math.max(new Date(x.startDate).getTime(), from),
    end: Math.min(new Date(x.endDate).getTime(), to),
  }));
}

export const totalMs = (list) => list.reduce((sum, i) => sum + (i.end - i.start), 0);
