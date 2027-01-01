import sys, functools, threading
from http.server import SimpleHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from playwright.sync_api import sync_playwright


class Handler(SimpleHTTPRequestHandler):
    def do_GET(self):
        if self.path == "/_framework/dotnet.js":
            self.path = (
                "/_framework/"
                + next((web / "_framework").glob("dotnet.??????????.js")).name
            )
        super().do_GET()

    def log_message(self, *args):
        pass


web = Path("BrowserCheck/bin/Release/net10.0/publish/wwwroot")
assert (web / "index.html").is_file()
with ThreadingHTTPServer(
    ("127.0.0.1", 0), functools.partial(Handler, directory=str(web))
) as server:
    threading.Thread(target=server.serve_forever, daemon=True).start()
    with sync_playwright() as pw:
        b = pw.chromium.launch(
            executable_path="/Applications/Google Chrome.app/Contents/MacOS/Google Chrome",
            headless=True,
        )
        p = b.new_page()
        p.on("pageerror", lambda ex: print(str(ex)[:700]))
        p.on("console", lambda m: print(m.text[:350]) if m.type == "error" else None)
        url = "http://127.0.0.1:" + str(server.server_port) + "/"
        p.route(
            "**/*",
            lambda r: (
                r.continue_()
                if r.request.url.startswith(url) and r.request.method == "GET"
                else r.abort()
            ),
        )
        p.goto(url)
        p.wait_for_function(
            "document.querySelector('#assembly').disabled===false", timeout=15000
        )
        p.set_input_files("#assembly", str(Path(sys.argv[1]).resolve()))
        p.wait_for_function(
            "document.querySelector('#result').textContent!='Ready'", timeout=15000
        )
        result = p.locator("#result").inner_text()
        print(result[:1500])
        b.close()
    server.shutdown()
    assert result.count("PASS") == 8
    Path("browser-test.txt").write_text(result + "\n")
