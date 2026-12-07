import { useEffect, type ReactNode } from 'react'
import { useSession } from './session'

/** Shows its content to a signed-in user. Anyone else is sent to the sign-in page. */
export function RequireAuth({ children }: { children: ReactNode }) {
  const { isLoading, isAuthenticated, signIn } = useSession()
  const mustSignIn = !isLoading && !isAuthenticated

  useEffect(() => {
    if (mustSignIn) {
      signIn()
    }
  }, [mustSignIn, signIn])

  if (!isAuthenticated) {
    return (
      <p role="status" className="p-8 text-center text-sm text-slate-500">
        {isLoading ? 'Loading…' : 'Taking you to sign in…'}
      </p>
    )
  }

  return <>{children}</>
}
