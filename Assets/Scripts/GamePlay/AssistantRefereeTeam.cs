using TMPro;
using UnityEngine;

public sealed class AssistantRefereeTeam : MonoBehaviour
{
    [SerializeField] private Transform westAssistant;
    [SerializeField] private Transform eastAssistant;
    [SerializeField] private Transform fourthOfficial;
    [SerializeField] private MainRefereeToken mainReferee;

    private const float WalkSpeed = 4f;
    private const float TokenHeight = 0.2f;
    private static readonly Vector3Int ShootoutFourthOfficial = new(0, 0, -13);
    private float nextLineRefresh;
    private int? westColumn;
    private int? eastColumn;
    private (string home, string away, string homeKeeper, string awayKeeper, string referee)? appliedSettings;

    private void LateUpdate()
    {
        var match = MatchManager.Instance;
        if (match == null || match.hexGrid == null || match.ball == null
            || match.ball.GetCurrentHex() == null || match.playerTokenManager == null)
        {
            return;
        }

        var settings = match.gameData?.gameSettings;
        if (settings != null)
        {
            var kits = (home: settings.homeKit, away: settings.awayKit, homeKeeper: settings.homeGKKit,
                awayKeeper: settings.awayGKKit, referee: settings.refereeKit);
            if (!appliedSettings.HasValue || appliedSettings.Value != kits)
            {
                var kit = RefereePreviewPanel.ResolveRoomKit(kits.home, kits.away, kits.homeKeeper, kits.awayKeeper, kits.referee);
                var preset = TokenKitCatalog.GetPresetByIdOrAlias(kit);
                if (preset != null)
                {
                    ApplyKit(westAssistant, preset.Style);
                    ApplyKit(eastAssistant, preset.Style);
                    ApplyKit(fourthOfficial, preset.Style);
                    if (mainReferee != null) ApplyKit(mainReferee.transform, preset.Style);
                }

                westAssistant.gameObject.SetActive(preset != null);
                eastAssistant.gameObject.SetActive(preset != null);
                fourthOfficial.gameObject.SetActive(preset != null);
                if (mainReferee != null) mainReferee.gameObject.SetActive(preset != null);
                appliedSettings = kits;
            }
        }

        var bench = match.playerTokenManager.GetBenchTokenPositionForRestore(true, 0);

        var state = match.currentState;
        if (state is >= MatchManager.GameState.PenaltyShootoutSetup and <= MatchManager.GameState.PenaltyShootoutComplete)
        {
            // The same projected phase and chosen goal drive host and guest visuals.
            bool east = match.gameData?.penaltyShootoutSetup?.useRightGoal == true;
            bool complete = state == MatchManager.GameState.PenaltyShootoutComplete;
            var formation = ShootoutPositions(east, complete);
            WalkStraight(westAssistant, match.hexGrid, formation.west);
            WalkStraight(eastAssistant, match.hexGrid, formation.east);
            if (mainReferee != null) WalkStraight(mainReferee.transform, match.hexGrid, formation.referee);
            WalkStraight(fourthOfficial, match.hexGrid, formation.fourth);
            westColumn = null;
            eastColumn = null;
            return;
        }

        if (state == MatchManager.GameState.PenaltyShootoutOrderSelection)
            WalkStraight(fourthOfficial, match.hexGrid, ShootoutFourthOfficial);
        else
            fourthOfficial.position = new Vector3(0f, bench.y, bench.z);

        var goalFlow = match.goalFlowManager;
        int westTarget;
        int eastTarget;
        if (goalFlow == null || !goalFlow.TryGetAssistantRefereeTargets(out westTarget, out eastTarget))
        {
            var offside = match.offsideManager ?? match.EnsureOffsideManager();
            if (Time.time >= nextLineRefresh)
            {
                // Kickoff, restore, and individual MP steps can change the board between rule snapshots.
                offside?.RefreshAssistantLines();
                nextLineRefresh = Time.time + 0.1f;
            }

            westTarget = offside?.WestAssistantLineX ?? 0;
            eastTarget = offside?.EastAssistantLineX ?? 0;
        }
        else
        {
            nextLineRefresh = 0f;
        }

        WalkAssistant(westAssistant, match.hexGrid, westTarget, false, ref westColumn);
        WalkAssistant(eastAssistant, match.hexGrid, eastTarget, true, ref eastColumn);
    }

    public static (Vector3Int west, Vector3Int east, Vector3Int referee, Vector3Int fourth)
        ShootoutPositions(bool eastGoal, bool complete)
    {
        if (complete)
        {
            return (new Vector3Int(-1, 0, -13), new Vector3Int(1, 0, -13),
                new Vector3Int(0, 0, -12), ShootoutFourthOfficial);
        }

        return eastGoal
            ? (Vector3Int.zero, ShootoutGoalLineAssistant(true), new Vector3Int(14, 0, 6), ShootoutFourthOfficial)
            : (ShootoutGoalLineAssistant(false), Vector3Int.zero, new Vector3Int(-14, 0, -6), ShootoutFourthOfficial);
    }

    internal static Vector3Int ShootoutGoalLineAssistant(bool eastGoal) =>
        eastGoal ? new Vector3Int(18, 0, -7) : new Vector3Int(-18, 0, 7);

    private static void WalkStraight(Transform official, HexGrid grid, Vector3Int coordinates)
    {
        var hex = grid.GetHexCellAt(coordinates, false);
        if (hex == null) return;

        var destination = hex.GetHexCenter() + Vector3.up * TokenHeight;
        official.position = Vector3.MoveTowards(official.position, destination, WalkSpeed * Time.deltaTime);
    }

    private static void ApplyKit(Transform token, TokenStyleDefinition style)
    {
        var visuals = token.GetComponentInChildren<PlayerTokenVisuals>(true);
        visuals.ApplyStyle(style);
        visuals.ApplyNumberStyle(token.GetComponentInChildren<TextMeshPro>(true), style);
    }

    public static Vector3Int LaneCoordinates(int column, bool east)
    {
        return new Vector3Int(column, 0, !east ? 13 : column % 2 == 0 ? -13 : -14);
    }

    private static void WalkAssistant(Transform token, HexGrid grid, int target, bool east, ref int? column)
    {
        if (column == null)
        {
            var start = grid.GetHexCellAt(LaneCoordinates(0, east), false);
            if (start == null) return;

            token.position = start.GetHexCenter() + Vector3.up * TokenHeight;
            column = 0;
        }

        // Finish the current step before changing direction at a lane hex.
        var next = grid.GetHexCellAt(LaneCoordinates(column.Value, east), false);
        if (next == null) return;

        var destination = next.GetHexCenter() + Vector3.up * TokenHeight;
        token.position = Vector3.MoveTowards(token.position, destination, WalkSpeed * Time.deltaTime);
        if (token.position == destination && column.Value != target)
        {
            column += target > column.Value ? 1 : -1;
        }
    }
}
