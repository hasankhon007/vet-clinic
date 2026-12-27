import { useQuery } from '@tanstack/react-query'
import { apiRequest } from '../../shared/api/client'

export type EmployeeRole = 'Administrator' | 'Veterinarian'

export interface Employee {
  id: string
  fullName: string
  role: EmployeeRole
  specialization: string | null
  email: string
  isActive: boolean
}

/** What can be changed after creation. */
export interface EmployeeChanges {
  fullName: string
  specialization: string | null
}

export interface NewEmployee extends EmployeeChanges {
  role: EmployeeRole
  email: string
  password: string
}

export const employeesKey = ['employees']

export function useEmployees() {
  return useQuery({
    queryKey: employeesKey,
    queryFn: ({ signal }) => apiRequest<Employee[]>('/api/employees', { signal }),
  })
}

export function useEmployee(id: string) {
  return useQuery({
    queryKey: [...employeesKey, id],
    queryFn: ({ signal }) => apiRequest<Employee>(`/api/employees/${encodeURIComponent(id)}`, { signal }),
    // The edit form takes its first values from this, so they must not come from an earlier visit.
    gcTime: 0,
  })
}

export function createEmployee(employee: NewEmployee): Promise<Employee> {
  return apiRequest('/api/employees', { method: 'POST', body: employee })
}

export function deactivateEmployee(id: string): Promise<Employee> {
  return apiRequest(`/api/employees/${encodeURIComponent(id)}/deactivate`, { method: 'POST' })
}

export function updateEmployee(id: string, changes: EmployeeChanges): Promise<Employee> {
  return apiRequest(`/api/employees/${encodeURIComponent(id)}`, { method: 'PUT', body: changes })
}
