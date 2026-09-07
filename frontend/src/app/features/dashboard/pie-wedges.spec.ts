import { describe, expect, it } from 'vitest';
import { pieWedges } from './pie-wedges';

describe('pieWedges', () => {
  it('returns nothing when every slice is empty', () => {
    expect(pieWedges([{ key: 'Female', count: 0 }])).toEqual([]);
  });

  it('draws a full circle for a single slice', () => {
    const [wedge] = pieWedges([{ key: 'Female', count: 10 }]);
    expect(wedge.key).toBe('Female');
    expect(wedge.d).toContain('A 40 40 0 1 1');
  });

  it('splits two equal slices around the top', () => {
    const wedges = pieWedges([
      { key: 'Female', count: 1 },
      { key: 'Male', count: 1 },
    ]);
    expect(wedges).toHaveLength(2);
    expect(wedges[0].d).not.toEqual(wedges[1].d);
    expect(wedges[0].hatch).toBe(0);
    expect(wedges[1].hatch).toBe(1);
  });
});
