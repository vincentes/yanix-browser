#!/bin/zsh
set -eu
url='https://yanix-browser.vercel.app/'
if [[ "${1:-}" == '--play' ]]; then url+='?play=1'; fi
exec /usr/bin/open -a 'Google Chrome' "$url"
