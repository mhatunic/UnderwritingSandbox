import { SarajevoDate } from '../sarajevo-date';
import { DataTable, Feedback, PageHeader } from '../ui';
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';

import { PageNavigation } from '../pagination/page-navigation';
import { injectPagedList } from '../pagination/paged-list';
import { policyTaskLabels, PolicyService } from './policy.service';

@Component({
  selector: 'app-overdue-tasks',
  imports: [DataTable, Feedback, PageHeader, SarajevoDate, RouterLink, PageNavigation],
  templateUrl: './overdue-tasks.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class OverdueTasksPage {
  private readonly service = inject(PolicyService);
  protected readonly taskLabels = policyTaskLabels;
  protected readonly list = injectPagedList(page => this.service.getOverdueTasks(page));
}
