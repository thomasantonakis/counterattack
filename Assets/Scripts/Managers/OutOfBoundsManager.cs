using System.Collections;
using System.Linq;
using UnityEngine;

public class OutOfBoundsManager : MonoBehaviour
{
    [Header("Dependencies")]
    public Ball ball;
    public HexGrid hexGrid;
    public FreeKickManager freeKickManager;
    public ThrowInManager throwInManager;
    public OutOfBoundsPushManager outOfBoundsPushManager;
    public PlayerTokenManager playerTokenManager;
    public FinalThirdManager finalThirdManager;

    public void HandleOutOfBounds(HexCell currentTargetHex, int directionIndex, string source, PlayerToken lastTouchToken = null)
    {
        if (currentTargetHex == null)
        {
            Debug.LogWarning("currentTargetHex is null. Cannot handle out-of-bounds scenario.");
            return;
        }
        Debug.Log($"HandleOutOfBounds called with currentTargetHex: {currentTargetHex.coordinates}, due to {source}");

        HexCell lastInboundsHex = currentTargetHex;
        HexCell currentHex = currentTargetHex;
        while (currentHex != null && !currentHex.isOutOfBounds)
        {
            lastInboundsHex = currentHex;  // Update the last valid inbounds hex
            currentHex = CalculateInaccurateTarget(currentHex, directionIndex, 1);
        }

        Debug.Log($"Last inbounds hex before ball went out of bounds: {lastInboundsHex.coordinates}");

        // Now determine where the ball went out
        string outOfBoundsSide = DetermineOutOfBoundsSide(lastInboundsHex, directionIndex, source);

        // Handle based on out-of-bounds type
        switch (outOfBoundsSide)
        {
            case "LeftGoalLine":
                Debug.Log("Goal Kick or Corner Kick for Left Side.");
                StartCoroutine(HandleGoalKickOrCorner(lastInboundsHex, outOfBoundsSide, source, lastTouchToken));
                break;
            case "RightGoalLine":
                Debug.Log("Goal Kick or Corner Kick for Right Side.");
                StartCoroutine(HandleGoalKickOrCorner(lastInboundsHex, outOfBoundsSide, source, lastTouchToken));
                break;
            case "Top Throw-In":
            case "Bottom Throw-In":
                Debug.Log("Handling a Throw-In.");
                StartCoroutine(HandleThrowIn(lastInboundsHex, source, lastTouchToken));
                break;
            case "LeftGoal":
            case "RightGoal":
                Debug.Log("GOAAAAALLL!!!!");
                HandleGoalScored();
                break;
            default:
                Debug.LogWarning("Unknown out-of-bounds scenario.");
                break;
        }
    }

    public HexCell CalculateInaccurateTarget(HexCell startHex, int directionIndex, int distance)
    {
        Vector3Int currentPosition = startHex.coordinates;  // Start from the current hex
        
        for (int i = 0; i < distance; i++)
        {
            // Use the GetDirectionVectors() method to get the correct direction for the current position
            Vector2Int[] directionVectors = hexGrid.GetHexCellAt(currentPosition).GetDirectionVectors();
            Vector2Int direction2D = directionVectors[directionIndex];
            // Move one step in the selected direction
            int newX = currentPosition.x + direction2D.x;
            int newZ = currentPosition.z + direction2D.y;
            // Update the current position
            currentPosition = new Vector3Int(newX, 0, newZ);
        }
        // Find the final hex based on the calculated position
        HexCell finalHex = hexGrid.GetHexCellAt(currentPosition);
        // Log the final hex for debugging
        if (finalHex != null)
        {
            // Debug.Log($"Final hex: ({finalHex.coordinates.x}, {finalHex.coordinates.z})");
        }
        else
        {
            Debug.LogWarning("Final hex is null or out of bounds!");
        }
        return finalHex;
    }

