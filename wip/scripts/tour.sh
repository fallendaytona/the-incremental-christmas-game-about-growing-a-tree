# tour.sh part...  : runs the given parts side by side and prints their checks
S="<scratchpad>"; cd "<project folder>"
for p in "$@"; do O="$S/tour-$p"; mkdir -p "$O"; (timeout 110 ./Build/Dev/Snowstar.exe -tour "$O" -part $p -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 -logFile "$O/player.log" >/dev/null 2>&1; echo "$p exit $?") & done; wait
for p in "$@"; do echo "== $p"; grep -hE "^[A-Za-z]*Exception|TOUR" "$S/tour-$p/player.log" | head -40; done
