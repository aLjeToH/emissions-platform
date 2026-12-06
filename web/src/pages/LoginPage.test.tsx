import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router'
import { describe, expect, it, vi } from 'vitest'
import { LoginPage } from './LoginPage'

const login = vi.fn<(email: string, password: string) => Promise<string | null>>()

vi.mock('../auth/AuthContext', () => ({
  useAuth: () => ({ status: 'signedOut', login }),
}))

function renderPage() {
  return render(
    <MemoryRouter>
      <LoginPage />
    </MemoryRouter>,
  )
}

describe('LoginPage', () => {
  it('validates the fields before calling the API', async () => {
    renderPage()

    await userEvent.click(screen.getByRole('button', { name: 'Увійти' }))

    expect(screen.getByText('Введіть коректний e-mail.')).toBeInTheDocument()
    expect(screen.getByText('Введіть пароль.')).toBeInTheDocument()
    expect(login).not.toHaveBeenCalled()
  })

  it('shows the error returned by the API', async () => {
    login.mockResolvedValueOnce('Невірний e-mail або пароль.')
    renderPage()

    await userEvent.type(screen.getByLabelText('E-mail'), 'analyst@demo.local')
    await userEvent.type(screen.getByLabelText('Пароль'), 'wrong')
    await userEvent.click(screen.getByRole('button', { name: 'Увійти' }))

    expect(login).toHaveBeenCalledWith('analyst@demo.local', 'wrong')
    expect(await screen.findByText('Невірний e-mail або пароль.')).toBeInTheDocument()
  })
})
