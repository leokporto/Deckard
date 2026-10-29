import { PublicClientApplication } from '@azure/msal-browser'

export const apiScopes = [import.meta.env.VITE_API_SCOPE]

export const msal = new PublicClientApplication({
  auth: {
    clientId: import.meta.env.VITE_ENTRA_CLIENT_ID,
    authority: `https://login.microsoftonline.com/${import.meta.env.VITE_ENTRA_TENANT_ID}`,
    redirectUri: window.location.origin,
  },
  cache: { cacheLocation: 'sessionStorage' },
})

const requiredSettings = ['VITE_ENTRA_TENANT_ID', 'VITE_ENTRA_CLIENT_ID', 'VITE_API_SCOPE'] as const

/**
 * Completes a pending redirect and makes sure there is a signed-in account.
 * Returns false when a login redirect was started (the page is about to navigate away).
 */
export async function ensureSignedIn(): Promise<boolean> {
  const missing = requiredSettings.filter((name) => !import.meta.env[name])
  if (missing.length > 0) {
    throw new Error(`Configuração ausente em web/src/.env.local: ${missing.join(', ')}. Reinicie o npm run dev depois de ajustar.`)
  }

  await msal.initialize()
  const result = await msal.handleRedirectPromise()
  const account = result?.account ?? msal.getActiveAccount() ?? msal.getAllAccounts()[0]
  if (!account) {
    await msal.loginRedirect({ scopes: apiScopes })
    return false
  }
  msal.setActiveAccount(account)
  return true
}
