import { Chip } from '@mui/material'
import type { Schemas } from '../api/client'
import { useNames } from '../i18n/names'

/** Priority of a conclusion: color from the API plus the text, so it is never color alone. */
export function PriorityChip({ priority, onClick }: { priority?: Schemas['PriorityDto']; onClick?: () => void }) {
  const names = useNames()
  if (!priority) return null
  return (
    <Chip
      size="small"
      label={`${priority.rank}. ${names.priority(priority.rank, priority.nameUa ?? priority.code)}`}
      onClick={onClick}
      sx={{ bgcolor: priority.color ?? undefined, color: '#fff', fontWeight: 500 }}
    />
  )
}