    private string DetermineOutOfBoundsSide(HexCell lastInboundsHex, int directionIndex, string source)
    {
        if ((directionIndex == 1 || directionIndex == 2) && lastInboundsHex.coordinates.x == -18)
        {
            if (source == "inaccuracy" || Mathf.Abs(lastInboundsHex.coordinates.z) > 3) 
            {
                return "LeftGoalLine";
            }
            else
            {
                return "LeftGoal";
            }
        }
        else if ((directionIndex == 4 || directionIndex == 5) && lastInboundsHex.coordinates.x == 18)
        {
            if (source == "inaccuracy" || Mathf.Abs(lastInboundsHex.coordinates.z) > 3) 
            {
                return "RightGoalLine";
            }
            else
            {
                return "RightGoal";
            }
        }
        else if (
            directionIndex == 0 // South
            || (directionIndex == 1 && lastInboundsHex.coordinates.x > -18) // SouthWest 
            || (directionIndex == 5 && lastInboundsHex.coordinates.x < 18) // SouthEast 
        )
        {
            return "Bottom Throw-In";
        }
        else if (
            directionIndex == 3 // North
            || (directionIndex == 2 && lastInboundsHex.coordinates.x > -18) // NorthWest 
            || (directionIndex == 4 && lastInboundsHex.coordinates.x < 18) // NorthEast 
        )
        {
            return "Top Throw-In";
        }

        return "unknown";  // Fallback case (this shouldn't happen if the boundaries are properly checked)
    }

    private IEnumerator HandleThrowIn(HexCell lastInboundsHex, string source, PlayerToken lastTouchToken)
    {
        if (throwInManager == null)
        {
            Debug.LogError("ThrowInManager is not linked on OutOfBoundsManager.");
            yield break;
        }

        if (TryEndTheHalfAfterItsLastShot()) yield break;

        MatchManager.TeamInAttack awardedTeam = DetermineThrowInAwardedTeam(source, lastTouchToken);
        if (source == "inaccuracy") GameplayAudioEvents.PublishIncident(MatchManager.Instance,
            GameplayAudioEvents.IncidentKind.OpponentError, awardedTeam == MatchManager.TeamInAttack.Home);
        Debug.Log($"Throw-in awarded to: {awardedTeam} (source: {source}, lastTouch: {lastTouchToken?.name ?? "unknown"}).");
        if (MatchManager.Instance.teamInAttack != awardedTeam)
        {
            MatchManager.Instance.ChangePossession();
        }

        yield return StartCoroutine(ResolveOutOfBoundsPush(lastInboundsHex));
        yield return StartCoroutine(ball.MoveToCell(lastInboundsHex));
        yield return StartCoroutine(CompleteDeferredShotResolutionBeforeRestart());
        MatchManager.Instance?.SetSubstitutionsAvailable(true, "Throw-in awarded");
        throwInManager.StartThrowInPreparation(lastInboundsHex, awardedTeam, moveBallToHex: false);
    }

    private MatchManager.TeamInAttack DetermineThrowInAwardedTeam(string source, PlayerToken lastTouchToken)
    {
        if (source == "inaccuracy")
        {
            return MatchManager.Instance.teamInAttack == MatchManager.TeamInAttack.Home
                ? MatchManager.TeamInAttack.Away
                : MatchManager.TeamInAttack.Home;
        }

        if (lastTouchToken != null)
        {
            return lastTouchToken.isHomeTeam
                ? MatchManager.TeamInAttack.Away
                : MatchManager.TeamInAttack.Home;
        }

        return MatchManager.Instance.teamInAttack == MatchManager.TeamInAttack.Home
            ? MatchManager.TeamInAttack.Away
            : MatchManager.TeamInAttack.Home;
    }
    
