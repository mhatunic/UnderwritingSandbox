import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';

import { lastPageOf, PageResult } from './page-result';

@Component({
  selector: 'app-page-navigation',
  templateUrl: './page-navigation.html',
  styleUrl: './page-navigation.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PageNavigation {
  readonly result = input.required<PageResult<unknown>>();
  readonly loading = input(false);
  readonly pageChange = output<number>();
  protected readonly lastPage = computed(() => lastPageOf(this.result()));
}
