import { afterEach, describe, expect, it, vi } from 'vitest'
import { apiClient } from './client'
import { wakeServer } from './wake'

describe('wakeServer', () => {
  afterEach(() => {
    vi.restoreAllMocks()
  })

  it('calls the public info endpoint without trying a session refresh', () => {
    const get = vi.spyOn(apiClient, 'get').mockResolvedValue({ data: {} } as never)

    wakeServer()

    expect(get).toHaveBeenCalledWith('/system/info', { skipAuthRefresh: true })
  })

  it('never throws or shows an error when the server does not answer', async () => {
    vi.spyOn(apiClient, 'get').mockRejectedValue(new Error('asleep'))

    expect(() => wakeServer()).not.toThrow()
    await new Promise((resolve) => setTimeout(resolve, 0))
  })
})
