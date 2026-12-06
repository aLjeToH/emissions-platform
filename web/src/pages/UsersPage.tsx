import {
  Alert,
  Checkbox,
  LinearProgress,
  Paper,
  Table,
  TableBody,
  TableCell,
  TableHead,
  TablePagination,
  TableRow,
  TextField,
  Typography,
} from '@mui/material'
import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { api, problemTitle, unwrap, type Schemas } from '../api/client'
import { useAuth, type Role } from '../auth/AuthContext'
import { useDebounced } from '../hooks/useDebounced'
import { formatDateTime } from '../format'
import i18n from '../i18n'

const allRoles: Role[] = ['Analyst', 'Admin']
const pageSize = 25

/** The API explains a refused role change in English; the UI says it in the UI language. */
function roleChangeError(status: number, error: unknown): string {
  if (status === 422) {
    return problemTitle(error).startsWith('You cannot')
      ? i18n.t('users.ownAdmin')
      : i18n.t('users.lastAdmin')
  }
  return problemTitle(error, i18n.t('users.changeFailed'))
}

export function UsersPage() {
  const { t } = useTranslation()
  const queryClient = useQueryClient()
  const { user: me } = useAuth()
  const [search, setSearch] = useState('')
  const debouncedSearch = useDebounced(search)
  const [page, setPage] = useState(1)

  const users = useQuery({
    queryKey: ['users', debouncedSearch, page],
    queryFn: () =>
      unwrap(api.GET('/api/v1/users', { params: { query: { Search: debouncedSearch || undefined, Page: page, PageSize: pageSize } } })),
    placeholderData: keepPreviousData,
  })

  const setRoles = useMutation({
    mutationFn: async ({ user, roles }: { user: Schemas['UserDto']; roles: string[] }) => {
      const { data, error, response } = await api.PUT('/api/v1/users/{id}/roles', {
        params: { path: { id: user.id ?? '' } },
        body: { roles },
      })
      if (!data) throw new Error(roleChangeError(response.status, error))
      return data
    },
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['users'] }),
  })

  const toggleRole = (user: Schemas['UserDto'], role: Role, on: boolean) => {
    const current = user.roles ?? []
    setRoles.mutate({ user, roles: on ? [...current, role] : current.filter((r) => r !== role) })
  }

  return (
    <>
      <Typography variant="h4" gutterBottom>
        {t('users.title')}
      </Typography>
      <Typography color="text.secondary" sx={{ mb: 2 }}>
        {t('users.hint')}
      </Typography>
      <TextField
        label={t('users.search')}
        value={search}
        onChange={(e) => {
          setSearch(e.target.value)
          setPage(1)
        }}
        sx={{ mb: 2, minWidth: 280 }}
      />
      {setRoles.error && (
        <Alert severity="warning" sx={{ mb: 2 }} onClose={() => setRoles.reset()}>
          {setRoles.error.message}
        </Alert>
      )}
      {users.error && <Alert severity="error">{users.error.message}</Alert>}

      <Paper>
        {(users.isFetching || setRoles.isPending) && <LinearProgress />}
        <Table size="small">
          <TableHead>
            <TableRow>
              <TableCell>E-mail</TableCell>
              {allRoles.map((role) => (
                <TableCell key={role} align="center">
                  {role}
                </TableCell>
              ))}
              <TableCell>{t('users.registered')}</TableCell>
              <TableCell>{t('users.lockedUntil')}</TableCell>
            </TableRow>
          </TableHead>
          <TableBody>
            {(users.data?.items ?? []).map((u) => (
              <TableRow key={u.id} hover>
                <TableCell>
                  {u.email}
                  {u.id === me?.id && t('users.you')}
                </TableCell>
                {allRoles.map((role) => (
                  <TableCell key={role} align="center">
                    <Checkbox
                      checked={(u.roles ?? []).includes(role)}
                      disabled={setRoles.isPending}
                      onChange={(_, on) => toggleRole(u, role, on)}
                      slotProps={{ input: { 'aria-label': `${role}: ${u.email}` } }}
                    />
                  </TableCell>
                ))}
                <TableCell>{formatDateTime(u.createdAt)}</TableCell>
                <TableCell>{formatDateTime(u.lockedUntil)}</TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
        <TablePagination
          component="div"
          count={users.data?.totalCount ?? 0}
          page={page - 1}
          rowsPerPage={pageSize}
          rowsPerPageOptions={[pageSize]}
          onPageChange={(_, p) => setPage(p + 1)}
          labelDisplayedRows={({ from, to, count }) => t('common.displayedRows', { from, to, count })}
        />
      </Paper>
    </>
  )
}
