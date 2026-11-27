import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { toast } from 'sonner'
import { apiFetch, jsonBody } from '@/lib/api'
import { setChoice, type Theme } from '@/lib/theme'

/** GET/PUT /api/me/preferences (contracts/http-api.md). theme = null: the user never chose. */
export interface PreferenceResponse {
  theme: Theme | null
}

export const preferenceKeys = {
  me: ['me', 'preferences'] as const,
}

const themeMutationKey = ['theme'] as const

/** The saved theme (null: follow the system). Only users with a role have one (FR-016). */
export function usePreferences(enabled: boolean) {
  return useQuery({
    queryKey: preferenceKeys.me,
    queryFn: () => apiFetch<PreferenceResponse>('/api/me/preferences'),
    staleTime: Infinity,
    enabled,
  })
}

/**
 * Applies the theme at once (SC-001) and saves it as the user's preference (FR-010), research R7.
 * Saves run one after the other in click order (shared scope), so the last click is the one stored (FR-021).
 * A failed save goes back to the last saved theme, or to the system one, and warns (FR-019) — unless a newer
 * choice is still on its way, which then decides.
 */
export function useSetTheme() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationKey: themeMutationKey,
    scope: { id: 'theme' },
    mutationFn: (theme: Theme) =>
      apiFetch<PreferenceResponse>('/api/me/preferences', { ...jsonBody({ theme }), method: 'PUT' }),
    onMutate: (theme) => setChoice(theme),
    onSuccess: (saved) => queryClient.setQueryData<PreferenceResponse>(preferenceKeys.me, saved),
    onError: () => {
      // This failing save still counts as pending here; any other one is a newer choice.
      if (queryClient.isMutating({ mutationKey: themeMutationKey }) > 1) return
      setChoice(queryClient.getQueryData<PreferenceResponse>(preferenceKeys.me)?.theme ?? null)
      toast.error('Não foi possível salvar o tema.')
    },
  })
}
