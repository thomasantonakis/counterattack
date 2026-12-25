#!/usr/bin/env bash
# Plays the CPU league with several copies of the built game, one match per copy.
# Usage: bash Documentation/Setup/RunCpuLeagueMac.sh [copies, default 2] [league folder]
# Build first: bash Documentation/Setup/BuildEOSStandaloneMac.sh game
# Stop after the current matches: create an empty file named "stop" in the league folder.
set -euo pipefail
repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
copies="${1:-2}"
league="${2:-$repo_root/TestResults/CpuMatches/League}"
game="$(find "$repo_root/Build/OnlineGame/Mac/Counterattack.app/Contents/MacOS" -type f -perm +111 | head -1)"
[ -n "$game" ] || { printf 'Build the game first.\n' >&2; exit 1; }
mkdir -p "$league"
league="$(cd "$league" && pwd)"
if [ -e "$league/stop" ]; then printf 'Remove %s/stop to continue this league.\n' "$league" >&2; exit 1; fi
if [ ! -f "$league/league.json" ]; then
    jq -n --arg squads "$repo_root/Assets/Tests/Fixtures/LegacyMatchRoster.json" \
        '{seed: 1, managers: 16, promoted: 4, newcomers: 2, opponents: 15, halfMinutes: 45, halves: 2, sourcePath: $squads}' > "$league/league.json"
fi
for ((i = 1; i <= copies; i++)); do
    "$game" -batchmode -nographics -cpuLeague "$league" -logFile "$league/copy-$i.log" &
    printf 'Copy %d started (process %d)\n' "$i" "$!"
    sleep 5
done
printf 'League folder: %s\n' "$league"
wait
