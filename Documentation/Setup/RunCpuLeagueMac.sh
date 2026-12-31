#!/usr/bin/env bash
# Plays a CPU league and opens its report: the table, the list of matches, what froze, and replays.
#
#   bash Documentation/Setup/RunCpuLeagueMac.sh game [copies]          the built game, one match per copy (default 2)
#   bash Documentation/Setup/RunCpuLeagueMac.sh editor [minutes]       the open Unity Editor: 5, 60 (default) or 480 minutes
#   bash Documentation/Setup/RunCpuLeagueMac.sh report                 only open the report
#   bash Documentation/Setup/RunCpuLeagueMac.sh stop                   stop after the matches being played now
#
# Settings for a new league, as environment variables:
#   LEAGUE=Human  MANAGERS=12  OPPONENTS=4  HALF_MINUTES=45 (15 to 60)  HALVES=2  REFEREE=5 (2 strict to 5 lenient)
#   HUMAN_PACE=1.3 (the clock runs as if people were choosing; more for slower people, 0 for managers who take no time)
# A league that exists keeps its own settings, in its league.json. Run the same command again to continue it.
# "game" needs a build first: bash Documentation/Setup/BuildEOSStandaloneMac.sh game
set -euo pipefail
repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
mode="${1:-}"
name="${LEAGUE:-Human}"
case "$name" in *[!A-Za-z0-9_-]*) printf 'Use only letters, digits, - and _ in LEAGUE.\n' >&2; exit 1 ;; esac
league="$repo_root/TestResults/CpuMatches/$name"

prepare() {
    mkdir -p "$league"
    rm -f "$league/stop"
    [ -f "$league/league.json" ] && return
    managers="${MANAGERS:-12}"
    case "${REFEREE:-5}" in
        2) referee="Webster - 2" ;; 3) referee="Castolo - 3" ;; 4) referee="Bakker - 4" ;; 5) referee="Read - 5" ;;
        *) printf 'REFEREE is 2, 3, 4 or 5.\n' >&2; exit 1 ;;
    esac
    jq -n --arg squads "$repo_root/Assets/Tests/Fixtures/LegacyMatchRoster.json" --arg referee "$referee" --argjson managers "$managers" \
        --argjson opponents "${OPPONENTS:-4}" --argjson minutes "${HALF_MINUTES:-45}" --argjson halves "${HALVES:-2}" --argjson pace "${HUMAN_PACE:-1.3}" \
        '{seed: 1, managers: $managers, promoted: ([2, ($managers / 4 | floor)] | max), newcomers: ([1, ($managers / 8 | floor)] | max),
          opponents: $opponents, halfMinutes: $minutes, halves: $halves, humanPace: $pace, referee: $referee,
          rankByPoints: ($minutes * $halves >= 60), benchmarkPairs: 4, sourcePath: $squads}' > "$league/league.json"
}

show() {
    printf 'Report: %s/index.html\n' "$league"
    if [ -f "$league/index.html" ]; then open "$league/index.html"; fi
}

case "$mode" in
    game)
        copies="${2:-2}"
        game="$(find "$repo_root/Build/OnlineGame/Mac/Counterattack.app/Contents/MacOS" -type f -perm +111 2>/dev/null | head -1 || true)"
        [ -n "$game" ] || { printf 'Build the game first: bash Documentation/Setup/BuildEOSStandaloneMac.sh game\n' >&2; exit 1; }
        prepare
        for ((i = 1; i <= copies; i++)); do
            "$game" -batchmode -nographics -cpuLeague "$league" -logFile "$league/copy-$i.log" &
            printf 'Copy %d started (process %d)\n' "$i" "$!"
            sleep 5
        done
        show
        wait
        ;;
    editor)
        minutes="${2:-60}"
        case "$minutes" in 5|60|480) ;; *) printf 'Choose 5, 60 or 480 minutes.\n' >&2; exit 1 ;; esac
        prepare
        choice="$repo_root/TestResults/CpuMatches/editor-league.txt"
        printf '%s\n' "$league" > "$choice"
        unity command editor save_all --project-path "$repo_root" --caller script --skill unity-cli >/dev/null
        unity command editor set_auto_tick --enabled true --interval-ms 0 --project-path "$repo_root" --caller script --skill unity-cli >/dev/null
        unity command test run --mode PlayMode --filter "CpuMatchPlayerPlayModeTests.League($minutes)" --filter-type TestName \
            --include-explicit true --async-tests true --timeout $((minutes * 60 + 1200)) \
            --project-path "$repo_root" --caller script --skill unity-cli
        printf 'The open Editor plays for %s minutes. Do not edit scripts meanwhile.\n' "$minutes"
        show
        ;;
    report) show ;;
    stop)
        [ -d "$league" ] || { printf 'No league at %s\n' "$league" >&2; exit 1; }
        touch "$league/stop"
        printf 'It stops after the matches being played now.\n'
        ;;
    *) sed -n '2,13p' "${BASH_SOURCE[0]}" | sed 's/^# \{0,1\}//'; exit 1 ;;
esac
