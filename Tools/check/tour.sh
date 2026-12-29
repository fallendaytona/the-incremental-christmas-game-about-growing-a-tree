# tour.sh part...  : runs the given parts side by side and prints their checks. Results go to $SNOW_OUT.
S="${SNOW_OUT:?folder for results}"; cd "$(dirname "$0")/../.."
for p in "$@"; do O="$S/tour-$p"; mkdir -p "$O"; (timeout 110 ./Build/Dev/ChristmasTree.exe -tour "$(cygpath -w "$O")" -part $p -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 -logFile "$(cygpath -w "$O/player.log")" >/dev/null 2>&1; echo "$p exit $?") & done; wait
for p in "$@"; do echo "== $p"; grep -hE "^[A-Za-z]*Exception|TOUR" "$S/tour-$p/player.log" | head -40; done
