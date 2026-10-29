import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import { Button } from '@/components/ui/button'
import { admin, createTestQueryClient, renderWithProviders, viewer } from '@/test/render'
import { NoAccessPage } from './NoAccessPage'
import { RequireAdmin } from './RequireAdmin'

describe('NoAccessPage', () => {
  it('shows the account name and username', () => {
    renderWithProviders(<NoAccessPage me={{ name: 'Maria Silva', username: 'maria@spin' }} />)

    expect(screen.getByText('Maria Silva')).toBeInTheDocument()
    expect(screen.getByText('maria@spin')).toBeInTheDocument()
  })
})

describe('RequireAdmin', () => {
  it('keeps the action enabled for Admin', () => {
    renderWithProviders(
      <RequireAdmin>
        <Button>Novo ativo</Button>
      </RequireAdmin>,
      createTestQueryClient(admin),
    )

    expect(screen.getByRole('button', { name: 'Novo ativo' })).toBeEnabled()
  })

  it('disables the action for Viewer and explains why', async () => {
    renderWithProviders(
      <RequireAdmin>
        <Button>Novo ativo</Button>
      </RequireAdmin>,
      createTestQueryClient(viewer),
    )

    const button = screen.getByRole('button', { name: 'Novo ativo' })
    expect(button).toBeDisabled()

    await userEvent.hover(button.parentElement!)
    expect(await screen.findByRole('tooltip')).toHaveTextContent('Requer o papel Admin')
  })
})
