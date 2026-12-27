# Runs the EditMode tests of the main project and prints a summary.
S="<scratchpad>"
powershell -ExecutionPolicy Bypass -File $S/unity.ps1 tests -runTests -testPlatform EditMode -testResults "$(cygpath -w $S/results.xml)" | head -8; python $S/results.py $S/results.xml
