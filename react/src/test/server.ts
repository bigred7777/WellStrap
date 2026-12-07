import { setupServer } from 'msw/node'

/** The fake API. Tests add the responses they need with `server.use(...)`. */
export const server = setupServer()
