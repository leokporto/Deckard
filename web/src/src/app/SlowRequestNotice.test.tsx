import { useMutation, useQuery } from '@tanstack/react-query'
import { act, screen } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { renderWithProviders } from '@/test/render'
import { SlowRequestNotice, slowRequestMessage } from './SlowRequestNotice'

function PendingQuery({ promise }: { promise: Promise<string> }) {
  useQuery({ queryKey: ['slow'], queryFn: () => promise })
  return null
}

function PendingSync({ promise }: { promise: Promise<string> }) {
  const sync = useMutation({ mutationKey: ['sync-entra'], mutationFn: () => promise })
  return (
    <button type="button" onClick={() => sync.mutate()}>
      Sincronizar
    </button>
  )
}

function deferred() {
  let resolve: (value: string) => void = () => {}
  const promise = new Promise<string>((r) => {
    resolve = r
  })
  return { promise, resolve }
}

describe('SlowRequestNotice (FR-033)', () => {
  beforeEach(() => vi.useFakeTimers())
  afterEach(() => vi.useRealTimers())

  it('appears after 5 s of a pending request and disappears when it settles', async () => {
    const { promise, resolve } = deferred()
    renderWithProviders(
      <>
        <SlowRequestNotice />
        <PendingQuery promise={promise} />
      </>,
    )

    await act(() => vi.advanceTimersByTimeAsync(4000))
    expect(screen.queryByText(slowRequestMessage)).not.toBeInTheDocument()

    await act(() => vi.advanceTimersByTimeAsync(1000))
    expect(screen.getByText(slowRequestMessage)).toBeInTheDocument()

    await act(async () => {
      resolve('ok')
      await vi.advanceTimersByTimeAsync(10)
    })
    expect(screen.queryByText(slowRequestMessage)).not.toBeInTheDocument()
  })

  it('ignores the Entra ID sync', async () => {
    const { promise } = deferred()
    renderWithProviders(
      <>
        <SlowRequestNotice />
        <PendingSync promise={promise} />
      </>,
    )

    act(() => screen.getByRole('button', { name: 'Sincronizar' }).click())
    await act(() => vi.advanceTimersByTimeAsync(6000))

    expect(screen.queryByText(slowRequestMessage)).not.toBeInTheDocument()
  })
})
