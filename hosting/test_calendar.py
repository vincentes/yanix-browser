"""Check calendar animation and pointer controls in a throwaway browser profile."""

import argparse
import os

from playwright.sync_api import expect, sync_playwright


def check(page, base, reduced):
    errors = []
    page.on("pageerror", lambda e: errors.append(str(e)))
    page.set_default_timeout(16000)
    calendar = 'canvas.gamePanel[data-scene="CalendarScene"]'

    def wait_for_day(day):
        if not reduced:
            page.wait_for_selector(calendar + '[data-motion="playing"]')
        page.wait_for_selector(calendar + f'[data-motion="idle"][data-day="{day}"]')

    def click(x, y):
        page.mouse.move(x, y)
        assert page.locator(calendar).evaluate("c => c.style.cursor") == "pointer", (x, y)
        page.mouse.click(x, y)

    def selection():
        # Sample blank areas inside Monday and Tuesday, clear of the numerals.
        # The white selection lightens the pink background under the active day.
        return page.locator(calendar).evaluate("""canvas=>{
          const ctx=canvas.getContext('2d')
          const green=x=>ctx.getImageData(x,375,1,1).data[1]
          return green(380)-green(540)
        }""")

    page.goto(base)
    page.wait_for_selector(".eras button", timeout=90000)
    for selector in (".eras", ".originalMenu", ".nativeFiles"):
        page.locator(selector + " button").first.click()
    for key in ("e", "r", "e"):
        page.keyboard.press(key)
    wait_for_day(1)
    assert selection() > 10
    click(136, 674)  # Open Reset Week without resetting the game.
    page.wait_for_selector(calendar + '[data-motion="idle"]')
    page.keyboard.press("q")
    page.wait_for_selector(calendar + '[data-motion="idle"]')
    click(806, 670)  # Skip to Next Day
    page.wait_for_selector(calendar + '[data-motion="idle"]')
    click(608, 588)  # Confirm
    wait_for_day(2)
    assert selection() < -10
    click(465, 670)  # Stats
    wait_for_day(2)
    click(650, 670)  # Back
    wait_for_day(2)
    click(1141, 671)  # Continue
    if not reduced:
        page.wait_for_selector(calendar + '[data-motion="playing"]')
    page.wait_for_selector('#view[data-scene="HomeScene"] canvas.world[data-triangles]', timeout=120000)
    assert "TUESDAY" in page.locator(".hud").inner_text()
    bar = page.locator("footer")
    page.mouse.move(640, 714)
    expect(bar).to_have_css("pointer-events", "none")
    expect(bar).to_have_css("opacity", "0")
    page.keyboard.press("F1")
    expect(bar).to_have_css("opacity", "1")
    page.keyboard.press("F1")
    expect(bar).to_have_css("opacity", "0")
    assert not errors, errors
    print("PASS calendar highlight, reset cancellation, skip, stats and Tuesday morning")


if __name__ == "__main__":
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("url")
    cli.add_argument("--webkit", action="store_true")
    cli.add_argument("--reduced-motion", action="store_true")
    args = cli.parse_args()
    with sync_playwright() as pw:
        browser = (
            pw.webkit.launch(executable_path=os.environ.get("WEBKIT_PATH"))
            if args.webkit
            else pw.chromium.launch(channel="chrome")
        )
        try:
            page = browser.new_page(
                viewport=dict(width=1280, height=720),
                reduced_motion="reduce" if args.reduced_motion else "no-preference",
            )
            check(page, args.url, args.reduced_motion)
        finally:
            browser.close()