    public IEnumerator HandleGoalKickOrCorner(HexCell lastInboundsHex, string outOfBoundsSide, string source, PlayerToken lastTouchToken = null, PlayerToken cornerWinnerToken = null)
    {
        Debug.Log($"Hello from OOM, {lastInboundsHex.name}, {outOfBoundsSide}, {source}");
        // Get the attacking team's direction
        MatchManager.TeamAttackingDirection attackingDirection;
        if (MatchManager.Instance.teamInAttack == MatchManager.TeamInAttack.Home)
        {
            attackingDirection = MatchManager.Instance.homeTeamDirection;
        }
        else
        {
            attackingDirection = MatchManager.Instance.awayTeamDirection;
        }
        // Corner Kick conditions
        if (
            (
                outOfBoundsSide == "LeftGoalLine" // ball went out on the left side
                && attackingDirection == MatchManager.TeamAttackingDirection.RightToLeft // Attacking team attacks to Left
                && source == "defendertouch" // Last one to touch is the defending team
            )
            || (
                outOfBoundsSide == "LeftGoalLine" // ball went out on the left side
                && attackingDirection == MatchManager.TeamAttackingDirection.LeftToRight // Attacking team attacks to right
                && source == "inaccuracy" // Last one to touch is the attacking team
            )
            || (
                outOfBoundsSide == "RightGoalLine" // ball went out on the right side
                && attackingDirection == MatchManager.TeamAttackingDirection.LeftToRight // Attacking team attacks to right
                && source == "defendertouch" // Last one to touch is the defending team
            )
            || (
                outOfBoundsSide == "RightGoalLine" // ball went out on the right side
                && attackingDirection == MatchManager.TeamAttackingDirection.RightToLeft // Attacking team attacks to Left
                && source == "inaccuracy" // Last one to touch is the attacking team
            )
        )
        {
            Debug.Log("It's a Corner Kick");
            LogCornerWon(source, lastTouchToken, cornerWinnerToken);
            if (source == "inaccuracy") GameplayAudioEvents.PublishIncident(MatchManager.Instance,
                GameplayAudioEvents.IncidentKind.OpponentError, MatchManager.Instance.teamInAttack != MatchManager.TeamInAttack.Home);
            if (source == "inaccuracy")
            {
                MatchManager.Instance.ChangePossession();
            }
            if (outOfBoundsSide == "LeftGoalLine")
            {
                if (lastInboundsHex.coordinates.z > 0)  // Top half of the pitch
                {
                    Debug.Log("Left Side: Corner kick from the top-left corner.");
                    HexCell spot = hexGrid.GetHexCellAt(new Vector3Int(-18, 0, 12));
                    yield return StartCoroutine(PrepareCornerRestart(spot));
                }
                else
                {
                    Debug.Log("Left Side: Corner kick from the bottom-left corner.");
                    HexCell spot = hexGrid.GetHexCellAt(new Vector3Int(-18, 0, -12));
                    yield return StartCoroutine(PrepareCornerRestart(spot));
                }
            }
            else
            {
                if (lastInboundsHex.coordinates.z > 0)  // Top half of the pitch
                {
                    Debug.Log("Right Side: Corner kick from the top-right corner.");
                    HexCell spot = hexGrid.GetHexCellAt(new Vector3Int(18, 0, 12));
                    yield return StartCoroutine(PrepareCornerRestart(spot));
                }
                else
                {
                    Debug.Log("Right Side: Corner kick from the bottom-right corner.");
                    HexCell spot = hexGrid.GetHexCellAt(new Vector3Int(18, 0, -12));
                    yield return StartCoroutine(PrepareCornerRestart(spot));
                }
            }
        }
        // Goal Kick conditions
        else if (
            (
                outOfBoundsSide == "LeftGoalLine" // ball went out on the left side
                && attackingDirection == MatchManager.TeamAttackingDirection.LeftToRight // Attacking team attacks to right
                && source == "defendertouch" // Last one to touch is the defending team
            )
            || (
                outOfBoundsSide == "LeftGoalLine" // ball went out on the left side
                && attackingDirection == MatchManager.TeamAttackingDirection.RightToLeft // Attacking team attacks to Left
                && source == "inaccuracy" // Last one to touch is the attacking team
            )
            || (
                outOfBoundsSide == "RightGoalLine" // ball went out on the right side
                && attackingDirection == MatchManager.TeamAttackingDirection.RightToLeft // Attacking team attacks to Left
                && source == "defendertouch" // Last one to touch is the defending team
            )
            || (
                outOfBoundsSide == "RightGoalLine" // ball went out on the right side
                && attackingDirection == MatchManager.TeamAttackingDirection.LeftToRight // Attacking team attacks to right
                && source == "inaccuracy" // Last one to touch is the attacking team
            )
        )
        {
            // It is a Goal Kick
            Debug.Log("It's a Goal Kick.");
            if (source == "inaccuracy") GameplayAudioEvents.PublishIncident(MatchManager.Instance,
                GameplayAudioEvents.IncidentKind.OpponentError, MatchManager.Instance.teamInAttack != MatchManager.TeamInAttack.Home);
            if (source == "inaccuracy")
            {
                MatchManager.Instance.ChangePossession();
            }
            if (outOfBoundsSide == "RightGoalLine")  // Top half of the pitch
            {
                Debug.Log("Right Side: Goal kick from center Hex at the 6-yard-box.");
                HexCell spot = hexGrid.GetHexCellAt(new Vector3Int(16, 0, 0));
                yield return StartCoroutine(PrepareGoalKickRestart(spot));
            }
            else
            {
                Debug.Log("Left Side: Goal kick from center Hex at the 6-yard-box.");
                HexCell spot = hexGrid.GetHexCellAt(new Vector3Int(-16, 0, 0));
                yield return StartCoroutine(PrepareGoalKickRestart(spot));
            }
        }
    }

