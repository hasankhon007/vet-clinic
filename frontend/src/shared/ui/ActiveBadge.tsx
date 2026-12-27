import { Badge } from './Badge'

export function ActiveBadge({ isActive }: { isActive: boolean }) {
  return (
    <Badge className={isActive ? 'bg-status-paid-soft text-status-paid' : 'bg-status-scheduled-soft text-status-scheduled'}>
      {isActive ? 'Active' : 'Inactive'}
    </Badge>
  )
}
