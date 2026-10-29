import { Alert, AlertDescription, AlertTitle } from '@/components/ui/alert'

/**
 * Shown when sign-in cannot even start (missing settings, MSAL error on the redirect back),
 * instead of leaving the page blank.
 */
export function StartupError({ error }: { error: unknown }) {
  const message = error instanceof Error ? error.message : String(error)
  return (
    <div className="mx-auto mt-24 max-w-2xl px-4">
      <Alert variant="destructive">
        <AlertTitle>Não foi possível iniciar o login no Deckard</AlertTitle>
        <AlertDescription>
          <p className="font-mono text-xs break-all whitespace-pre-wrap">{message}</p>
          <p className="mt-2">
            Confira as variáveis VITE_* em web/src/.env.local e, no registro do aplicativo no Entra ID, a URI de
            redirecionamento da plataforma SPA ({window.location.origin}) e o escopo exposto.
          </p>
        </AlertDescription>
      </Alert>
    </div>
  )
}
