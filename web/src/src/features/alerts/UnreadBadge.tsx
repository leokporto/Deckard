import { useUnreadAlertCount } from './api'

/** Number of open alerts the Admin has not read yet (FR-024); hidden at zero. */
export function UnreadBadge() {
  const unread = useUnreadAlertCount()
  const count = unread.data?.count ?? 0
  if (count === 0) return null

  return (
    <span
      aria-label={`${count} avisos não lidos`}
      className="bg-destructive ml-1 inline-flex min-w-5 items-center justify-center rounded-full px-1.5 text-xs font-semibold text-background"
    >
      {count}
    </span>
  )
}
