import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { useNavigate } from 'react-router'
import { ApiError } from '../../shared/api/ApiError'
import { Fact, Facts } from '../../shared/ui/Facts'
import { FieldGroup } from '../../shared/ui/FieldGroup'
import { FormCard } from '../../shared/ui/FormCard'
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

  return (
    <FormCard onSubmit={() => save.mutate()} error={save.error} isPending={save.isPending} cancelTo="/employees">
      <FieldGroup title="Employee">
        <div className="sm:col-span-2">
          <TextField
            label="Full name"
            value={fullName}
            onChange={(event) => setFullName(event.target.value)}
            errors={fieldErrors.fullName}
          />
        </div>
        {!employee && (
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
      </FieldGroup>
      {employee ? (
        <Facts className="border-t border-line pt-4 sm:grid-cols-2">
          <Fact label="Role">{roleNames[employee.role]}</Fact>
          <Fact label="Email">{employee.email}</Fact>
        </Facts>
      ) : (
        <FieldGroup title="Account">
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
        </FieldGroup>
      )}
    </FormCard>
  )
}
