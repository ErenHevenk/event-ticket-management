import { Component, computed, input, signal } from '@angular/core';
import { DistributionChart } from '../../check-in/check-in.models';
import { pieWedges } from '../pie-wedges';

@Component({
  selector: 'app-distribution-charts',
  styleUrl: './distribution-charts.scss',
  templateUrl: './distribution-charts.html',
})
export class DistributionCharts {
  readonly charts = input.required<readonly DistributionChart[]>();

  protected readonly index = signal(0);

  protected readonly current = computed(() => {
    const charts = this.charts();
    if (charts.length === 0) {
      return null;
    }

    return charts[this.index() % charts.length];
  });

  protected readonly wedges = computed(() => {
    const chart = this.current();
    return chart ? pieWedges(chart.slices) : [];
  });

  protected readonly total = computed(() =>
    (this.current()?.slices ?? []).reduce((sum: number, slice) => sum + slice.count, 0),
  );

  protected readonly pageable = computed(() => this.charts().length > 1);

  protected previous(): void {
    const count = this.charts().length;
    if (count === 0) {
      return;
    }

    this.index.update((current) => (current - 1 + count) % count);
  }

  protected next(): void {
    const count = this.charts().length;
    if (count === 0) {
      return;
    }

    this.index.update((current) => (current + 1) % count);
  }

  protected percent(count: number): string {
    const total = this.total();
    if (total === 0) {
      return '0%';
    }

    return `${Math.round((1000 * count) / total) / 10}%`;
  }
}
