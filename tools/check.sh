#!/bin/bash
# Builds everything, runs the unit tests, then checks a real server against the performance and network limits.
# Exit code 0 only when everything passed. Takes about 8 minutes, plus the creation of a world the first time.
#
# usage: check.sh WORK_FOLDER [WORLD.wld]
# WORK_FOLDER must contain tml-run/, the unpacked tModLoader.zip from its GitHub releases, and SubworldLibrary.tmod from the Steam
# Workshop folder. Without a world a small one is created. SEED=2 makes the simulated players do other things.
# GAME=".../steamapps/common/tModLoader" (Windows, with Steam running) also tests two real clients. Close your own game first.
set -eu
work=$(realpath "$1"); world=${2:-}
project=$(realpath "$(dirname "$0")/..")
python=${PYTHON:-$(realpath "$project/../../.venv/bin/python3")}
export PATH="$HOME/.dotnet:$PATH" DOTNET_ROOT="${DOTNET_ROOT:-$HOME/.dotnet}" DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1

[ -f "$work/tml-run/tModLoader.dll" ] || { echo "Unpack tModLoader.zip to $work/tml-run first."; exit 2; }
[ -f "$work/SubworldLibrary.tmod" ] || { echo "Copy SubworldLibrary.tmod to $work first."; exit 2; }
sources="$work/ModSources"
mkdir -p "$sources" "$work/save2/Mods"
echo "<Project><Import Project=\"$work/tml-run/tMLMod.targets\" /></Project>" > "$sources/tModLoader.targets"
cp -r "$project"/{PerfKit,BigWorld,MonsterKit,MonsterKit.Tests,MonsterKit.Training,WorldTravel} "$project/tools/"{MonsterProbe,MachineProbe} "$sources/"

echo "== requirements, code and tests belong together"
"$python" "$project/tools/trace.py"

echo "== unit tests"
(cd "$sources/MonsterKit.Tests" && dotnet run -p:FnaPath="$work/tml-run/Libraries/FNA/1.0.0/FNA.dll")

build() {
	(cd "$sources/$1" && dotnet build -v q -p:ExtraBuildModFlags="-tmlsavedirectory $work/save2" "${@:2}" > "$work/build-$1.log" 2>&1) \
		|| { grep "error" "$work/build-$1.log" | sort -u; exit 1; }
}
echo "== building mods"
build PerfKit
build BigWorld -p:PerfKitPath="$sources/PerfKit/bin/Debug/net8.0/PerfKit.dll"
build MonsterKit
"$python" "$project/tools/extract_dll.py" "$work/SubworldLibrary.tmod" "$work/SubworldLibrary.dll"
cp "$work/SubworldLibrary.tmod" "$work/save2/Mods/"
build WorldTravel -p:SubworldLibraryPath="$work/SubworldLibrary.dll"
build MonsterProbe -p:MonsterKitPath="$sources/MonsterKit/bin/Debug/net8.0/MonsterKit.dll"
build MachineProbe -p:WorldTravelPath="$sources/WorldTravel/bin/Debug/net8.0/WorldTravel.dll"

failed=0
echo "== network simulator"
"$python" "$project/tools/netsim.py" || failed=1
echo "== real server, 8 players"
"$python" "$project/tools/perf_gate.py" "$work" ${world:+--world "$world"} || failed=1
echo "== real server, 16 players on a bad network"
"$python" "$project/tools/multiplayer_test.py" "$work" --seed "${SEED:-1}" ${world:+--world "$world"} || failed=1
echo "== replacing methods while the server runs (needs HotReload.tmod in the work folder)"
"$python" "$project/tools/hot_test.py" "$work" ${world:+--world "$world"} || failed=1
echo "== goblins who attack together"
"$python" "$project/tools/tactic_test.py" "$work" MageTwins 2 ${world:+--world "$world"} || failed=1
"$python" "$project/tools/tactic_test.py" "$work" GoblinRaid 5 ${world:+--world "$world"} || failed=1
echo "== gears and elevator"
"$python" "$project/tools/machine_test.py" "$work" || failed=1
echo "== new worlds have boats, the island a pier and treasure"
"$python" "$project/tools/boat_world_test.py" "$work" || failed=1
echo "== players who keep moving while they travel"
"$python" "$project/tools/leave_test.py" "$work" --rounds 2 ${world:+--world "$world"} || failed=1
if [ -n "${GAME:-}" ]; then
	echo "== two real clients on a slow network"
	"$python" "$project/tools/client_test.py" "$work" --game "$GAME" ${world:+--world "$world"} || failed=1
	echo "== two real clients teleport and travel"
	"$python" "$project/tools/client_test.py" "$work" --game "$GAME" --teleports --round-trip 200 ${world:+--world "$world"} || failed=1
else
	echo "== two real clients: SKIPPED, because GAME is not set"
fi
[ $failed = 0 ] && echo "== everything passed" || echo "== something failed, see FAIL above"
exit $failed
