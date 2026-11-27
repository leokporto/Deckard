import type { LucideIcon } from 'lucide-react'
import { Moon, Sun } from 'lucide-react'
import { Button } from '@/components/ui/button'
import { Tooltip, TooltipContent, TooltipTrigger } from '@/components/ui/tooltip'
import { useActiveTheme, type Theme } from '@/lib/theme'
import { cn } from '@/lib/utils'
import { useSetTheme } from './api'

const options: { theme: Theme; label: string; icon: LucideIcon }[] = [
  { theme: 'light', label: 'Tema claro', icon: Sun },
  { theme: 'dark', label: 'Tema escuro', icon: Moon },
]

/** Sun (Off-white) and moon (Nord) in the header, the same for Admin and Viewer (FR-005 to FR-010). */
export function ThemeToggle() {
  const active = useActiveTheme()
  const setTheme = useSetTheme()

  return (
    <div className="flex items-center gap-1">
      {options.map(({ theme, label, icon: Icon }) => {
        const pressed = theme === active
        return (
          <Tooltip key={theme}>
            <TooltipTrigger asChild>
              <Button
                variant="ghost"
                size="icon"
                aria-label={label}
                aria-pressed={pressed}
                className={cn(pressed && 'bg-accent text-accent-foreground')}
                onClick={() => {
                  if (!pressed) setTheme.mutate(theme)
                }}
              >
                <Icon />
              </Button>
            </TooltipTrigger>
            <TooltipContent>{label}</TooltipContent>
          </Tooltip>
        )
      })}
    </div>
  )
}
