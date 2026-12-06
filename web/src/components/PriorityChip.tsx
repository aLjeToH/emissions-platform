import { Chip } from '@mui/material'
import type { Schemas } from '../api/client'

/** Priority of a conclusion: color from the API plus the text, so it is never color alone. */
export function PriorityChip({ priority, onClick }: { priority?: Schemas['PriorityDto']; onClick?: () => void }) {
  if (!priority) return null
  return (
    <Chip
      size="small"
      label={`${priority.rank}. ${priority.nameUa ?? priority.code}`}
      onClick={onClick}
      sx={{ bgcolor: priority.color ?? undefined, color: '#fff', fontWeight: 500 }}
    />
  )
}
