import { PageHeader } from '../../shared/ui/PageHeader'
import { EmployeeForm } from './EmployeeForm'

export function NewEmployeePage() {
  return (
    <>
      <PageHeader title="New employee" />
      <EmployeeForm />
    </>
  )
}
