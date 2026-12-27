import { useQueryClient } from '@tanstack/react-query'
import { useEffect, type ReactNode } from 'react'
import { Route, Routes } from 'react-router'
import { AppointmentListPage } from './features/appointments/AppointmentListPage'
import { AppointmentPage } from './features/appointments/AppointmentPage'
import { EditAppointmentPage } from './features/appointments/EditAppointmentPage'
import { NewAppointmentPage } from './features/appointments/NewAppointmentPage'
import { RequireRole } from './features/auth/RequireRole'
import { RequireSession } from './features/auth/RequireSession'
import { SignInPage } from './features/auth/SignInPage'
import { EditMedicationPage } from './features/catalog/EditMedicationPage'
import { EditServicePage } from './features/catalog/EditServicePage'
import { MedicationListPage } from './features/catalog/MedicationListPage'
import { NewMedicationPage } from './features/catalog/NewMedicationPage'
import { NewServicePage } from './features/catalog/NewServicePage'
import { ServiceListPage } from './features/catalog/ServiceListPage'
import { EditEmployeePage } from './features/employees/EditEmployeePage'
import { EmployeeListPage } from './features/employees/EmployeeListPage'
import { NewEmployeePage } from './features/employees/NewEmployeePage'
import { HomePage } from './features/layout/HomePage'
import { NotFoundPage } from './features/layout/NotFoundPage'
import { pages } from './features/layout/pages'
import { EditOwnerPage } from './features/owners/EditOwnerPage'
import { NewOwnerPage } from './features/owners/NewOwnerPage'
import { OwnerDetailPage } from './features/owners/OwnerDetailPage'
import { OwnerListPage } from './features/owners/OwnerListPage'
import { EditPetPage } from './features/pets/EditPetPage'
import { NewPetPage } from './features/pets/NewPetPage'
import { PetDetailPage } from './features/pets/PetDetailPage'
import { PetListPage } from './features/pets/PetListPage'
import { MyAppointmentPage } from './features/portal/MyAppointmentPage'
import { MyAppointmentsPage } from './features/portal/MyAppointmentsPage'
import { MyPaymentsPage } from './features/portal/MyPaymentsPage'
import { MyPetPage } from './features/portal/MyPetPage'
import { MyPetsPage } from './features/portal/MyPetsPage'
import { MyProfilePage } from './features/portal/MyProfilePage'
import { getToken, subscribeToSession } from './shared/api/session'
import { useKeepFocus } from './shared/useKeepFocus'

// The pages of the navigation, by their path.
const pageElements: Record<string, ReactNode> = {
  '/appointments': <AppointmentListPage />,
  '/owners': <OwnerListPage />,
  '/pets': <PetListPage />,
  '/employees': <EmployeeListPage />,
  '/services': <ServiceListPage />,
  '/medications': <MedicationListPage />,
  '/my/profile': <MyProfilePage />,
  '/my/pets': <MyPetsPage />,
  '/my/appointments': <MyAppointmentsPage />,
  '/my/payments': <MyPaymentsPage />,
}

export default function App() {
  const queryClient = useQueryClient()
  useKeepFocus()

  // Data loaded for one user must not be shown to the next one.
  useEffect(
    () =>
      subscribeToSession(() => {
        if (!getToken()) {
          queryClient.clear()
        }
      }),
    [queryClient],
  )

  return (
    <Routes>
      <Route path="/sign-in" element={<SignInPage />} />
      <Route element={<RequireSession />}>
        <Route index element={<HomePage />} />
        {pages.map((page) => (
          <Route
            key={page.path}
            path={page.path}
            element={
              <RequireRole roles={page.roles}>
                {pageElements[page.path]}
              </RequireRole>
            }
          />
        ))}
        <Route
          path="/appointments/new"
          element={
            <RequireRole roles={['Administrator']}>
              <NewAppointmentPage />
            </RequireRole>
          }
        />
        <Route
          path="/appointments/:id"
          element={
            <RequireRole roles={['Administrator', 'Veterinarian']}>
              <AppointmentPage />
            </RequireRole>
          }
        />
        <Route
          path="/appointments/:id/edit"
          element={
            <RequireRole roles={['Administrator']}>
              <EditAppointmentPage />
            </RequireRole>
          }
        />
        <Route
          path="/employees/new"
          element={
            <RequireRole roles={['Administrator']}>
              <NewEmployeePage />
            </RequireRole>
          }
        />
        <Route
          path="/employees/:id"
          element={
            <RequireRole roles={['Administrator']}>
              <EditEmployeePage />
            </RequireRole>
          }
        />
        <Route
          path="/owners/new"
          element={
            <RequireRole roles={['Administrator']}>
              <NewOwnerPage />
            </RequireRole>
          }
        />
        <Route
          path="/owners/:id"
          element={
            <RequireRole roles={['Administrator', 'Veterinarian']}>
              <OwnerDetailPage />
            </RequireRole>
          }
        />
        <Route
          path="/owners/:id/edit"
          element={
            <RequireRole roles={['Administrator']}>
              <EditOwnerPage />
            </RequireRole>
          }
        />
        <Route
          path="/owners/:id/pets/new"
          element={
            <RequireRole roles={['Administrator']}>
              <NewPetPage />
            </RequireRole>
          }
        />
        <Route
          path="/pets/:id"
          element={
            <RequireRole roles={['Administrator', 'Veterinarian']}>
              <PetDetailPage />
            </RequireRole>
          }
        />
        <Route
          path="/pets/:id/edit"
          element={
            <RequireRole roles={['Administrator']}>
              <EditPetPage />
            </RequireRole>
          }
        />
        <Route
          path="/services/new"
          element={
            <RequireRole roles={['Administrator']}>
              <NewServicePage />
            </RequireRole>
          }
        />
        <Route
          path="/services/:id/edit"
          element={
            <RequireRole roles={['Administrator']}>
              <EditServicePage />
            </RequireRole>
          }
        />
        <Route
          path="/medications/new"
          element={
            <RequireRole roles={['Administrator']}>
              <NewMedicationPage />
            </RequireRole>
          }
        />
        <Route
          path="/medications/:id/edit"
          element={
            <RequireRole roles={['Administrator']}>
              <EditMedicationPage />
            </RequireRole>
          }
        />
        <Route
          path="/my/pets/:id"
          element={
            <RequireRole roles={['PetOwner']}>
              <MyPetPage />
            </RequireRole>
          }
        />
        <Route
          path="/my/appointments/:id"
          element={
            <RequireRole roles={['PetOwner']}>
              <MyAppointmentPage />
            </RequireRole>
          }
        />
        <Route path="*" element={<NotFoundPage />} />
      </Route>
    </Routes>
  )
}
