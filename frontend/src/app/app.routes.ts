import { Routes } from '@angular/router';
import { SubmissionListPage } from './submissions/submission-list';
import { CreateSubmissionPage } from './submissions/create-submission';

export const routes: Routes = [
  { path: '', redirectTo: 'submission-list', pathMatch: 'full' },
  { path: 'submission-list', component: SubmissionListPage },
  { path: 'new-submission', component: CreateSubmissionPage },
  { path: '**', redirectTo: 'submission-list' },
];
