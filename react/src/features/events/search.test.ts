import { describe, expect, it } from 'vitest'
import { parseEventsSearch } from './search'

describe('the Events page address', () => {
  it('opens on the wells that are down now', () => {
    expect(parseEventsSearch({})).toEqual({ view: 0, page: 0 })
  })

  it('keeps what it recognises and drops the rest', () => {
    expect(parseEventsSearch({ view: 2, category: 1, reasonId: 'r', leaseId: 'l', routeId: 'x', from: '2026-11-01', to: '2026-11-30', page: 3, junk: 1 })).toEqual({
      view: 2, category: 1, reasonId: 'r', leaseId: 'l', routeId: 'x', from: '2026-11-01', to: '2026-11-30', page: 3,
    })
    expect(parseEventsSearch({ view: 9, category: 7, from: 'soon', to: '2026-02-30', page: -1, reasonId: '' })).toEqual({ view: 0, page: 0 })
    // Dates only mean something when every event is listed.
    expect(parseEventsSearch({ view: 1, from: '2026-11-01' })).toEqual({ view: 1, page: 0 })
  })
})
