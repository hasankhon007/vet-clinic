import { LoadedOwner } from './LoadedOwner'
import { OwnerForm } from './OwnerForm'

export function EditOwnerPage() {
  return (
    <>
      <h1 className="text-2xl font-semibold">Edit owner</h1>
      <LoadedOwner>{(owner) => <OwnerForm key={owner.id} owner={owner} />}</LoadedOwner>
    </>
  )
}
