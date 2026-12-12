import '@testing-library/jest-dom/vitest'
import { cleanup } from '@testing-library/react'
import { afterAll, afterEach, beforeAll } from 'vitest'
import { setTenantZone } from '@/lib/tenantTime'
import { server } from './server'

// A request no test has declared is a mistake in the test, so it fails loudly.
beforeAll(() => server.listen({ onUnhandledFrame: 'error' }))
afterEach(() => {
  cleanup()
  server.resetHandlers()
  // The tenant's zone is held for the whole app, so one test's must not reach the next.
  setTenantZone(null)
})
afterAll(() => server.close())

// The router scrolls to the top on navigation; the test browser has no scrolling.
window.scrollTo = () => {}
