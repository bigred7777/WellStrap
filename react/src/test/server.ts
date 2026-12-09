import { http, HttpResponse } from 'msw'
import { setupServer } from 'msw/node'

/**
 * The fake API. Tests add the responses they need with `server.use(...)`.
 *
 * One answer is given by default: several pages ask what the signed-in user is limited to, and unless
 * a test says otherwise, they are not limited.
 */
export const server = setupServer(
  http.get('*/api/app/user-access/mine', () => HttpResponse.json({ isLimited: false, assigned: [] })),
)
