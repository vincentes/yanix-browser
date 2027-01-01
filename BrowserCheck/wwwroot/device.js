// An iPad with a trackpad can report a fine pointer and a Mac user agent.
export function usesMobileBudget(device = globalThis) {
  const nav = device.navigator
  return !!device.matchMedia?.('(pointer: coarse)').matches ||
    /iPad|iPhone|iPod/.test(nav?.userAgent) ||
    (nav?.maxTouchPoints > 1 && /Mac/.test(nav.platform))
}

export const mobile = usesMobileBudget()
