#!/bin/bash
# Draws all the sheets, checks them and makes previews. build.sh [sheets folder] [previews folder]
cd "$(dirname "$0")" || exit 1; OUT="${1:-../../assets/bosses}"; PRE="${2:-$HOME/temp/stardew-market/art-preview}"; mkdir -p "$OUT" "$PRE"
py() { uv run -q --with pillow,numpy,scipy python "$@"; }
for n in gorislav stuzha zlatozub kvashnya mytar portraits coop; do [ -f $n.py ] && { py $n.py "$OUT/$n.png" || exit 1; }; done
py check.py "$OUT"; ok=$?
py preview.py "$OUT/gorislav.png" 96 64 "$PRE"
[ -f stuzha.py ] && py preview.py "$OUT/stuzha.png" 96 64 "$PRE" '#dfeaf6'; [ -f zlatozub.py ] && py preview.py "$OUT/zlatozub.png" 96 64 "$PRE" '#8c7b62'
[ -f kvashnya.py ] && py preview.py "$OUT/kvashnya.png" 64 64 "$PRE"
[ -f mytar.py ] && { py preview.py "$OUT/mytar.png" 48 64 "$PRE" '#8a5a34'; py preview.py "$OUT/mytar_phantom.png" 48 64 "$PRE" '#8a5a34'; }
[ -f portraits.py ] && py preview.py "$OUT/portraits.png" 64 64 "$PRE" '#d8b27a'
py smeta.py "${INSPECTOR:-../../assets/inspector}" | tee /dev/stderr | grep -q 'ALL OK' || ok=1
py preview.py "${INSPECTOR:-../../assets/inspector}/portraits.png" 64 64 "$PRE/inspector" '#d8b27a'; py preview.py "${INSPECTOR:-../../assets/inspector}/walk.png" 16 32 "$PRE/inspector"; py preview.py "${INSPECTOR:-../../assets/inspector}/stamps.png" 48 32 "$PRE/inspector" '#f0dcae'; py preview.py "${INSPECTOR:-../../assets/inspector}/tape.png" 32 16 "$PRE/inspector" '#7a4a2c'
exit $ok
