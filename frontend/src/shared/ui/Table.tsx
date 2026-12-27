import type { ReactNode } from 'react'

export interface Column<Row> {
  header: string
  cell: (row: Row) => ReactNode
}

interface TableProps<Row> {
  columns: Column<Row>[]
  rows: Row[]
  rowKey: (row: Row) => string | number
  caption?: string
  /** The ID of the heading that names the table. */
  labelledBy?: string
  /** For a table with a narrow layout of its own. */
  className?: string
}

/** A table that becomes a list of labelled values where there is no room for the columns. */
export function Table<Row>({ columns, rows, rowKey, caption, labelledBy, className = '' }: TableProps<Row>) {
  // The roles are explicit, because a browser can drop them when the narrow layout changes how elements are displayed.
  return (
    <div className="@container overflow-x-auto">
      <table role="table" aria-labelledby={labelledBy} className={`data-table ${className}`}>
        {caption && <caption className="px-3 pt-2 pb-1 text-left text-small text-muted">{caption}</caption>}
        <thead role="rowgroup">
          <tr role="row">
            {columns.map((column) => (
              <th key={column.header} role="columnheader" scope="col">
                {column.header}
              </th>
            ))}
          </tr>
        </thead>
        <tbody role="rowgroup">
          {rows.map((row) => (
            <tr key={rowKey(row)} role="row">
              {columns.map((column) => (
                <td key={column.header} role="cell" data-label={column.header}>
                  {/* One element, so that the narrow layout keeps the content together. */}
                  <div className="min-w-0">{column.cell(row)}</div>
                </td>
              ))}
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  )
}
