import { useParams } from 'react-router'
import { ErrorState } from '../../shared/ui/ErrorState'
import { LoadingState } from '../../shared/ui/LoadingState'
import { PageHeader } from '../../shared/ui/PageHeader'
import { useEmployee } from './api'
import { EmployeeForm } from './EmployeeForm'

export function EditEmployeePage() {
  const { id = '' } = useParams()
  const employee = useEmployee(id)

  return (
    <>
      <PageHeader title="Edit employee" />
      {employee.data ? (
        <EmployeeForm key={employee.data.id} employee={employee.data} />
      ) : employee.error ? (
        <ErrorState error={employee.error} onRetry={() => void employee.refetch()} />
      ) : (
        <LoadingState />
      )}
    </>
  )
}
