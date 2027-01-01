// Injected only by the local preview. Keep the watcher independent of game startup.
if (location.hash.length > 1) {
  const versions = JSON.parse(document.currentScript.dataset.versions)
  const headers = { 'X-Session': location.hash.slice(1) }

  function refreshStyles(version) {
    for (const link of document.querySelectorAll('link[rel="stylesheet"]')) {
      const url = new URL(link.href)
      if (url.origin !== location.origin) continue
      url.searchParams.set('reload', version)
      link.href = url.href
    }
  }

  async function check() {
    try {
      const response = await fetch('/runtime/reload', { headers, cache: 'no-store' })
      if (response.status === 403 || response.status === 404) return
      if (!response.ok) throw new Error('Preview unavailable')
      const next = await response.json()
      if (next.page !== versions.page) {
        location.reload()
        return
      }
      if (next.css !== versions.css) {
        refreshStyles(next.css)
        versions.css = next.css
      }
      setTimeout(check, 800)
    } catch {
      // Back off while the local server is temporarily unavailable.
      setTimeout(check, 5000)
    }
  }
  setTimeout(check, 800)
}
