"""Check pre-rendered guides with scripting off, then try the interactive controls."""
import argparse
import json
import xml.etree.ElementTree as ET
from urllib.parse import urlsplit
from playwright.sync_api import expect, sync_playwright


def test(site):
    home = 'https://yanix.app'
    with sync_playwright() as pw:
        browser = pw.chromium.launch(channel='chrome')
        page = browser.new_page(java_script_enabled=False)
        api = page.request
        robots = api.get(site + '/robots.txt').text().splitlines()
        assert 'Disallow: /' not in robots and 'Sitemap: ' + home + '/sitemap.xml' in robots
        urls = [entry.text for entry in ET.fromstring(api.get(site + '/sitemap.xml').body()).iterfind('.//{*}loc')]
        assert len(set(urls)) == len(urls) and home + '/' in urls and home + '/controls' in urls
        for url in urls:
            assert url.startswith(home + '/')
            path = urlsplit(url).path
            res = page.goto(site + path)
            assert res.ok and 'noindex' not in res.headers.get('x-robots-tag', ''), url
            assert page.locator('link[rel=canonical]').get_attribute('href') == url
            assert page.locator('meta[property="og:url"]').get_attribute('content') == url
            assert page.locator('meta[name=description]').get_attribute('content')
            graph = json.loads(page.locator('script[type="application/ld+json"]').text_content())['@graph']
            assert graph[1]['url'] == url and 'VideoGame' in graph[0]['@type']
            if path == '/':
                assert page.locator('head meta[name="msvalidate.01"]').get_attribute('content')
            if path.endswith('/about'):
                video = graph[1]['video']
                assert home + page.locator('video source').get_attribute('src') == video['contentUrl']
                assert page.locator('figcaption a').get_attribute('href') == video['sameAs']
            for link in page.locator('a[href^="/"]').all():
                assert home + urlsplit(link.get_attribute('href')).path in urls, url
            for width in [320, 390, 768, 1280]:
                page.set_viewport_size({'width': width, 'height': 800})
                assert page.evaluate('document.documentElement.scrollWidth<=innerWidth'), (width, url)
            if path != '/':
                assert page.locator('h1').is_visible() and page.locator('main').is_visible()
        print('PASS', len(urls), 'pages, metadata, local links and responsive layout')
        p = browser.new_page()
        p.goto(site + '/controls')
        p.get_by_role('searchbox').fill('map')
        assert p.locator('tbody tr:visible').count() == 1
        p.goto(site + '/compatibility')
        p.locator('#check').click()
        assert 'All three' in p.get_by_role('status').inner_text()
        p.goto(site + '/about')
        # The public site disallows eval. Poll the native media properties
        # through locators so the same checks work with that policy enabled.
        video = p.locator('video')
        video.evaluate('v => v.play()')
        expect(video).not_to_have_js_property('currentTime', 0, timeout=15000)
        track = video.locator('track[kind="captions"]')
        expect(track).to_have_count(1)
        track.evaluate('t => { t.track.mode = "hidden" }')
        expect(track).to_have_js_property('readyState', 2, timeout=15000)  # LOADED
        assert track.evaluate('t => t.track.cues.length') == 6
        print('PASS controls filter, browser check and captioned video playback')
        browser.close()


if __name__ == '__main__':
    cli = argparse.ArgumentParser()
    cli.add_argument('site')
    test(cli.parse_args().site.rstrip('/'))
