import { Routes } from '@angular/router';
import { SubmissionListPage } from './submissions/submission-list';
import { CreateSubmissionPage } from './submissions/create-submission';
import { SubmissionDetailPage } from './submissions/submission-detail';

export const routes: Routes = [
  { path: '', redirectTo: 'submission-list', pathMatch: 'full' },
  { path: 'submission-list', component: SubmissionListPage },
  { path: 'new-submission', component: CreateSubmissionPage },
  { path: 'submissions/:id', component: SubmissionDetailPage },
  { path: '**', redirectTo: 'submission-list' },
];
