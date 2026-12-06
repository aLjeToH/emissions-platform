import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { missingPasswordRules } from './passwordRules'
import { RegisterPage } from './RegisterPage'

const post = vi.fn()
const login = vi.fn()

vi.mock('../api/client', () => ({ api: { POST: (...args: unknown[]) => post(...args) } }))
vi.mock('../auth/AuthContext', () => ({ useAuth: () => ({ status: 'signedOut', login }) }))

async function fillForm(password: string, confirm = password) {
  render(
    <MemoryRouter>
      <RegisterPage />
    </MemoryRouter>,
  )
  await userEvent.type(screen.getByLabelText('E-mail'), 'new@example.test')
  await userEvent.type(screen.getByLabelText('Пароль'), password)
  await userEvent.type(screen.getByLabelText('Повторіть пароль'), confirm)
  await userEvent.click(screen.getByRole('button', { name: 'Зареєструватися' }))
}

describe('RegisterPage', () => {
  beforeEach(() => {
    post.mockReset()
    login.mockReset()
  })

  it('checks the password policy before calling the API', async () => {
    await fillForm('password')

    expect(screen.getByText(/Потрібно: велика латинська літера, цифра, спецсимвол/)).toBeInTheDocument()
    expect(post).not.toHaveBeenCalled()
  })

  it('registers and logs in', async () => {
    post.mockResolvedValue({ response: { status: 201 } })
    login.mockResolvedValue(null)

    await fillForm('Strong-Pass1')

    expect(post).toHaveBeenCalledWith('/api/v1/auth/register', { body: { email: 'new@example.test', password: 'Strong-Pass1' } })
    expect(login).toHaveBeenCalledWith('new@example.test', 'Strong-Pass1')
  })

  it('explains a taken e-mail', async () => {
    post.mockResolvedValue({ response: { status: 409 } })

    await fillForm('Strong-Pass1')

    expect(await screen.findByText('Користувач з таким e-mail уже існує.')).toBeInTheDocument()
    expect(login).not.toHaveBeenCalled()
  })
})

describe('password rules', () => {
  it('match the server policy', () => {
    expect(missingPasswordRules('Demo-Tests-2026!x')).toEqual([])
    expect(missingPasswordRules('short1!')).toContain('щонайменше 8 символів')
  })
})
