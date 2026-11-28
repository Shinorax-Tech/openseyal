export interface IGridifyPagination {
  page: number;
  pageSize: number;
}

export interface IGridifyFiltering {
  filter?: string;
}

export interface IGridifyOrdering {
  orderBy?: string;
}

export interface IGridifyQuery extends IGridifyPagination, IGridifyFiltering, IGridifyOrdering {}

export interface Paging<T> {
  count: number;
  data: T[];
}
