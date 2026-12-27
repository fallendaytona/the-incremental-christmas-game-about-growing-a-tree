D="/c/Program Files/Unity/Hub/Editor/6000.7.1f1/Editor/Data/DotNetSdk/dotnet.exe"; S=<scratchpad>
"$D" build $S/sim -c Release -v q --nologo 2>&1 | grep -E "error"; X=$S/sim/bin/Release/net10.0/sim.dll
for a in "5 0.8 0" "5 0.8 1" "5 0.8 2" "5 1 0" "5 0.8 0 c" "5 0.8 1 c" "5 0.5 0"; do ("$D" $X $a > "$S/pace-$(echo $a | tr ' ' _).txt") & done; wait
for a in "5 0.8 0" "5 0.8 1" "5 0.8 2" "5 1 0" "5 0.8 0 c" "5 0.8 1 c" "5 0.5 0"; do f="$S/pace-$(echo $a | tr ' ' _).txt"; echo "$a: $(tail -1 $f) replants $(grep -c REPLANT $f)"; done
