import { useState } from 'react'

const KEY = 'solvosky-easm-spider-motion'

function read(): boolean {
  try {
    return window.localStorage.getItem(KEY) !== 'off'
  } catch {
    return true
  }
}

/**
 * Whether the SpiderMap's background moves, remembered in this browser (on unless the user turned it off). Only a
 * display preference: nothing sensitive is stored.
 */
export function useSpiderMotion(): [boolean, (on: boolean) => void] {
  const [on, setOn] = useState(read)

  const change = (next: boolean) => {
    setOn(next)
    try {
      window.localStorage.setItem(KEY, next ? 'on' : 'off')
    } catch {
      // Storage can be blocked (private mode); the choice then lasts until the page is closed.
    }
  }

  return [on, change]
}
