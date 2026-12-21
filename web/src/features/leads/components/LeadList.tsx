import type { ReactNode } from 'react'

export interface LeadListProps<T> {
  query: {
    data: T[] | undefined
    error: Error | null
    isPending: boolean
    refetch: () => unknown
    hasNextPage: boolean
    isFetchingNextPage: boolean
    fetchNextPage: () => unknown
  }
  empty: string
  render: (item: T) => ReactNode
}

export function LeadList<T>({ query, empty, render }: LeadListProps<T>) {
  if (query.isPending) {
    return <p className="status" role="status">Loading leads…</p>
  }

  // After a failed refresh the leads already loaded stay on screen, below the error.
  return (
    <>
      {query.error && (
        <div className="banner banner--error" role="alert">
          <span>Could not load the leads: {query.error.message}</span>
          <button type="button" className="button button--secondary" onClick={() => query.refetch()}>
            Try again
          </button>
        </div>
      )}

      {query.data?.length === 0 && !query.hasNextPage && <p className="status">{empty}</p>}

      <div className="lead-list">{query.data?.map(render)}</div>

      {query.hasNextPage && (
        <div className="load-more">
          <button
            type="button"
            className="button button--secondary"
            disabled={query.isFetchingNextPage}
            onClick={() => query.fetchNextPage()}
          >
            Load more
          </button>
        </div>
      )}
    </>
  )
}
