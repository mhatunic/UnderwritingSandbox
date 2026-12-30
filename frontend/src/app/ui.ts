import { ControlName } from './control-name';
import { EnglishMessage } from './english-message';
import { Component, computed, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';

@Component({
  selector: 'ui-icon',
  host: { 'aria-hidden': 'true' },
  templateUrl: './icon.html',
})
export class Icon {
  readonly name = input.required<string>();
}

@Component({
  selector: 'ui-header',
  template: `<header class="page-header">
    <div>
      <h1>{{ heading() }}</h1>
      <p>{{ description() }}</p>
    </div>
    <div class="actions"><ng-content /></div>
  </header>`,
})
export class PageHeader {
  readonly heading = input.required<string>();
  readonly description = input('');
}

@Component({
  selector: 'ui-breadcrumb',
  imports: [RouterLink],
  template:
    '<nav aria-label="Breadcrumb"><a [routerLink]="path()">{{ parent() }}</a> › <strong>{{ current() }}</strong></nav>',
})
export class Breadcrumb {
  readonly path = input.required<string>();
  readonly parent = input.required<string>();
  readonly current = input.required<string>();
}

@Component({
  selector: 'ui-status',
  imports: [Icon],
  template: `<span class="badge" [attr.data-status]="value()">
    @switch (value()) {
      @case ('Passed') {
        <ui-icon name="CircleCheck" />
      }
      @case ('Failed') {
        <ui-icon name="CircleX" />
      }
      @case ('Amber') {
        <ui-icon name="TriangleAlert" />
      }
    }
    {{ value() === 'NotApplicable' ? 'Not applicable' : value() }}
  </span>`,
})
export class Status {
  readonly value = input.required<string>();
}

@Component({
  selector: 'ui-decision',
  template:
    '<aside class="card decision" [attr.data-status]="status()"><h2>{{ heading() }}</h2><ng-content /></aside>',
})
export class DecisionPanel {
  readonly heading = input('Current decision');
  readonly status = input<string>();
}

@Component({
  selector: 'ui-workflow',
  imports: [RouterLink, Icon],
  template: `<nav class="steps" aria-label="Submission workflow">
    @for (step of steps; track step) {
      @if (blocked() && $index && current() !== step) {
        <span aria-disabled="true" [title]="blocked()"
          ><b>{{ $index + 1 }}</b
          >{{ step === 'overview' ? 'Overview' : step === 'quotes' ? 'Quotes' : 'Bind' }}</span
        >
      } @else {
        <a
          [routerLink]="['/submissions', id(), step]"
          queryParamsHandling="preserve"
          [attr.aria-current]="current() === step ? 'step' : null"
          ><b>{{ $index + 1 }}</b
          >{{ step === 'overview' ? 'Overview' : step === 'quotes' ? 'Quotes' : 'Bind' }}</a
        >
      }
      @if (!$last) {
        <hr />
      }
    }
    <a
      [routerLink]="['/submissions', id(), 'audit']"
      queryParamsHandling="preserve"
      [attr.aria-current]="current() === 'audit' ? 'page' : null"
      ><ui-icon name="History" /> Audit trail</a
    >
  </nav>`,
})
export class Workflow {
  readonly steps = ['overview', 'quotes', 'bind'];
  readonly id = input.required<number>();
  readonly current = input.required<string>();
  readonly blocked = input<string | null>();
}

interface Check {
  code: string;
  status: string;
  message: string;
  riskLocationId?: number | null;
}

@Component({
  selector: 'ui-controls',
  imports: [Status, EnglishMessage, ControlName],
  template: ` @if (filterable()) {
      <div class="filters" role="group" aria-label="Filter controls">
        <button [attr.aria-pressed]="!failedOnly()" (click)="failedOnly.set(false)">
          All ({{ checks().length }})
        </button>
        <button [attr.aria-pressed]="failedOnly()" (click)="failedOnly.set(true)">
          Failed ({{ failed().length }})
        </button>
      </div>
    }
    <div class="table-container" role="region" tabindex="0" aria-label="Control results">
      <table>
        <thead>
          <tr>
            <th>Control</th>
            <th>Result</th>
            <th>Message</th>
          </tr>
        </thead>
        <tbody>
          @for (item of rows(); track $index) {
            <tr [attr.data-status]="item.status">
              <th scope="row">
                {{ item.code | controlName }}
                @if (item.riskLocationId) {
                  <small>Location #{{ item.riskLocationId }}</small>
                }
              </th>
              <td><ui-status [value]="item.status" /></td>
              <td>{{ item.message | englishMessage }}</td>
            </tr>
          } @empty {
            <tr>
              <td colspan="3">No matching controls.</td>
            </tr>
          }
        </tbody>
      </table>
    </div>`,
})
export class ControlTable {
  readonly checks = input.required<readonly Check[]>();
  readonly filterable = input(false);
  protected readonly failedOnly = signal(false);
  protected readonly failed = computed(() => this.checks().filter((item) => item.status === 'Failed'));
  private rank(status: string): number {
    return status === 'Failed' ? 0 : ['Amber', 'Warning'].includes(status) ? 1 : 2;
  }
  protected readonly rows = computed(() => {
    return this.failedOnly()
      ? this.failed()
      : [...this.checks()].sort((a, b) => this.rank(a.status) - this.rank(b.status));
  });
}

@Component({
  selector: 'ui-table',
  host: { class: 'table-container', role: 'region', tabindex: '0', '[attr.aria-label]': 'label()' },
  template: '<ng-content />',
})
export class DataTable {
  readonly label = input.required<string>();
}

@Component({
  selector: 'ui-feedback',
  template: ` <p [class]="tone()" [attr.role]="tone() === 'error-message' ? 'alert' : 'status'">
    <ng-content />
  </p>`,
})
export class Feedback {
  readonly tone = input<'error-message' | 'success-message' | 'info' | 'empty'>('info');
}
