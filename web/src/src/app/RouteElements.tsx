import { Navigate } from 'react-router-dom'
import { NoAccessPage } from '@/features/access/NoAccessPage'
import { useMe } from '@/features/access/useMe'

export function NoAccessRoute() {
  const me = useMe()
  if (!me.data) return null
  if (me.data.roles.length > 0) return <Navigate to="/" replace />
  return <NoAccessPage me={me.data} />
}
