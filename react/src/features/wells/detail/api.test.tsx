import { act, waitFor } from '@testing-library/react'
import { http, HttpResponse } from 'msw'
import { describe, expect, it } from 'vitest'
import { renderHookWithProviders } from '@/test/render'
import { server } from '@/test/server'
import { useDeleteCompletion } from '../api'
import { overview } from '../testData'
import { useDeleteRecord, useWellDetail } from './api'
import { wellDetail, wellDetailWith } from './testData'

describe('well detail cache', () => {
  it('reads the downhole records again after a change on the overview', async () => {
    // Deleting a completion deletes its strings and perforations with it.
    let reads = 0
    server.use(
      http.get('*/api/app/well-detail/well-1', () => {
        reads++
        return HttpResponse.json(reads === 1 ? wellDetail() : wellDetailWith((x) => (x.wellbores[0].completions = [])))
      }),
      http.delete('*/api/app/wells/well-1/completion/comp-1', () => HttpResponse.json(overview())),
    )
    const { result } = renderHookWithProviders(() => ({ detail: useWellDetail('well-1'), remove: useDeleteCompletion('well-1') }))
    await waitFor(() => expect(result.current.detail.data?.wellbores[0].completions).toHaveLength(1))

    await act(() => result.current.remove.mutateAsync('comp-1'))

    await waitFor(() => expect(result.current.detail.data?.wellbores[0].completions).toHaveLength(0))
    expect(reads).toBe(2)
  })

  it('shows the answer to a change at once and reads other dates again', async () => {
    const reads: string[] = []
    server.use(
      http.get('*/api/app/well-detail/well-1', ({ request }) => {
        reads.push(new URL(request.url).searchParams.get('asOf') ?? 'today')
        return HttpResponse.json(wellDetail())
      }),
      http.delete('*/api/app/well-detail/well-1/plug/plug-1', () => HttpResponse.json(wellDetailWith((x) => (x.wellbores[0].plugs = [])))),
    )
    const { result } = renderHookWithProviders(() => ({
      today: useWellDetail('well-1'),
      earlier: useWellDetail('well-1', '2015-01-01'),
      remove: useDeleteRecord('well-1', 'plug'),
    }))
    await waitFor(() => expect(result.current.earlier.data && result.current.today.data).toBeTruthy())
    expect(reads.sort()).toEqual(['2015-01-01', 'today'])

    await act(() => result.current.remove.mutateAsync('plug-1'))

    expect(result.current.today.data?.wellbores[0].plugs).toHaveLength(0)
    await waitFor(() => expect(reads).toHaveLength(3))
    expect(reads[2]).toBe('2015-01-01')
  })
})
