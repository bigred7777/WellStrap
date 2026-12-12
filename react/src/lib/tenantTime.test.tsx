import { screen, waitFor } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { thisMonth } from '@/features/production/month'
import { nowLocal } from '@/features/wells/events/format'
import { todayIso } from '@/features/wells/format'
import { useAppConfig } from '@/lib/api/appConfig'
import { renderWithProviders } from '@/test/render'
import { setTenantZone, tenantNow, tenantZone, zoneLabel } from './tenantTime'

function deviceClock(utc: string) {
  vi.useFakeTimers({ toFake: ['Date'] })
  vi.setSystemTime(new Date(utc))
}

describe('the tenant\'s today and now', () => {
  beforeEach(() => deviceClock('2026-12-12T03:12:00Z'))
  afterEach(() => vi.useRealTimers())

  it('is the day and time in the tenant\'s zone when the device is a day ahead', () => {
    setTenantZone('America/Chicago')

    expect(tenantNow()).toEqual({ date: '2026-12-11', time: '21:12' })
    expect(todayIso()).toBe('2026-12-11')
    expect(thisMonth()).toBe('2026-12')
    expect(nowLocal()).toEqual({ date: '2026-12-11', time: '21:12' })
  })

  it('is the day in the tenant\'s zone when the device is behind', () => {
    setTenantZone('Pacific/Auckland')

    expect(todayIso()).toBe('2026-12-12')
    expect(nowLocal()).toEqual({ date: '2026-12-12', time: '16:12' })
  })

  it('keeps last month until the month turns in the tenant\'s zone', () => {
    deviceClock('2026-12-01T03:00:00Z')
    setTenantZone('America/Chicago')

    expect(todayIso()).toBe('2026-11-30')
    expect(thisMonth()).toBe('2026-11')
  })

  it('writes midnight as 00, not 24', () => {
    deviceClock('2026-12-12T06:05:00Z')
    setTenantZone('America/Chicago')

    expect(tenantNow()).toEqual({ date: '2026-12-12', time: '00:05' })
  })

  it.each([null, undefined, '', 'Not/AZone'])('falls back to the device for %s, without throwing', (zone) => {
    setTenantZone(zone)
    const device = new Date()
    const two = (n: number) => String(n).padStart(2, '0')

    expect(tenantZone()).toBeNull()
    expect(todayIso()).toBe(`${device.getFullYear()}-${two(device.getMonth() + 1)}-${two(device.getDate())}`)
    expect(thisMonth()).toBe(`${device.getFullYear()}-${two(device.getMonth() + 1)}`)
    expect(nowLocal().time).toBe(`${two(device.getHours())}:${two(device.getMinutes())}`)
  })
})

describe('zoneLabel', () => {
  it('names the usual zones the way people say them', () => {
    expect(zoneLabel('America/New_York')).toBe('Eastern time (New York)')
    expect(zoneLabel('America/Chicago')).toBe('Central time (Chicago)')
    expect(zoneLabel('America/Denver')).toBe('Mountain time (Denver)')
    expect(zoneLabel('America/Phoenix')).toBe('Mountain time, no daylight saving (Phoenix)')
    expect(zoneLabel('America/Los_Angeles')).toBe('Pacific time (Los Angeles)')
    expect(zoneLabel('America/Anchorage')).toBe('Alaska time (Anchorage)')
    expect(zoneLabel('Pacific/Honolulu')).toBe('Hawaii time (Honolulu)')
  })

  it('gives any other zone by its name, and nothing for none', () => {
    expect(zoneLabel('America/Halifax')).toBe('America/Halifax')
    expect(zoneLabel(null)).toBe('')
  })
})

describe('the application configuration', () => {
  function Probe() {
    const config = useAppConfig()
    return <p>{config.data ? `loaded ${config.data.currentTenant.name}` : 'loading'}</p>
  }

  it('sets the zone when it loads, and the next tenant\'s replaces it', async () => {
    const first = renderWithProviders(<Probe />, { timeZone: 'America/Denver' })
    await screen.findByText(/loaded/)
    expect(tenantZone()).toBe('America/Denver')
    first.unmount()

    renderWithProviders(<Probe />, { timeZone: 'America/Chicago' })
    await waitFor(() => expect(tenantZone()).toBe('America/Chicago'))
  })

  it('clears the zone when the configuration names none', async () => {
    setTenantZone('America/Denver')
    renderWithProviders(<Probe />)
    await screen.findByText(/loaded/)
    expect(tenantZone()).toBeNull()
  })

  it('starts each test with no zone', () => {
    expect(tenantZone()).toBeNull()
  })
})
