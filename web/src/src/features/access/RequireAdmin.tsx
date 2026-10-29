import { cloneElement, type ReactElement } from 'react'
import { Tooltip, TooltipContent, TooltipTrigger } from '@/components/ui/tooltip'
import { useIsAdmin } from './useMe'

/**
 * Write actions stay visible for Viewers, disabled and explained, never hidden.
 */
export function RequireAdmin({ children }: { children: ReactElement<{ disabled?: boolean }> }) {
  const isAdmin = useIsAdmin()
  if (isAdmin) return children

  return (
    <Tooltip>
      <TooltipTrigger asChild>
        {/* Disabled buttons do not fire pointer events; the wrapper keeps the tooltip working. */}
        <span tabIndex={0} className="inline-flex">
          {cloneElement(children, { disabled: true })}
        </span>
      </TooltipTrigger>
      <TooltipContent>Requer o papel Admin</TooltipContent>
    </Tooltip>
  )
}
