# Runs the EditMode tests of the main project and prints a summary. Results go to $SNOW_OUT.
S="${SNOW_OUT:?folder for results}"; D="$(dirname "$0")"
powershell -ExecutionPolicy Bypass -File "$D/unity.ps1" tests -runTests -testPlatform EditMode -testResults "$(cygpath -w "$S/results.xml")" | head -8; python "$D/results.py" "$S/results.xml"
