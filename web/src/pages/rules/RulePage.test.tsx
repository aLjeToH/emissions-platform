import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter, Route, Routes } from 'react-router'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { RulePage } from './RulePage'

const get = vi.fn()
const put = vi.fn()

vi.mock('../../api/client', async (importOriginal) => ({
  ...(await importOriginal<typeof import('../../api/client')>()),
  api: {
    GET: (...args: unknown[]) => get(...args),
    PUT: (...args: unknown[]) => put(...args),
    PATCH: vi.fn(),
  },
}))

const expertRule = {
  id: 7,
  code: 'A02',
  type: 'BASE',
  knowledgeSource: 'EXPERT',
  category: 'TREND',
  descriptionUa: 'Старий опис',
  priorityRank: 3,
  confidence: 0.9,
  isActive: true,
  isEditable: true,
  conditions: [{ no: 1, factCode: 'TREND_LEVEL', operator: '=', value: 'INCREASE' }],
  rowVersion: 'AAAAAAAAB9E=',
}

function renderPage() {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  render(
    <QueryClientProvider client={client}>
      <MemoryRouter initialEntries={['/rules/7']}>
        <Routes>
          <Route path="/rules/:id" element={<RulePage />} />
        </Routes>
      </MemoryRouter>
    </QueryClientProvider>,
  )
}

describe('RulePage', () => {
  beforeEach(() => {
    get.mockReset()
    put.mockReset()
    get.mockResolvedValue({ data: expertRule })
  })

  it('sends the row version and shows the conflict when someone else saved first', async () => {
    put.mockResolvedValue({ data: undefined, error: { title: 'Conflict' }, response: { status: 409 } })
    renderPage()

    const description = await screen.findByLabelText('Опис')
    await userEvent.clear(description)
    await userEvent.type(description, 'Новий опис')
    await userEvent.click(screen.getByRole('button', { name: 'Зберегти' }))

    expect(put.mock.calls[0][1].body).toMatchObject({ descriptionUa: 'Новий опис', rowVersion: 'AAAAAAAAB9E=' })
    expect(await screen.findByText(/змінив інший користувач/)).toBeInTheDocument()
    // The user's text stays in the form, so it is not lost before the reload.
    expect(screen.getByLabelText('Опис')).toHaveValue('Новий опис')

    get.mockResolvedValue({ data: { ...expertRule, descriptionUa: 'Опис колеги', rowVersion: 'AAAAAAAAB9I=' } })
    await userEvent.click(screen.getByRole('button', { name: 'Завантажити актуальну версію' }))
    expect(await screen.findByDisplayValue('Опис колеги')).toBeInTheDocument()
  })

  it('lists the validation errors of a 400 answer', async () => {
    put.mockResolvedValue({
      data: undefined,
      error: { title: 'Validation', errors: { 'Conditions[0].Value': ['Value must not be empty.'] } },
      response: { status: 400 },
    })
    renderPage()

    await userEvent.click(await screen.findByRole('button', { name: 'Зберегти' }))

    expect(await screen.findByText('Conditions[0].Value: Value must not be empty.')).toBeInTheDocument()
  })

  it('shows rules from data mining as read-only', async () => {
    get.mockResolvedValue({ data: { ...expertRule, code: 'DT006', knowledgeSource: 'DATA_MINING', isEditable: false } })
    renderPage()

    expect(await screen.findByText(/можна тільки вмикати й вимикати/)).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Зберегти' })).not.toBeInTheDocument()
  })
})
