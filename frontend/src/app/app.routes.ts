import { Routes } from '@angular/router';
import { SubmissionListPage } from './submissions/submission-list';
import { CreateSubmissionPage } from './submissions/create-submission';
import { SubmissionDetailPage } from './submissions/submission-detail';
import { CustomerReviewPage } from './customers/customer-review';
import { DemoReferrals } from './quotes/demo-referrals';
import { portfolioDashboardGuard } from './portfolio/portfolio-dashboard.guard';

export const routes: Routes = [
  { path: '', redirectTo: 'submission-list', pathMatch: 'full' },
  { path: 'submission-list', component: SubmissionListPage },
  { path: 'new-submission', component: CreateSubmissionPage },
  { path: 'submissions/:id/:phase', component: SubmissionDetailPage },
  { path: 'submissions/:id', component: SubmissionDetailPage },
  {
    path: 'policies/overdue',
    title: 'Zakašnjeli zadaci',
    loadComponent: () => import('./policies/overdue-tasks').then(page => page.OverdueTasksPage),
  },
  {
    path: 'policies/:policyId',
    title: 'Dosje police',
    loadComponent: () => import('./policies/policy-file').then(page => page.PolicyFilePage),
  },
  {
    path: 'policies',
    title: 'Policies',
    loadComponent: () => import('./policies/policy-list').then(page => page.PolicyListPage),
  },
  { path: 'customer-review', component: CustomerReviewPage },
  { path: 'demo-referrals', component: DemoReferrals },
  {
    path: 'dashboard',
    title: 'Dashboard',
    canMatch: [portfolioDashboardGuard],
    loadComponent: () => import('./portfolio/portfolio-dashboard').then(page => page.PortfolioDashboard),
  },
  { path: '**', redirectTo: 'submission-list' },
];
