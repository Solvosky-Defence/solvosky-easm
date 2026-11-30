import { useEffect, useRef, useState } from 'react'

interface TurnstileApi {
  render: (
    element: HTMLElement,
    options: {
      sitekey: string
      action?: string
      theme?: 'auto' | 'light' | 'dark'
      appearance?: 'always' | 'execute' | 'interaction-only'
      size?: 'normal' | 'flexible' | 'compact'
      callback?: (token: string) => void
      'expired-callback'?: () => void
      'error-callback'?: () => void
    },
  ) => string
  remove: (widgetId: string) => void
}

declare global {
  interface Window {
    turnstile?: TurnstileApi
  }
}

const SCRIPT_SRC = 'https://challenges.cloudflare.com/turnstile/v0/api.js?render=explicit'

/** Site key is public. Development falls back to Cloudflare's "always passes" test key. */
const SITE_KEY =
  import.meta.env.VITE_TURNSTILE_SITE_KEY ?? (import.meta.env.DEV ? '1x00000000000000000000AA' : '')

let scriptPromise: Promise<void> | null = null

function loadScript(): Promise<void> {
  scriptPromise ??= new Promise<void>((resolve, reject) => {
    const script = document.createElement('script')
    script.src = SCRIPT_SRC
    script.async = true
    script.defer = true
    script.onload = () => resolve()
    script.onerror = () => {
      scriptPromise = null
      reject(new Error('Turnstile could not be loaded'))
    }
    document.head.appendChild(script)
  })
  return scriptPromise
}

/**
 * Cloudflare Turnstile widget (SEC-AUTH-13). The token is single use: change `resetKey` after every sign-in
 * attempt to get a fresh challenge. The server verifies the token – this widget alone protects nothing.
 * "interaction-only": invisible for most people; a checkbox appears only when Cloudflare needs one.
 */
export function Turnstile({
  onToken,
  resetKey,
  action = 'login',
  theme = 'auto',
}: {
  onToken: (token: string | null) => void
  resetKey: number
  action?: string
  theme?: 'auto' | 'light' | 'dark'
}) {
  const container = useRef<HTMLDivElement>(null)
  const callback = useRef(onToken)
  const [failed, setFailed] = useState(false)

  useEffect(() => {
    callback.current = onToken
  }, [onToken])

  useEffect(() => {
    let widgetId: string | undefined
    let cancelled = false
    callback.current(null)

    if (!SITE_KEY) {
      setFailed(true)
      return undefined
    }

    loadScript()
      .then(() => {
        if (cancelled || !container.current || !window.turnstile) return
        widgetId = window.turnstile.render(container.current, {
          sitekey: SITE_KEY,
          action,
          theme,
          appearance: 'interaction-only',
          size: 'flexible',
          callback: (token) => callback.current(token),
          'expired-callback': () => callback.current(null),
          'error-callback': () => callback.current(null),
        })
      })
      .catch(() => setFailed(true))

    return () => {
      cancelled = true
      if (widgetId && window.turnstile) {
        window.turnstile.remove(widgetId)
      }
    }
  }, [resetKey, action, theme])

  if (failed) {
    return (
      <p role="alert" className="text-xs text-critical">
        The security check could not be loaded. Check your connection and reload the page.
      </p>
    )
  }

  return <div ref={container} className="w-full empty:hidden" />
}
