import { Badge } from '@/components/ui/badge'

/** A completion's status. The default "Active" code stands out; every other status reads as quiet. */
export function StatusBadge({ code, name }: { code: string | null | undefined; name: string | null | undefined }) {
  if (!name) {
    return null
  }

  return <Badge variant={code === 'A' ? 'success' : 'neutral'}>{name}</Badge>
}
