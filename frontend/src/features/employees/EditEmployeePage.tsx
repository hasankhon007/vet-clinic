import { useParams } from 'react-router'
import { Button } from '../../shared/ui/Button'
import { ErrorMessage } from '../../shared/ui/ErrorMessage'
import { LoadingState } from '../../shared/ui/LoadingState'
import { useEmployee } from './api'
import { EmployeeForm } from './EmployeeForm'

export function EditEmployeePage() {
  const { id = '' } = useParams()
  const employee = useEmployee(id)

  return (
    <>
      <h1 className="text-2xl font-semibold">Edit employee</h1>
      {employee.data ? (
        <EmployeeForm key={employee.data.id} employee={employee.data} />
      ) : employee.error ? (
        <div className="mt-4 flex flex-col items-start gap-2">
          <ErrorMessage message={employee.error.message} />
          <Button onClick={() => void employee.refetch()}>Try again</Button>
        </div>
      ) : (
        <LoadingState />
      )}
    </>
  )
}
