import { DatePipe, DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { Router, RouterLink } from '@angular/router';

import { PageNavigation } from '../pagination/page-navigation';
import { injectPagedList } from '../pagination/paged-list';
import { policyTaskLabels, PolicyService } from './policy.service';

@Component({
  selector: 'app-policy-list',
  imports: [DatePipe, DecimalPipe, RouterLink, PageNavigation],
  templateUrl: './policy-list.html',
  styleUrls: ['../app.css', './policy-list.css'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PolicyListPage {
  private readonly service = inject(PolicyService);
  private readonly router = inject(Router);
  protected readonly taskLabels = policyTaskLabels;
  protected readonly list = injectPagedList(page => this.service.getIssued(page));

  protected openDetails(policyId: number): void {
    void this.router.navigate(['/policies', policyId]);
  }
}