    private IEnumerator PrepareCornerRestart(HexCell spot)
    {
        if (TryEndTheHalfAfterItsLastShot()) yield break;

        MatchManager.Instance?.BeginCornerKickRestart();
        MatchManager.Instance?.SetSubstitutionsAvailable(true, "Corner Kick awarded");
        yield return StartCoroutine(ResolveOutOfBoundsPush(spot));
        yield return StartCoroutine(ball.MoveToCell(spot));
        MatchManager.Instance?.PauseMatchClockForSetPiecePrep();
        yield return StartCoroutine(CompleteDeferredShotResolutionBeforeRestart());

        FinalThirdManager resolvedFinalThirdManager = finalThirdManager != null
            ? finalThirdManager
            : FindAnyObjectByType<FinalThirdManager>();

        if (resolvedFinalThirdManager != null)
        {
            resolvedFinalThirdManager.TriggerFinalThirdPhase();
            while (resolvedFinalThirdManager.isActivated)
            {
                yield return null;
            }
        }
        else
        {
            Debug.LogWarning("Corner restart could not offer Final Thirds because FinalThirdManager is missing.");
        }

        freeKickManager.StartFreeKickPreparation(spot);
    }

    private IEnumerator PrepareGoalKickRestart(HexCell spot)
    {
        MatchEventAnnouncements.Publish(MatchBannerEvent.GoalKick);
        MatchManager.Instance?.movementPhaseManager?.ClearSetPieceTransientState();
        MatchManager.Instance?.SetSubstitutionsAvailable(true, "Goal Kick awarded");
        yield return StartCoroutine(ResolveOutOfBoundsPush(spot));
        yield return StartCoroutine(ball.MoveToCell(spot, allowGKBoxMove: false));

        PlayerToken gkToken = GetAttackingGoalkeeper();
        if (gkToken != null)
        {
            MatchManager.Instance.ClearLastTokenChain();
            MatchManager.Instance.SetLastToken(gkToken);
        }
        else
        {
            Debug.LogWarning("Goal Kick restart could not find the attacking goalkeeper after possession changed.");
        }

        MatchManager.Instance.currentState = MatchManager.GameState.WaitingForGoalKickFinalThirds;

        FinalThirdManager resolvedFinalThirdManager = finalThirdManager != null
            ? finalThirdManager
            : FindAnyObjectByType<FinalThirdManager>();
        if (resolvedFinalThirdManager == null)
        {
            Debug.LogError("Goal Kick restart cannot trigger Final Thirds because FinalThirdManager is missing.");
            yield break;
        }

        resolvedFinalThirdManager.TriggerOobGoalKickFinalThirds(spot, gkToken);
    }

    private PlayerToken GetAttackingGoalkeeper()
    {
        if (playerTokenManager == null)
        {
            return null;
        }

        return playerTokenManager.allTokens
            .FirstOrDefault(token => token != null && token.isPlaying && token.IsGoalKeeper && token.isAttacker);
    }

