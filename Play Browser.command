#!/bin/zsh
set -eu
cd "${0:A:h}"
export PATH="$HOME/.local/bin:/opt/homebrew/bin:/usr/local/bin:$PATH"
export DOTNET_CLI_TELEMETRY_OPTOUT=1
web=BrowserCheck/bin/Release/net10.0/publish/wwwroot
if [[ ! -f "$web/player.js" || ! -f "$web/index.html" || ! -d "$web/_framework" ]] || [[ -n "$(find BrowserCheck -maxdepth 2 -type f \( -name '*.cs' -o -name '*.csproj' -o -path '*/wwwroot/*' \) -newer "$web/index.html" -print -quit)" ]]; then
    # Framework fingerprints change on every build. Publish to a fresh directory.
    fresh=$(mktemp -d "$PWD/.browser-release.XXXXXXXX")
    dotnet publish BrowserCheck/BrowserCheck.csproj -c Release -o "$fresh"
    mkdir -p "${web:h:h}"
    if [[ -d "${web:h}" ]]; then mv "${web:h}" "$(mktemp -d)/old-publish"; fi
    mv "$fresh" "${web:h}"
    touch "$web/index.html"
fi
# Prefer the installed reader. A second checkout can share it offline.
for reader in "$PWD/.venv/bin/python" "$PWD/../Recovery/.venv/bin/python"; do
    if [[ -x "$reader" ]] && "$reader" -c 'from importlib.metadata import version; assert [version(m) for m in ("numpy","UnityPy","TypeTreeGeneratorAPI")] == ["2.6.0","1.26.2","0.0.10"]' 2>/dev/null; then
        exec "$reader" -u serve.py "$@"
    fi
done
exec uv run --python 3.12 --with numpy==2.6.0 --with UnityPy==1.26.2 --with TypeTreeGeneratorAPI==0.0.10 python -u serve.py "$@"
