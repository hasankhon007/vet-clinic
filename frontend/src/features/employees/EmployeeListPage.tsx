import { Pencil, Plus } from 'lucide-react'
import { Link } from 'react-router'
import { ActiveBadge } from '../../shared/ui/ActiveBadge'
import { EmptyState } from '../../shared/ui/EmptyState'
import { ErrorState } from '../../shared/ui/ErrorState'
import { LoadingState } from '../../shared/ui/LoadingState'
import { PageHeader } from '../../shared/ui/PageHeader'
import { buttonClass, panelClass } from '../../shared/ui/styles'
import { Table } from '../../shared/ui/Table'
import { roleNames } from '../layout/roleNames'
import { useEmployees } from './api'
import { DeactivateAction } from './DeactivateAction'

export function EmployeeListPage() {
  const employees = useEmployees()

  return (
    <>
      <PageHeader
        title="Employees"
        actions={
          <Link to="/employees/new" className={buttonClass('primary')}>
            <Plus aria-hidden="true" className="size-4" />
            New employee
          </Link>
        }
      />

      {employees.isPending && <LoadingState />}
      {employees.error && <ErrorState error={employees.error} onRetry={() => void employees.refetch()} />}
      {employees.data?.length === 0 && (
        <div className={`mt-4 px-panel ${panelClass}`}>
          <EmptyState message="There are no employees yet." />
        </div>
      )}
      {employees.data && employees.data.length > 0 && (
        <div className={`mt-4 ${panelClass}`}>
          <Table
            className="compact-table"
            rows={employees.data}
            rowKey={(employee) => employee.id}
            columns={[
              { header: 'Name', cell: (employee) => <span className="font-medium">{employee.fullName}</span> },
              { header: 'Role', cell: (employee) => roleNames[employee.role] },
              { header: 'Specialization', cell: (employee) => employee.specialization },
              { header: 'Email', cell: (employee) => employee.email },
              { header: 'Status', cell: (employee) => <ActiveBadge isActive={employee.isActive} /> },
              {
                header: 'Edit',
                actions: true,
                cell: (employee) => (
                  <Link
                    to={`/employees/${employee.id}`}
                    aria-label={`Edit ${employee.fullName}`}
                    className={buttonClass('secondary')}
                  >
                    <Pencil aria-hidden="true" className="size-4" />
                    Edit
                  </Link>
                ),
              },
              {
                header: 'Deactivation',
                actions: true,
                cell: (employee) =>
                  employee.isActive && <DeactivateAction id={employee.id} name={employee.fullName} />,
              },
            ]}
          />
        </div>
      )}
    </>
  )
}
