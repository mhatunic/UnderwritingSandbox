import { Component, computed, inject } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';

import { PageNavigation } from '../pagination/page-navigation';
import { injectPagedList } from '../pagination/paged-list';
import { SubmissionService } from './submission.service';

@Component({
  selector: 'app-submission-list',
  imports: [RouterLink, PageNavigation],
  templateUrl: './submission-list.html',
  styleUrls: ['../app.css', './submission-list.css'],
})
export class SubmissionListPage {
  private readonly service = inject(SubmissionService);
  private readonly router = inject(Router);
  protected readonly createdId = Number(inject(ActivatedRoute).snapshot.queryParamMap.get('created'));
  protected readonly list = injectPagedList(page => this.service.getPage(page));

  protected readonly createdSubmissionVisible = computed(() => {
    const state = this.list.state();
    return state.kind === 'ready' && state.data.items.some(submission => submission.id === this.createdId);
  });

  protected openDetails(id: number): void {
    void this.router.navigate(['/submissions', id]);
  }
}
