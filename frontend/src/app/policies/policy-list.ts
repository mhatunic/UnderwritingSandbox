import { SarajevoDate } from '../sarajevo-date';
import { DataTable, Icon, Feedback, PageHeader, Status } from '../ui';
import { CurrencyPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { Router, RouterLink } from '@angular/router';

import { PageNavigation } from '../pagination/page-navigation';
import { injectPagedList } from '../pagination/paged-list';
import { IssuedPolicyTask, PolicyService } from './policy.service';

@Component({
  selector: 'app-policy-list',
  imports: [SarajevoDate, DataTable, Icon, Feedback, PageHeader, Status, CurrencyPipe, RouterLink, PageNavigation],
  templateUrl: './policy-list.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PolicyListPage {
  private readonly service = inject(PolicyService);
  private readonly router = inject(Router);
  protected readonly list = injectPagedList(page => this.service.getIssued(page));

  protected taskSummary(tasks: readonly IssuedPolicyTask[]) {
    const now = Date.now();
    const open = tasks.filter(task => task.status === 'Open');
    return {

      open: open.length,
      overdue: open.filter(task => Date.parse(task.dueAt) < now).length,
    };
  }

  protected openDetails(policyId: number): void {
    void this.router.navigate(['/policies', policyId]);
  }
}
