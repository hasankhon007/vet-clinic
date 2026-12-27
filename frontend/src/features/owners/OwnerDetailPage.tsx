import { Pencil } from 'lucide-react'
import { Link } from 'react-router'
import { DeleteAction } from '../../shared/ui/DeleteAction'
import { DeletedNotice } from '../../shared/ui/DeletedNotice'
import { Fact, Facts } from '../../shared/ui/Facts'
import { PageHeader } from '../../shared/ui/PageHeader'
import { Panel } from '../../shared/ui/Panel'
import { buttonClass } from '../../shared/ui/styles'
import { useCurrentUser } from '../auth/api'
import { petsKey } from '../pets/api'
import { OwnerPets } from '../pets/OwnerPets'
import { deleteOwner, ownersKey } from './api'
import { CreateLoginForm } from './CreateLoginForm'
import { LoadedOwner } from './LoadedOwner'

export function OwnerDetailPage() {
  const { data: user } = useCurrentUser()
  const isAdministrator = user?.role === 'Administrator'

  return (
    <LoadedOwner>
      {(owner) => (
        <>
          <PageHeader
            title={owner.fullName}
            actions={
              isAdministrator &&
              !owner.isDeleted && (
                <>
                  <Link to={`/owners/${owner.id}/edit`} className={buttonClass('secondary')}>
                    <Pencil aria-hidden="true" className="size-4" />
                    Edit
                  </Link>
                  <DeleteAction
                    key={owner.id}
                    title="Delete owner"
                    warning={`${owner.fullName} and all their pets will leave the lists and search, and a login of this owner stops working. Past appointments stay readable. This cannot be undone.`}
                    deleteRecord={() => deleteOwner(owner.id)}
                    queryKeys={[ownersKey, petsKey]}
                  />
                </>
              )
            }
          />
          {owner.isDeleted && <DeletedNotice message="This owner and their pets are deleted." />}
          <div className="mt-section grid items-start gap-section xl:grid-cols-[20rem_minmax(0,1fr)]">
            <div className="flex min-w-0 flex-col gap-section">
              <Panel id="owner-contact" title="Contact details and login">
                <Facts className="mt-3">
                  <Fact label="Phone">{owner.phone}</Fact>
                  <Fact label="Email">{owner.email ?? 'None'}</Fact>
                  <Fact label="Login">{owner.loginEmail ?? 'No login'}</Fact>
                </Facts>
              </Panel>
              {isAdministrator && !owner.isDeleted && !owner.loginEmail && (
                <CreateLoginForm key={`login-${owner.id}`} ownerId={owner.id} />
              )}
            </div>
            {!owner.isDeleted && <OwnerPets key={`pets-${owner.id}`} ownerId={owner.id} />}
          </div>
        </>
      )}
    </LoadedOwner>
  )
}
