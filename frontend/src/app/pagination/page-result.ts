export interface PageResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
}

export function lastPageOf(result: PageResult<unknown>): number {
  return Math.max(1, Math.ceil(result.totalCount / result.pageSize));
}
