import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';

import { PageNavigation } from '../pagination/page-navigation';
import { injectPagedList } from '../pagination/paged-list';
import { policyTaskLabels, PolicyService } from './policy.service';

@Component({
  selector: 'app-overdue-tasks',
  imports: [DatePipe, RouterLink, PageNavigation],
  templateUrl: './overdue-tasks.html',
  styleUrls: ['../app.css', './overdue-tasks.css'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class OverdueTasksPage {
  private readonly service = inject(PolicyService);
  protected readonly taskLabels = policyTaskLabels;
  protected readonly list = injectPagedList(page => this.service.getOverdueTasks(page));
}
