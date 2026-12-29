# Needs Build/Film (BuildScript.BuildFilm). video.sh <target folder> <scene>...   renders cutscenes as MP4 with sound, at most three at a time. Scenes: see DemoScenes.cs.
S="${SNOW_OUT:?folder for results}"; D="$(cd "$(dirname "$0")" && pwd)"; T=$1; shift; mkdir -p "$T"
for n in "$@"; do while [ "$(jobs -rp | wc -l)" -ge 3 ]; do sleep 0.3; done
( O="$S/video-$n"; mkdir -p "$O"; rm -f "${O:?}"/*.png "${O:?}"/*.wav
SNOW_SCENES=$n SNOW_VIDEO=1 timeout 900 "$D/../../Build/Film/ChristmasTree.exe" -demo scenes "$(cygpath -w "$O")" -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 -logFile "$(cygpath -w "$O/player.log")" >/dev/null 2>&1
grep -hE "^[A-Za-z]*Exception|DEMO no sound" "$O/player.log" | head -3
A=(); [ -s "$O/$n.wav" ] && A=(-i "$O/$n.wav" -c:a aac -b:a 160k)
ffmpeg -y -v error -framerate 30 -i "$O/$n-%04d.png" "${A[@]}" -c:v libx264 -crf 19 -pix_fmt yuv420p -movflags +faststart "$T/$n.mp4" && rm -f "${O:?}"/*.png; echo "$n $(ls -la "$T/$n.mp4" | awk '{print $5}') bytes" ) & done; wait
