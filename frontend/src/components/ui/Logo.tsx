import { cn } from '../../lib/cn'

/**
 * SolvoSky Defender mark. Two brand files: the white/red mark for dark backgrounds and the
 * black/red mark for light backgrounds; CSS shows the one that matches the theme.
 */
export function LogoMark({ className }: { className?: string }) {
  return (
    <span className={cn('relative inline-flex h-8 shrink-0', className)}>
      <img
        src="/brand/solvosky-light-icon.png"
        alt=""
        className="h-full w-auto dark:hidden"
        draggable={false}
      />
      <img
        src="/brand/solvosky-dark-icon.png"
        alt=""
        className="hidden h-full w-auto dark:block"
        draggable={false}
      />
    </span>
  )
}

/** "SOLVOSKY / DEFENDER" wordmark, same lettering as the public website. */
export function LogoWordmark({ tagline = 'Defender' }: { tagline?: string }) {
  return (
    <span className="flex min-w-0 flex-col leading-none">
      <span className="truncate text-[17px] font-extrabold tracking-[0.05em] text-foreground">
        SOLVO<span className="text-brand">SKY</span>
      </span>
      <span className="mt-1 truncate text-[9px] font-semibold uppercase tracking-[0.42em] text-muted-foreground">
        {tagline}
      </span>
    </span>
  )
}
