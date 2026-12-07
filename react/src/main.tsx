import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { RouterProvider } from '@tanstack/react-router'
import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import { Toaster } from 'sonner'
import { ApiError } from '@/lib/api/client'
import { OidcSessionProvider } from '@/lib/auth/oidc'
import { router } from '@/routes/router'
import './styles/app.css'

const queryClient = new QueryClient({
  defaultOptions: {
    queries: {
      // A request the server refused will be refused again; only network failures are retried.
      retry: (failureCount, error) => !(error instanceof ApiError) && failureCount < 2,
      refetchOnWindowFocus: false,
    },
  },
})

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <QueryClientProvider client={queryClient}>
      <OidcSessionProvider>
        <RouterProvider router={router} />
        <Toaster position="top-right" richColors />
      </OidcSessionProvider>
    </QueryClientProvider>
  </StrictMode>,
)
