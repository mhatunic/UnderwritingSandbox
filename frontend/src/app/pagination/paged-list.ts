import { computed, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router } from '@angular/router';
import {
  catchError, combineLatest, distinctUntilChanged, EMPTY, map, Observable, of, scan,
  startWith, Subject, switchMap,
} from 'rxjs';

import { lastPageOf, PageResult } from './page-result';

type PageLoad<T> =
  | { kind: 'loading' }
  | { kind: 'error' }
  | { kind: 'ready'; data: PageResult<T> };

export function injectPagedList<T>(readPage: (page: number) => Observable<PageResult<T>>) {
  const route = inject(ActivatedRoute);
  const router = inject(Router);
  const refreshRequested = new Subject<void>();
  const requestedPage = route.queryParamMap.pipe(
    map(params => {
      const page = Number(params.get('page'));
      return Number.isInteger(page) && page > 0 && page <= 2_147_483_647 ? page : 1;
    }),
    distinctUntilChanged(),
  );

  function goTo(page: number, replaceUrl = false): void {
    void router.navigate([], {
      relativeTo: route,
      queryParams: { page: page === 1 ? null : page },
      queryParamsHandling: 'merge',
      replaceUrl,
    });
  }

  const state = toSignal(combineLatest([requestedPage, refreshRequested.pipe(startWith(undefined))]).pipe(
    switchMap(([page]) => readPage(page).pipe(
      switchMap(data => {
        const lastPage = lastPageOf(data);
        if (page > lastPage) {
          goTo(lastPage, true);
          return EMPTY;
        }

        return of<PageLoad<T>>({ kind: 'ready', data });
      }),
      startWith<PageLoad<T>>({ kind: 'loading' }),
      catchError(() => of<PageLoad<T>>({ kind: 'error' })),
    )),
    scan((previous, load) => ({
      load,
      lastResult: load.kind === 'ready' ? load.data : previous.lastResult,
    }), { load: { kind: 'loading' } as PageLoad<T>, lastResult: null as PageResult<T> | null }),
  ), { requireSync: true });

  return {
    state: computed(() => state().load),
    lastResult: computed(() => state().lastResult),
    refresh: () => refreshRequested.next(),
    goTo,
  };
}
