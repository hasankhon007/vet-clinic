import { PageHeader } from '../../shared/ui/PageHeader'
import { LoadedOwner } from './LoadedOwner'
import { OwnerForm } from './OwnerForm'

export function EditOwnerPage() {
  return (
    <>
      <PageHeader title="Edit owner" />
      <LoadedOwner>{(owner) => <OwnerForm key={owner.id} owner={owner} />}</LoadedOwner>
    </>
  )
}
