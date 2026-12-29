# readme.sh: takes the pictures and the gameplay recording for the README with Build/Film and puts them into docs/.
S="${SNOW_OUT:?folder for results}"; D="$(cd "$(dirname "$0")/../.." && pwd)"; mkdir -p "$D/docs"
shoot() { O="$S/readme-$1"; mkdir -p "$O"; rm -f "${O:?}"/*.png "${O:?}"/*.wav; SNOW_SCENES=$1 SNOW_VIDEO=$2 timeout 200 "$D/Build/Film/ChristmasTree.exe" -demo readme "$(cygpath -w "$O")" -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 -logFile "$(cygpath -w "$O/player.log")" >/dev/null 2>&1; grep -hE "^[A-Za-z]*Exception" "$O/player.log" | head -3; }
shoot pictures 0 & shoot play 1 & wait
for f in "$S"/readme-pictures/*.png; do ffmpeg -y -v error -i "$f" -q:v 3 -vf scale=1600:-1:flags=lanczos "$D/docs/$(basename "${f%.png}").jpg"; done
# The gnome picture and the thermos come from the cutscene videos.
P="$S/readme-play"; : > "$P/list.txt"
for w in "$P"/play?.wav; do n=$(basename "${w%.wav}"); ffmpeg -y -v error -framerate 30 -i "$P/$n-%04d.png" -i "$w" -vf scale=1280:-1:flags=lanczos -c:v libx264 -crf 25 -preset slow -pix_fmt yuv420p -c:a aac -b:a 128k "$P/$n.mp4"; echo "file '$n.mp4'" >> "$P/list.txt"; done
ffmpeg -y -v error -f concat -safe 0 -i "$P/list.txt" -c copy -movflags +faststart "$D/docs/gameplay.mp4"
# GitHub shows animated pictures inside the text, but not videos from the repository. Two and a half seconds of each part keep it small.
F=""; k=0; for f in "$P"/play?.mp4; do F="$F -ss 1 -t 2.5 -i $f"; k=$((k+1)); done
ffmpeg -y -v error $F -filter_complex "concat=n=$k:v=1:a=0,fps=10,scale=560:-1:flags=lanczos,split[a][b];[a]palettegen=max_colors=96:stats_mode=diff[p];[b][p]paletteuse=dither=bayer:bayer_scale=5:diff_mode=rectangle" "$D/docs/gameplay.gif"
ls -la "$D/docs" | awk '{print $5, $9}'
