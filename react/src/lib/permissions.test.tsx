import { screen, waitFor } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { renderHookWithProviders, renderWithProviders } from '@/test/render'
import { IfGranted, usePermission } from './permissions'

describe('usePermission', () => {
  it('is true only for a granted policy', async () => {
    const { result } = renderHookWithProviders(() => [usePermission('A'), usePermission('B')], {
      grantedPolicies: { A: true },
    })

    await waitFor(() => expect(result.current).toEqual([true, false]))
  })

  it('is false while the configuration is still loading', () => {
    const { result } = renderHookWithProviders(() => usePermission('A'), { grantedPolicies: { A: true } })

    expect(result.current).toBe(false)
  })

  it('is false for a policy explicitly set to false', async () => {
    const { result } = renderHookWithProviders(() => [usePermission('A'), usePermission('B')], {
      grantedPolicies: { A: false, B: true },
    })

    await waitFor(() => expect(result.current).toEqual([false, true]))
  })
})

describe('IfGranted', () => {
  it('shows its content only with the permission', async () => {
    renderWithProviders(
      <>
        <IfGranted permission="Can.See">
          <p>visible</p>
        </IfGranted>
        <IfGranted permission="Cannot.See">
          <p>hidden</p>
        </IfGranted>
      </>,
      { grantedPolicies: { 'Can.See': true } },
    )

    expect(await screen.findByText('visible')).toBeInTheDocument()
    expect(screen.queryByText('hidden')).not.toBeInTheDocument()
  })
})
