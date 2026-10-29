import { useQuery } from '@tanstack/react-query'
import { apiFetch } from '@/lib/api'

export type Role = 'Admin' | 'Viewer'

export interface Me {
  name: string
  username: string
  roles: Role[]
}

export const meQueryKey = ['me'] as const

export function useMe() {
  return useQuery({
    queryKey: meQueryKey,
    queryFn: () => apiFetch<Me>('/api/me'),
    staleTime: Infinity,
  })
}

export function useIsAdmin(): boolean {
  return useMe().data?.roles.includes('Admin') ?? false
}
