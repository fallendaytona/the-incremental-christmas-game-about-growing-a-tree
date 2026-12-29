# reopen.sh: plays, quits, sets the save back by an hour and opens the game again. Results go to $SNOW_OUT.
S="${SNOW_OUT:?folder for results}/tour-reopen"; X="$(cd "$(dirname "$0")/../.." && pwd)/Build/Dev/ChristmasTree.exe"; mkdir -p "$S"
run() { timeout 60 "$X" -tour "$(cygpath -w "$S")" -part $1 -screen-fullscreen 0 -screen-width 1280 -screen-height 720 -logFile "$(cygpath -w "$S/$1.log")"; echo "$1 exit $?"; grep -hE "^[A-Za-z]*Exception|TOUR" "$S/$1.log"; }
run leave
python - "$(cygpath -w "$S/save/save.json")" <<'P'
import sys, json
s = json.load(open(sys.argv[1])); s['SavedAtUtcTicks'] -= 3600 * 10**7; json.dump(s, open(sys.argv[1], 'w'))
P
run reopen
