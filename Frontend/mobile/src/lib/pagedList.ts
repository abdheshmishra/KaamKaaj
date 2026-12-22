/** What a long list needs from its query (TanStack `useInfiniteQuery`). */
export interface PagedList {
  hasNextPage: boolean
  isFetchingNextPage: boolean
  isError?: boolean
  fetchNextPage: () => unknown
}

/** For `Screen onEndReached` (lazy loading): the next page, unless one is on the way, there is none, or the last failed. */
export const loadNext = (list: PagedList) =>
  list.hasNextPage && !list.isFetchingNextPage && !list.isError ? () => void list.fetchNextPage() : undefined
