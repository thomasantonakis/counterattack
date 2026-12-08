#!/usr/bin/env bash
set -euo pipefail
repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
cd "$repo_root"
scene=Assets/Scenes/EOSStandaloneProof.unity
output=Build/EOSProof/Mac/CounterattackEOSProof.app
mode="${1:-packets}"
case "$mode" in
    packets) ;;
    gameplay) scene=Assets/Scenes/OnlineGroundPassProof.unity; output=Build/OnlineGroundPass/Mac/CounterattackOnlineGroundPass.app ;;
    room) scene=Assets/Scenes/OnlineRoomProof.unity; output=Build/OnlineRoom/Mac/CounterattackOnlineRoom.app ;;
    game) scene=; output=Build/OnlineGame/Mac/Counterattack.app ;;
    *) printf 'Usage: %s [packets|gameplay|room|game]\n' "$0" >&2; exit 2 ;;
esac
pipeline() { unity command "$@" --project-path "$repo_root" --caller codex --skill unity-cli --format json; }
pipeline editor status | jq -e '.playMode == "stopped" and (.compiling | not) and (.domainReloadInProgress | not)' >/dev/null
unity recompile --project-path "$repo_root" --format json | jq -e '.success and (.data.failed != true) and (.data.compilationFailed != true) and ((.data.summary.errors // 0) == 0)' >/dev/null
ready_deadline=$((SECONDS + 90))
while :; do
    if editor="$(pipeline editor status)" && printf '%s\n' "$editor" | jq -e '.playMode == "stopped" and (.compiling | not) and (.domainReloadInProgress | not)' >/dev/null; then break; fi
    if [ "$SECONDS" -ge "$ready_deadline" ]; then printf 'Editor did not finish reload; inspect its log/dialog before retrying.\n' >&2; exit 1; fi
    sleep 2
done
pipeline scene list_open | jq -se 'length > 0 and all(.[]; .isDirty == false)' >/dev/null
tests="$(pipeline test status --detail summary)" || [ -n "$tests" ]
printf '%s\n' "$tests" | jq -e '.status == "completed" or .status == "no_tests"' >/dev/null
printf 'Building %s through the open Editor...\n' "$mode"
if [ "$mode" = game ]; then
    scenes='["Assets/Scenes/SplashScreen.unity","Assets/Scenes/MainMenu.unity","Assets/Scenes/CreateLoadRoom.unity","Assets/Scenes/OnlineModeMenu.unity","Assets/Scenes/CreateNewGameScene.unity","Assets/Scenes/CampaignSetup.unity","Assets/Scenes/CampaignDraft.unity","Assets/Scenes/CampaignHub.unity","Assets/Scenes/Draft.unity","Assets/Scenes/FreeDraft.unity","Assets/Scenes/Room.unity","Assets/Scenes/Credits.unity"]'
else
    scenes="$(jq -cn --arg scene "$scene" '[$scene]')"
fi
queued="$(pipeline build run --target StandaloneOSX --output-path "$output" --scenes "$scenes" --confirm true)"
printf '%s\n' "$queued" | jq -e '.status == "queued"' >/dev/null
build_id="$(printf '%s\n' "$queued" | jq -r '.buildId')"
for ((i=0; i<600; i++)); do
    status="$(pipeline build status)"
    printf '%s\n' "$status" | jq -e --arg id "$build_id" '.buildId == $id' >/dev/null
    if [ "$(printf '%s\n' "$status" | jq -r '.status')" = completed ]; then
        report_dir="$repo_root/TestResults/GameplayRegression/Runs/$(date -u +%Y%m%dT%H%M%SZ)-$mode-Mac-build-$$"
        mkdir -p "$report_dir"
        printf '%s\n' "$status" | jq '.' > "$report_dir/build-report.json"
        printf 'Retained build report: %s/build-report.json\n' "$report_dir"
        printf '%s\n' "$status" | jq '{status, result, totalErrors, totalWarnings, errors, warnings}'
        printf '%s\n' "$status" | jq -e '.result == "Succeeded"' >/dev/null
        if [ "$mode" = game ]; then
            # Unity can leave a Mono crash report at the root of a reused app
            # bundle. macOS rejects that bundle when EOS requests Keychain access.
            for crash_report in "$output"/mono_crash.*.json; do
                [ -f "$crash_report" ] || continue
                mkdir -p "$report_dir/prior-player-crashes"
                mv "$crash_report" "$report_dir/prior-player-crashes/"
            done
            codesign --verify --strict "$output"
            printf 'Normal-scene Mac build ready. Manual launch: open Build/OnlineGame/Mac/Counterattack.app\n'
            printf 'Full Room handoff is implemented; paired internet acceptance and remaining match menus are still pending.\n'
        else
            printf 'Mac proof build ready. Run: bash Documentation/Setup/RunEOSStandaloneMac.sh login %s\n' "$mode"
        fi
        exit 0
    fi
    sleep 2
done
printf 'Build polling timed out; inspect build status before doing anything else.\n' >&2
exit 1
