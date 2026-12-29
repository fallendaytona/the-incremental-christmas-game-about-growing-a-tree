# film.sh gnomes|effects|scenes <columns> <frames> <scene>...   films scenes side by side (at most four) and makes a contact sheet of each in $SNOW_OUT.
S="${SNOW_OUT:?folder for results}"; D="$(cd "$(dirname "$0")" && pwd)"; kind=$1 cols=$2 most=$3; shift 3
for n in "$@"; do while [ "$(jobs -rp | wc -l)" -ge 4 ]; do sleep 0.3; done
( O="$S/film-$n"; mkdir -p "$O"; rm -f "${O:?}"/*.png
GNOME_SCENES=$n CHRISTMASTREE_SCENES=$n SNOW_SCENES=$n timeout 100 "$D/../../Build/Dev/ChristmasTree.exe" -demo $kind "$(cygpath -w "$O")" -screen-fullscreen 0 -screen-width 1280 -screen-height 720 -logFile "$(cygpath -w "$O/player.log")" >/dev/null 2>&1
echo "$n exit $? frames $(ls "$O"/*.png | wc -l)"; grep -nE "^[A-Za-z]*Exception|Shader error" "$O/player.log" | head -5
python "$D/film.py" "$(cygpath -w "$O")" "$(cygpath -w "$S/sheet-$n.png")" $cols $most ) & done; wait
