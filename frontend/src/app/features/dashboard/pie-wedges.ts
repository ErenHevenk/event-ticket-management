/** One wedge of an SVG pie, in a 100×100 viewBox. */
export interface PieWedge {
  readonly key: string;
  readonly d: string;
  readonly hatch: number;
}

/**
 * Turns counts into SVG path `d` values. A single 100% slice is a full circle rather
 * than a zero-length arc, which some renderers drop.
 */
export function pieWedges(
  slices: readonly { key: string; count: number }[],
  cx = 50,
  cy = 50,
  radius = 40,
): PieWedge[] {
  const total = slices.reduce((sum, slice) => sum + slice.count, 0);
  if (total === 0) {
    return [];
  }

  let angle = 0;
  return slices.map((slice, index) => {
    const sweep = (slice.count / total) * 360;
    const d = wedgePath(cx, cy, radius, angle, angle + sweep);
    angle += sweep;
    return { key: slice.key, d, hatch: index % 6 };
  });
}

function wedgePath(
  cx: number,
  cy: number,
  radius: number,
  startDeg: number,
  endDeg: number,
): string {
  const sweep = endDeg - startDeg;
  if (sweep >= 359.99) {
    return `M ${cx} ${cy - radius} A ${radius} ${radius} 0 1 1 ${cx} ${cy + radius} A ${radius} ${radius} 0 1 1 ${cx} ${cy - radius}`;
  }

  const [x1, y1] = polar(cx, cy, radius, startDeg);
  const [x2, y2] = polar(cx, cy, radius, endDeg);
  const large = sweep > 180 ? 1 : 0;
  return `M ${cx} ${cy} L ${x1} ${y1} A ${radius} ${radius} 0 ${large} 1 ${x2} ${y2} Z`;
}

function polar(cx: number, cy: number, radius: number, deg: number): [number, number] {
  const rad = ((deg - 90) * Math.PI) / 180;
  return [cx + radius * Math.cos(rad), cy + radius * Math.sin(rad)];
}
