import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import { MsalProvider } from '@azure/msal-react'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { RouterProvider } from 'react-router-dom'
import './index.css'
import { ensureSignedIn, msal } from '@/app/auth'
import { router } from '@/app/router'
import { StartupError } from '@/app/StartupError'
import { ApiError } from '@/lib/api'
import { initTheme } from '@/lib/theme'

// The system theme from the very first frame: sign-in redirect, "Entrando…" and startup errors (research R6).
initTheme()

const queryClient = new QueryClient({
  defaultOptions: {
    queries: {
      // The API already retried; 4xx and 503 will not get better by retrying here.
      retry: (failureCount, error) => !(error instanceof ApiError && (error.status < 500 || error.status === 503)) && failureCount < 1,
      refetchOnWindowFocus: false,
    },
  },
})

const root = createRoot(document.getElementById('root')!)

try {
  if (await ensureSignedIn()) {
    root.render(
      <StrictMode>
        <MsalProvider instance={msal}>
          <QueryClientProvider client={queryClient}>
            <RouterProvider router={router} />
          </QueryClientProvider>
        </MsalProvider>
      </StrictMode>,
    )
  }
} catch (error) {
  // Without this, an MSAL error on the redirect back leaves the page blank.
  console.error(error)
  root.render(<StartupError error={error} />)
}
