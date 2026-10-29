import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import type { Me } from './useMe'

export function NoAccessPage({ me }: { me: Pick<Me, 'name' | 'username'> }) {
  return (
    <div className="mx-auto mt-24 max-w-lg px-4">
      <Card>
        <CardHeader>
          <CardTitle>Sem acesso ao Deckard</CardTitle>
        </CardHeader>
        <CardContent className="space-y-3 text-sm">
          <p>Sua conta entrou com sucesso, mas não tem o papel Admin nem Viewer no Deckard.</p>
          <dl className="grid grid-cols-[auto_1fr] gap-x-3 gap-y-1">
            <dt className="text-muted-foreground">Nome</dt>
            <dd>{me.name}</dd>
            <dt className="text-muted-foreground">Usuário</dt>
            <dd>{me.username}</dd>
          </dl>
          <p>Para pedir acesso, envie estes dados à equipe de TI.</p>
        </CardContent>
      </Card>
    </div>
  )
}
