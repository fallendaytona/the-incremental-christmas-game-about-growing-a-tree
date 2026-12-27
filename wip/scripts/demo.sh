# demo.sh <exe> <out root> <name>...   runs demos side by side
exe="$1"; out="$2"; shift 2
for n in "$@"; do ( mkdir -p "$out/$n"; rm -f "$out/$n"/*.png; timeout 100 "$exe" -demo $n "$out/$n" -screen-fullscreen 0 -screen-width 1280 -screen-height 720 -logFile "$out/$n/player.log" >/dev/null 2>&1; echo "$n exit $? frames $(ls "$out/$n"/*.png | wc -l)"; grep -nE "^[A-Za-z]*Exception|Shader error|DEMO" "$out/$n/player.log" | sort | uniq -c | head -8 ) & done; wait
