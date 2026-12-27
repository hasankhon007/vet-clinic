import { Link } from 'react-router'
import { Button } from '../../shared/ui/Button'
import { ErrorMessage } from '../../shared/ui/ErrorMessage'
import { LoadingState } from '../../shared/ui/LoadingState'
import { roleNames } from '../layout/roleNames'
import { useEmployees } from './api'
import { DeactivateAction } from './DeactivateAction'

export function EmployeeListPage() {
  const employees = useEmployees()

  return (
    <>
      <div className="flex flex-wrap items-center justify-between gap-4">
        <h1 className="text-2xl font-semibold">Employees</h1>
        <Link to="/employees/new" className="text-teal-700 underline">
          New employee
        </Link>
      </div>

      {employees.isPending && <LoadingState />}
      {employees.error && (
        <div className="mt-4 flex flex-col items-start gap-2">
          <ErrorMessage message={employees.error.message} />
          <Button onClick={() => void employees.refetch()}>Try again</Button>
        </div>
      )}
      {employees.data?.length === 0 && <p className="mt-4 text-slate-600">There are no employees yet.</p>}
      {employees.data && employees.data.length > 0 && (
        <div className="mt-4 overflow-x-auto">
          <table className="w-full text-left">
            <thead>
              <tr className="border-b border-slate-300">
                <th scope="col" className="py-2 pr-4">Name</th>
                <th scope="col" className="py-2 pr-4">Role</th>
                <th scope="col" className="py-2 pr-4">Specialization</th>
                <th scope="col" className="py-2 pr-4">Email</th>
                <th scope="col" className="py-2 pr-4">Status</th>
                <th scope="col" className="py-2">
                  <span className="sr-only">Actions</span>
                </th>
              </tr>
            </thead>
            <tbody>
              {employees.data.map((employee) => (
                <tr key={employee.id} className="border-b border-slate-200">
                  <td className="py-2 pr-4">{employee.fullName}</td>
                  <td className="py-2 pr-4">{roleNames[employee.role]}</td>
                  <td className="py-2 pr-4">{employee.specialization}</td>
                  <td className="py-2 pr-4">{employee.email}</td>
                  <td className="py-2 pr-4">{employee.isActive ? 'Active' : 'Deactivated'}</td>
                  <td className="py-2">
                    <div className="flex flex-wrap gap-x-4">
                      <Link
                        to={`/employees/${employee.id}`}
                        aria-label={`Edit ${employee.fullName}`}
                        className="text-teal-700 underline"
                      >
                        Edit
                      </Link>
                      {employee.isActive && <DeactivateAction id={employee.id} name={employee.fullName} />}
                    </div>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </>
  )
}
