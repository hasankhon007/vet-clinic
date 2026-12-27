import { Button } from './Button'

interface PaginationProps {
  page: number
  pageSize: number
  totalCount: number
  onPage: (page: number) => void
}

/** The buttons to the other pages. Nothing when there is one page and it is shown. */
export function Pagination({ page, pageSize, totalCount, onPage }: PaginationProps) {
  const pageCount = Math.max(1, Math.ceil(totalCount / pageSize))

  // An address can name a page after the last one. The way back from it stays.
  if (pageCount === 1 && page <= 1) {
    return null
  }

  return (
    <nav aria-label="Pages" data-focus-scope className="flex flex-wrap items-center justify-between gap-4">
      <span className="text-small text-muted">
        Page {page} of {pageCount}, {totalCount} in total
      </span>
      <div className="flex gap-2">
        <Button variant="secondary" disabled={page <= 1} onClick={() => onPage(Math.min(page - 1, pageCount))}>
          Previous
        </Button>
        <Button variant="secondary" disabled={page >= pageCount} onClick={() => onPage(page + 1)}>
          Next
        </Button>
      </div>
    </nav>
  )
}