    private void LogCornerWon(string source, PlayerToken lastTouchToken, PlayerToken explicitCornerWinner)
    {
        PlayerToken cornerWinner = ResolveCornerWinner(source, lastTouchToken, explicitCornerWinner);
        if (cornerWinner == null)
        {
            Debug.LogWarning($"Corner was awarded from source '{source}', but no token could be resolved for CornerWon logging.");
            return;
        }

        MatchManager.Instance.gameData.gameLog.LogEvent(cornerWinner, MatchManager.ActionType.CornerWon);
    }

    private PlayerToken ResolveCornerWinner(string source, PlayerToken lastTouchToken, PlayerToken explicitCornerWinner)
    {
        if (explicitCornerWinner != null)
        {
            return explicitCornerWinner;
        }

        if (source == "defendertouch")
        {
            PlayerToken lastPurposefulTouch = MatchManager.Instance.LastTokenToTouchTheBallOnPurpose;
            if (lastPurposefulTouch != null && (lastTouchToken == null || lastPurposefulTouch.isHomeTeam != lastTouchToken.isHomeTeam))
            {
                return lastPurposefulTouch;
            }

            return FindRepresentativeTokenForTeam(MatchManager.Instance.teamInAttack == MatchManager.TeamInAttack.Home);
        }

        if (source == "inaccuracy")
        {
            bool awardedHome = MatchManager.Instance.teamInAttack != MatchManager.TeamInAttack.Home;
            return FindRepresentativeTokenForTeam(awardedHome);
        }

        return null;
    }

    private PlayerToken FindRepresentativeTokenForTeam(bool isHomeTeam)
    {
        if (playerTokenManager == null)
        {
            playerTokenManager = FindAnyObjectByType<PlayerTokenManager>();
        }

        if (playerTokenManager == null || playerTokenManager.allTokens == null)
        {
            return null;
        }

        return playerTokenManager.allTokens.FirstOrDefault(token => token != null && token.isHomeTeam == isHomeTeam && !token.IsGoalKeeper)
            ?? playerTokenManager.allTokens.FirstOrDefault(token => token != null && token.isHomeTeam == isHomeTeam);
    }

    private OutOfBoundsPushManager EnsureOutOfBoundsPushManager()
    {
        if (outOfBoundsPushManager == null)
        {
            outOfBoundsPushManager = FindAnyObjectByType<OutOfBoundsPushManager>();
        }

        if (outOfBoundsPushManager == null)
        {
            outOfBoundsPushManager = gameObject.AddComponent<OutOfBoundsPushManager>();
        }

        outOfBoundsPushManager.Configure(hexGrid, ball);
        return outOfBoundsPushManager;
    }

    private IEnumerator ResolveOutOfBoundsPush(HexCell reentryHex)
    {
        OutOfBoundsPushManager manager = EnsureOutOfBoundsPushManager();
        if (manager == null)
        {
            Debug.LogError("OutOfBoundsManager could not resolve an OutOfBoundsPushManager.");
            yield break;
        }

        yield return StartCoroutine(manager.ResolveOutOfBoundsPush(reentryHex));
    }

    /// <summary>The last shot of the half went out. The whistle goes, so there is no corner or throw-in to set up.</summary>
    private static bool TryEndTheHalfAfterItsLastShot()
    {
        ShotManager shotManager = MatchManager.Instance != null ? MatchManager.Instance.shotManager : null;
        if (shotManager == null || !shotManager.DeferredShotEndsTheHalf) return false;
        shotManager.CompleteDeferredShotActionResolution(() => { });
        return true;
    }

    private IEnumerator CompleteDeferredShotResolutionBeforeRestart()
    {
        ShotManager shotManager = MatchManager.Instance != null
            ? MatchManager.Instance.shotManager
            : FindAnyObjectByType<ShotManager>();
        if (shotManager == null || !shotManager.HasDeferredShotActionResolution)
        {
            yield break;
        }

        bool waitingForExtraRoll = shotManager.CompleteDeferredShotActionResolution(() => { });
        if (waitingForExtraRoll)
        {
            yield return new WaitUntil(() => MatchManager.Instance == null || !MatchManager.Instance.IsResolvingExtraActionsRoll);
        }
    }

    private void HandleGoalScored()
    {
        // TODO: Score a goal (or an own goal from a LooseBall scenario)
        Debug.Log("We need to develop the Goal from a LooseBall scenario.");
    }
}
