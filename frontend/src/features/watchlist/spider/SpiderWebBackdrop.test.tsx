import { act, cleanup, render, screen } from '@testing-library/react'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { spiderRound } from './spider-round'
import { SpiderWebBackdrop } from './SpiderWebBackdrop'
import { canvasWebs } from './web-geometry'

const none = { critical: 0, high: 0, medium: 0, low: 0, total: 0 }
const box = { x: 200, y: 100, width: 280, height: 42 }
const targets = [
  { label: 'a', alerts: none, at: { x: 190, y: 121 }, box, color: 'var(--critical)', dwell: 3 },
  {
    label: 'b',
    alerts: none,
    at: { x: 190, y: 300 },
    box: { ...box, y: 279 },
    color: 'var(--low)',
    dwell: 1.4,
  },
]
const hub = { x: 84, y: 250 }
const webs = canvasWebs(1400, 500, hub, { identifiers: 2, hosts: 10 })
const round = spiderRound(webs, { from: { x: 130, y: 250 }, targets })

function renderBackdrop({ motion = true, calm = false, fresh = 0 } = {}) {
  return render(
    <svg>
      <SpiderWebBackdrop
        hub={hub}
        webs={webs}
        round={round}
        targets={targets}
        tone="var(--high)"
        motion={motion}
        calm={calm}
        fresh={fresh}
      />
    </svg>,
  )
}

const backdropClass = () => screen.getByTestId('spider-backdrop').getAttribute('class') ?? ''

describe('SpiderWebBackdrop', () => {
  afterEach(() => {
    cleanup()
    vi.unstubAllGlobals()
    vi.useRealTimers()
  })

  it('is decoration only: one spider spinning risk-coloured webs and checking the assets', () => {
    const { container } = renderBackdrop()
    const backdrop = screen.getByTestId('spider-backdrop')
    expect(backdrop.getAttribute('aria-hidden')).toBe('true')
    expect(backdrop.getAttribute('pointer-events')).toBe('none')

    expect(container.querySelectorAll('ellipse')).toHaveLength(1) // one spider only
    expect(container.querySelectorAll('animateMotion')).toHaveLength(1)
    const silk = container.querySelectorAll('path.spider-web')
    expect(silk).toHaveLength(3)
    silk.forEach((web) => {
      expect(web.querySelector('animate')).toBeTruthy() // re-laid as the spider spins it
      expect(web.parentElement?.getAttribute('style')).toContain('--web: var(--high)')
    })
  })

  it('lights a ring round each checked card in its risk colour', () => {
    renderBackdrop()
    const pulses = screen.getAllByTestId('check-pulse')
    expect(pulses).toHaveLength(2)
    expect(pulses[0]!.getAttribute('stroke')).toBe('var(--critical)')
    expect(pulses[0]!.getAttribute('x')).toBe('195')
  })

  it('steps back while the user hovers the map', () => {
    renderBackdrop({ calm: true })
    expect(backdropClass()).toContain('spider-calm')
  })

  it('shimmers for a few seconds when new hosts or IPs appear', () => {
    vi.useFakeTimers()
    const view = renderBackdrop({ fresh: 0 })
    expect(backdropClass()).not.toContain('spider-shimmer')

    view.rerender(
      <svg>
        <SpiderWebBackdrop
          hub={hub}
          webs={webs}
          round={round}
          targets={targets}
          tone="var(--high)"
          motion
          calm={false}
          fresh={2}
        />
      </svg>,
    )
    expect(backdropClass()).toContain('spider-shimmer')
    act(() => {
      vi.advanceTimersByTime(4100)
    })
    expect(backdropClass()).not.toContain('spider-shimmer')
  })

  it('stands still when the animation is turned off or reduced motion is preferred', () => {
    const off = renderBackdrop({ motion: false })
    expect(off.container.querySelectorAll('animateMotion, animate')).toHaveLength(0)
    expect(screen.queryAllByTestId('check-pulse')).toHaveLength(0)
    expect(screen.getByTestId('patrol-spider').getAttribute('transform')).toBe('translate(84 250)')
    cleanup()

    vi.stubGlobal('matchMedia', (query: string) => ({ matches: query.includes('reduce') }))
    const reduced = renderBackdrop()
    expect(reduced.container.querySelectorAll('animateMotion, animate')).toHaveLength(0)
  })

  it('pauses while the browser tab is hidden', () => {
    renderBackdrop()
    expect(backdropClass()).not.toContain('spider-paused')

    Object.defineProperty(document, 'visibilityState', { configurable: true, get: () => 'hidden' })
    act(() => {
      document.dispatchEvent(new Event('visibilitychange'))
    })
    expect(backdropClass()).toContain('spider-paused')

    Reflect.deleteProperty(document, 'visibilityState') // back to the browser's own value
    act(() => {
      document.dispatchEvent(new Event('visibilitychange'))
    })
    expect(backdropClass()).not.toContain('spider-paused')
  })
})
