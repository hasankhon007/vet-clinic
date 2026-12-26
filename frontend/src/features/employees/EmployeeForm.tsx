import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useState, type SubmitEvent } from 'react'
import { Link, useNavigate } from 'react-router'
import { ApiError } from '../../shared/api/ApiError'
import { Button } from '../../shared/ui/Button'
import { ErrorMessage } from '../../shared/ui/ErrorMessage'
import { SelectField } from '../../shared/ui/SelectField'
import { TextField } from '../../shared/ui/TextField'
import { roleNames } from '../layout/roleNames'
import { createEmployee, employeesKey, updateEmployee, type Employee, type EmployeeRole } from './api'

const roles: readonly EmployeeRole[] = ['Veterinarian', 'Administrator']

/** Creates an employee, or edits the given one. Only the name and specialization of an existing one can change. */
export function EmployeeForm({ employee }: { employee?: Employee }) {
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const [fullName, setFullName] = useState(employee?.fullName ?? '')
  const [role, setRole] = useState<EmployeeRole>(employee?.role ?? 'Veterinarian')
  const [specialization, setSpecialization] = useState(employee?.specialization ?? '')
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')

  const save = useMutation({
    mutationFn: () => {
      const changes = { fullName, specialization: role === 'Veterinarian' ? specialization || null : null }
      return employee ? updateEmployee(employee.id, changes) : createEmployee({ ...changes, role, email, password })
    },
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: employeesKey })
      await navigate('/employees')
    },
  })

  const fieldErrors = save.error instanceof ApiError ? save.error.fieldErrors : {}
  const hasFieldErrors = Object.keys(fieldErrors).length > 0

  function submit(event: SubmitEvent<HTMLFormElement>) {
    event.preventDefault()
    save.mutate()
  }

  return (
    // noValidate: the server validates, and its messages are shown next to the fields.
    <form noValidate onSubmit={submit} className="mt-4 flex max-w-md flex-col gap-4">
      {save.error && !hasFieldErrors && <ErrorMessage message={save.error.message} />}

      <TextField
        label="Full name"
        value={fullName}
        onChange={(event) => setFullName(event.target.value)}
        errors={fieldErrors.fullName}
      />
      {employee ? (
        <dl className="grid grid-cols-[auto_1fr] gap-x-4 gap-y-1">
          <dt className="text-slate-600">Role</dt>
          <dd>{roleNames[employee.role]}</dd>
          <dt className="text-slate-600">Email</dt>
          <dd>{employee.email}</dd>
        </dl>
      ) : (
        <SelectField
          label="Role"
          value={role}
          onChange={(event) => setRole(roles.find((option) => option === event.target.value) ?? role)}
          errors={fieldErrors.role}
        >
          {roles.map((option) => (
            <option key={option} value={option}>
              {roleNames[option]}
            </option>
          ))}
        </SelectField>
      )}
      {role === 'Veterinarian' && (
        <TextField
          label="Specialization (optional)"
          value={specialization}
          onChange={(event) => setSpecialization(event.target.value)}
          errors={fieldErrors.specialization}
        />
      )}
      {!employee && (
        <>
          <TextField
            label="Email"
            type="email"
            autoComplete="off"
            value={email}
            onChange={(event) => setEmail(event.target.value)}
            errors={fieldErrors.email}
          />
          <TextField
            label="Initial password"
            type="password"
            autoComplete="new-password"
            value={password}
            onChange={(event) => setPassword(event.target.value)}
            errors={fieldErrors.password}
          />
        </>
      )}

      <div className="flex items-center gap-4">
        <Button type="submit" disabled={save.isPending}>
          {save.isPending ? 'Saving…' : 'Save'}
        </Button>
        <Link to="/employees" className="text-teal-700 underline">
          Cancel
        </Link>
      </div>
    </form>
  )
}
