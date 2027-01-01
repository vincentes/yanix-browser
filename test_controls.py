"""Check input hints and Web Audio with a temporary browser game profile."""

import threading
from playwright.sync_api import expect, sync_playwright
from serve import create


def check(page, url):
    # Measure the audio output even when Chrome runs without speakers.
    page.add_init_script("""
      const connect = AudioNode.prototype.connect
      window.impacts = 0
      AudioNode.prototype.connect = function(target, ...ports) {
        if (target instanceof AudioDestinationNode) {
          const meter = this.context.createAnalyser()
          connect.call(this, meter)
          const samples = new Float32Array(meter.fftSize)
          window.peak = () => {
            meter.getFloatTimeDomainData(samples)
            return Math.max(...samples.map(Math.abs))
          }
        }
        if (this instanceof AudioBufferSourceNode) window.impacts++
        return connect.call(this, target, ...ports)
      }
    """)
    page.goto(url.replace("/#", "/?play=1#"))
    page.locator("canvas.world[data-triangles]").wait_for(timeout=150000)
    page.locator("#tools").click()
    page.locator("#volume").focus()
    page.keyboard.press("ArrowLeft")
    expect(page.locator("#volume")).to_have_value("60")
    page.locator("#tools").click()
    page.wait_for_function("window.peak && peak() > .001")
    page.keyboard.press("F2")
    expect(page.locator("#sound")).to_have_attribute("aria-pressed", "false")
    page.wait_for_function("peak() < .00001")
    page.keyboard.press("F2")
    page.wait_for_function("peak() > .001")

    def walk(key, coordinate, limit):
        page.keyboard.down(key)
        try:
            page.wait_for_function(
                """([i,limit]) => Number(document.querySelector('canvas.world')
                   .dataset.position.split(',')[i]) < limit""",
                arg=[coordinate, limit], timeout=14000,
            )
        finally:
            page.keyboard.up(key)

    before = page.evaluate("impacts")
    walk("w", 1, -1.02)
    walk("d", 0, -1.48)
    page.wait_for_function("""async () => {
        const graph=(await import('./sound.js')).soundGraph()
        return graph?.stage?.preview().steps.Carpet > 0
    }""", timeout=5000)
    page.wait_for_function("last=>impacts>last",arg=before,timeout=5000)
    prompt = page.locator("button.context")
    expect(prompt.locator("kbd")).to_have_text("E")
    expect(prompt).to_contain_text("Exit")
    bar = page.locator("footer")
    expect(bar).to_have_css("opacity", "0")
    page.keyboard.press("F1")
    expect(bar).to_have_css("opacity", "1")
    expect(bar.locator(".depart kbd")).to_have_text(["E", "F"])
    page.keyboard.press("F1")
    before = page.evaluate("impacts")
    page.keyboard.press("e")
    page.locator(".roomPanel[data-widgets]").wait_for(timeout=20000)
    assert page.evaluate("impacts") > before
    page.keyboard.press("q")
    expect(prompt).to_be_visible()
    expect(bar).to_have_css("opacity", "0")
    def open_mix():
        page.locator("#tools").click()
        page.locator("#mixer summary").click()

    open_mix()
    voices = page.get_by_role("combobox", name="Student voices")
    enabled = voices.count() > 0
    if enabled:
        expect(voices).to_have_value("all")
        voices.select_option("original")
    sliders = page.locator("#soundMix input")
    mode = page.locator("#soundMix button").first
    for i in range(4):
        sliders.nth(i).focus()
        page.keyboard.press("ArrowLeft")
    mode.click()
    expect(mode).to_have_text("Speakers")
    expected = dict(dialogue=99, footsteps=84, effects=84, ambience=79, headphones=False)
    assert page.evaluate("async () => (await import('./sound.js')).soundGraph().mixer.controls") == expected
    page.reload()
    page.locator("canvas.world[data-triangles]").wait_for(timeout=65000)
    open_mix()
    if enabled:
        expect(voices).to_have_value("original")
        voices.select_option("all")
    expect(mode).to_have_text("Speakers")
    for i, value in enumerate((99, 84, 84, 79)):
        expect(sliders.nth(i)).to_have_value(str(value))
    page.get_by_role("button", name="Reset mix").click()
    expect(mode).to_have_text("Headphones")
    for i, value in enumerate((100, 85, 85, 80)):
        expect(sliders.nth(i)).to_have_value(str(value))
    expect(page.locator("#volume")).to_have_value("60")
    print("PASS mix, persistence, mute, carpet footsteps, keycaps, help and door interaction")


if __name__ == "__main__":
    with create(live_reload=True) as server, sync_playwright() as pw:
        threading.Thread(target=server.serve_forever, daemon=True).start()
        try:
            browser = pw.chromium.launch(channel="chrome", args=["--enable-unsafe-swiftshader"])
            check(browser.new_page(), server.url)
            browser.close()
        finally:
            server.shutdown()
