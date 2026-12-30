import { DataTable, PageHeader } from '../ui';
import { CurrencyPipe } from '@angular/common';
import { Component, computed, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';

import { PortfolioLimitTotal, PortfolioService } from './portfolio.service';

type PortfolioState =
  | { kind: 'loading' }
  | { kind: 'ready'; totals: PortfolioLimitTotal[] }
  | { kind: 'error' };

@Component({
  selector: 'app-portfolio-dashboard',
  imports: [DataTable, PageHeader, CurrencyPipe],
  templateUrl: './portfolio-dashboard.html',
})
export class PortfolioDashboard implements OnInit {
  private readonly portfolio = inject(PortfolioService);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly state = signal<PortfolioState>({ kind: 'loading' });

  protected readonly total = computed(() => this.chart().bars.reduce((sum, bar) => sum + bar.totalBoundLimit, 0));
  protected readonly chart = computed(() => {
    const state = this.state();
    if (state.kind !== 'ready') return { maximum: 0, bars: [] };

    const ranked = [...state.totals].sort((first, second) => second.totalBoundLimit - first.totalBoundLimit);
    const maximum = ranked[0]?.totalBoundLimit ?? 0;

    return {
      maximum,
      bars: ranked.map(total => ({
        ...total,
        width: maximum > 0 ? total.totalBoundLimit / maximum * 100 : 0,
      })),
    };
  });

  ngOnInit(): void {
    this.refresh();
  }

  protected refresh(): void {
    this.state.set({ kind: 'loading' });
    this.portfolio.getLimits().pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: totals => this.state.set({ kind: 'ready', totals }),
      error: () => this.state.set({ kind: 'error' }),
    });
  }
}
