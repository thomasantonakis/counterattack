using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public enum PassValidationFailureReason
{
    None,
    NullTarget,
    OutOfRange,
    BlockedByDefender,
    TargetOccupiedByDefender,
    TargetExcludedFromNextTouch,
    TargetOffside,
}

public readonly struct GroundPassValidationResult
{
    public readonly bool IsValid;
    public readonly bool IsDangerous;
    public readonly List<HexCell> PathHexes;
    public readonly PassValidationFailureReason FailureReason;

    public GroundPassValidationResult(bool isValid, bool isDangerous, List<HexCell> pathHexes, PassValidationFailureReason failureReason)
    {
        IsValid = isValid;
        IsDangerous = isDangerous;
        PathHexes = pathHexes;
        FailureReason = failureReason;
    }
}

public sealed class GroundInterceptionCandidate
{
    public HexCell DefenderHex;
    public PlayerToken DefenderToken;
    public HexCell ClosestInterceptionHex;
    public int ClosestInterceptionDistanceFromBall;
    public int DefenderDistanceFromBall;
    public bool IsBlockingPath;
    public bool UsesSaving => DefenderToken.IsGoalKeeper && GoalKeeperManager.IsOwnPenaltyHex(DefenderToken, DefenderHex);
    public int EffectiveTackling => DefenderToken.IsGoalKeeper
        ? (UsesSaving ? DefenderToken.saving : 0) : DefenderToken.tackling;
    public int NaturalSuccessRoll => IsBlockingPath ? 5 : 6;
    public int RequiredRoll => Mathf.Clamp(10 - EffectiveTackling, 1, NaturalSuccessRoll);
}

public enum GroundBallPathInteractionType
{
    OutfieldInterception,
    GoalkeeperWallSave,
    GoalkeeperBoxMove
}

public sealed class GroundBallPathInteraction
{
    public GroundBallPathInteractionType Type;
    public GroundInterceptionCandidate InterceptionCandidate;
    public PlayerToken DefenderToken;
    public HexCell DefenderHex;
    public HexCell InteractionHex;
    public int PathIndex;
    public int GkPenalty;
    public string PassRecoveryType;
    public int WallNaturalSuccessRoll = 6;
    public bool UsesHands => GoalKeeperManager.IsOwnPenaltyHex(DefenderToken, InteractionHex);
    public int WallSaving => UsesHands ? DefenderToken.saving : 0;
    public int WallRequiredRoll => Mathf.Clamp(10 - GameplayScore.EffectiveAttribute(WallSaving, GkPenalty),
        1, WallNaturalSuccessRoll);

    public bool RequiresRoll => Type == GroundBallPathInteractionType.OutfieldInterception
        || Type == GroundBallPathInteractionType.GoalkeeperWallSave;
}

public static class GroundPassCommon
{
    internal static string HoverPreviewReason(HexCell hex, HexCell target, HexCell selected, bool dangerous)
        => hex == selected ? "passTargetCommitted"
            : hex == target ? "passTarget"
            : dangerous ? "dangerousPass" : "ballPath";

    internal static bool IsInAttackingTeamOwnHalf(MatchManager match, HexCell target)
    {
        var direction = match.teamInAttack == MatchManager.TeamInAttack.Home
            ? match.homeTeamDirection : match.awayTeamDirection;
        return direction == MatchManager.TeamAttackingDirection.LeftToRight
            ? target.coordinates.x < 0 : target.coordinates.x > 0;
    }

    public static bool IsDangerousInteraction(GroundBallPathInteraction interaction)
    {
        return interaction != null && interaction.Type != GroundBallPathInteractionType.GoalkeeperBoxMove;
    }

    public static bool IsDefinitePreviewDangerousInteraction(
        GroundBallPathInteraction interaction,
        IEnumerable<GroundBallPathInteraction> allInteractions)
    {
        if (!IsDangerousInteraction(interaction))
        {
            return false;
        }

        int firstBoxMoveIndex = allInteractions?
            .Where(candidate => candidate != null && candidate.Type == GroundBallPathInteractionType.GoalkeeperBoxMove)
            .Select(candidate => candidate.PathIndex)
            .DefaultIfEmpty(-1)
            .Min() ?? -1;

        if (firstBoxMoveIndex >= 0
            && interaction.PathIndex >= firstBoxMoveIndex
            && interaction.DefenderToken != null
            && interaction.DefenderToken.IsGoalKeeper)
        {
            return false;
        }

        return true;
    }

    public static int CountDangerousInteractions(IEnumerable<GroundBallPathInteraction> interactions)
    {
        List<GroundBallPathInteraction> interactionList = interactions?.Where(interaction => interaction != null).ToList()
            ?? new List<GroundBallPathInteraction>();
        return interactionList.Count(interaction => IsDefinitePreviewDangerousInteraction(interaction, interactionList));
    }

    public static bool HasConditionalGoalkeeperInteractionAfterBoxMove(IEnumerable<GroundBallPathInteraction> interactions)
    {
        List<GroundBallPathInteraction> interactionList = interactions?.Where(interaction => interaction != null).ToList()
            ?? new List<GroundBallPathInteraction>();
        int firstBoxMoveIndex = interactionList
            .Where(interaction => interaction.Type == GroundBallPathInteractionType.GoalkeeperBoxMove)
            .Select(interaction => interaction.PathIndex)
            .DefaultIfEmpty(-1)
            .Min();

        return firstBoxMoveIndex >= 0
            && interactionList.Any(interaction =>
                IsDangerousInteraction(interaction)
                && interaction.PathIndex >= firstBoxMoveIndex
                && interaction.DefenderToken != null
                && interaction.DefenderToken.IsGoalKeeper);
    }

    public static GroundPassValidationResult ValidateStandardPassPath(
        HexGrid hexGrid,
        Ball ball,
        HexCell targetHex,
        int maxDistance,
        bool isQuickThrow = false,
        bool ignoreMaxDistance = false,
        bool suppressInterceptions = false,
        bool logFailures = true
    )
    {
        HexCell ballHex = ball != null ? ball.GetCurrentHex() : null;
        if (ballHex == null || targetHex == null)
        {
            if (logFailures)
            {
                Debug.LogError("Ball or target hex is null!");
            }

            return new GroundPassValidationResult(false, false, null, PassValidationFailureReason.NullTarget);
        }

        int distanceBetweenHexes = HexGridUtils.GetHexStepDistance(ballHex, targetHex);
        if (!ignoreMaxDistance && distanceBetweenHexes > maxDistance)
        {
            if (logFailures)
            {
                Debug.LogWarning($"Pass is out of range. Maximum steps allowed: {maxDistance}. Current steps: {distanceBetweenHexes}");
            }

            return new GroundPassValidationResult(false, false, null, PassValidationFailureReason.OutOfRange);
        }

        List<HexCell> pathHexes = CalculateThickPath(hexGrid, ballHex, targetHex, ball.PhysicalRadius);

        if (isQuickThrow)
        {
            if (targetHex.isDefenseOccupied)
            {
                if (logFailures)
                {
                    Debug.Log($"Quick throw target blocked by defender at hex: {targetHex.coordinates}");
                }

                return new GroundPassValidationResult(false, false, pathHexes, PassValidationFailureReason.TargetOccupiedByDefender);
            }
        }
        else
        {
            foreach (HexCell hex in pathHexes)
            {
                if (hex != null && hex.isDefenseOccupied)
                {
                    if (logFailures)
                    {
                        Debug.Log($"Path blocked by defender at hex: {hex.coordinates}");
                    }

                    return new GroundPassValidationResult(false, false, pathHexes, PassValidationFailureReason.BlockedByDefender);
                }
            }
        }

        bool isDangerous = !suppressInterceptions
            && BuildOrderedInterceptionCandidates(
                hexGrid,
                ball,
                targetHex,
                isQuickThrow: isQuickThrow
            ).Count > 0;

        return new GroundPassValidationResult(true, isDangerous, pathHexes, PassValidationFailureReason.None);
    }

    internal static bool IsLegalTarget(HexCell origin, HexCell target, float ballRadius, int maxDistance,
        IReadOnlyList<HexCell> defenders, bool isQuickThrow = false, bool ignoreMaxDistance = false)
    {
        if (origin == null || target == null
            || !ignoreMaxDistance && HexGridUtils.GetHexStepDistance(origin, target) > maxDistance)
            return false;
        if (isQuickThrow) return !target.isDefenseOccupied;

        var a = origin.coordinates;
        var b = target.coordinates;
        int minX = Mathf.Min(a.x, b.x) - 1, maxX = Mathf.Max(a.x, b.x) + 1;
        int minZ = Mathf.Min(a.z, b.z) - 1, maxZ = Mathf.Max(a.z, b.z) + 1;
        Vector3 startCenter = origin.GetHexCenter(), endCenter = target.GetHexCenter();
        Vector2 start = new(startCenter.x, startCenter.z), end = new(endCenter.x, endCenter.z);
        Vector2[] capsule = null;
        foreach (var defender in defenders)
        {
            if (defender == origin) continue;
            var coordinates = defender.coordinates;
            if (coordinates.x < minX || coordinates.x > maxX || coordinates.z < minZ || coordinates.z > maxZ)
                continue;
            if (DiscPathGeometry.CapsuleCoversPathHex(start, end, ballRadius, PathHexPolygon(defender), ref capsule))
                return false;
        }
        return true;
    }

    public static string GetValidationFailureInstruction(PassValidationFailureReason failureReason)
    {
        return failureReason switch
        {
            PassValidationFailureReason.OutOfRange => "Pass invalid: out of range.",
            PassValidationFailureReason.BlockedByDefender => "Pass invalid: blocked by defender.",
            PassValidationFailureReason.TargetOccupiedByDefender => "Pass invalid: target occupied by defender.",
            PassValidationFailureReason.TargetExcludedFromNextTouch => "Pass invalid: the set-piece taker cannot be the next player to touch the ball.",
            PassValidationFailureReason.TargetOffside => "Pass invalid: the target player is in an offside position.",
            PassValidationFailureReason.NullTarget => "Pass invalid: no valid target selected.",
            _ => string.Empty,
        };
    }

    public static List<GroundInterceptionCandidate> BuildOrderedInterceptionCandidates(
        HexGrid hexGrid,
        Ball ball,
        HexCell targetHex,
        IEnumerable<HexCell> candidateDefenders = null,
        bool isQuickThrow = false,
        IEnumerable<HexCell> blockingDefenderHexes = null
    )
    {
        HexCell ballHex = ball != null ? ball.GetCurrentHex() : null;
        if (ballHex == null || targetHex == null)
        {
            return new List<GroundInterceptionCandidate>();
        }

        List<HexCell> pathHexes = CalculateThickPath(hexGrid, ballHex, targetHex, ball.PhysicalRadius);
        List<HexCell> relevantInterceptionHexes = GetRelevantInterceptionHexes(pathHexes, targetHex, isQuickThrow);
        HashSet<HexCell> relevantInterceptionHexSet = new HashSet<HexCell>(relevantInterceptionHexes);
        HashSet<HexCell> blockingHexSet = blockingDefenderHexes != null
            ? new HashSet<HexCell>(blockingDefenderHexes.Where(hex => hex != null))
            : new HashSet<HexCell>();

        IEnumerable<HexCell> defendersToEvaluate = candidateDefenders ?? hexGrid.GetDefenderHexes();
        List<GroundInterceptionCandidate> orderedCandidates = new List<GroundInterceptionCandidate>();

        foreach (HexCell defenderHex in defendersToEvaluate.Where(hex => hex != null))
        {
            PlayerToken defenderToken = defenderHex.occupyingToken;
            if (defenderToken == null)
            {
                continue;
            }

            bool isBlockingPath = blockingHexSet.Contains(defenderHex);
            List<HexCell> influencedHexes = defenderHex
                .GetNeighbors(hexGrid)
                .Where(hex => hex != null && relevantInterceptionHexSet.Contains(hex))
                .ToList();

            if (isBlockingPath)
            {
                influencedHexes.Add(defenderHex);
            }

            if (influencedHexes.Count == 0)
            {
                continue;
            }

            HexCell closestInterceptionHex = influencedHexes
                .Distinct()
                .OrderBy(hex => HexGridUtils.GetHexStepDistance(ballHex, hex))
                .ThenBy(hex => hex.coordinates.x)
                .ThenBy(hex => hex.coordinates.z)
                .First();

            orderedCandidates.Add(new GroundInterceptionCandidate
            {
                DefenderHex = defenderHex,
                DefenderToken = defenderToken,
                ClosestInterceptionHex = closestInterceptionHex,
                ClosestInterceptionDistanceFromBall = HexGridUtils.GetHexStepDistance(ballHex, closestInterceptionHex),
                DefenderDistanceFromBall = HexGridUtils.GetHexStepDistance(ballHex, defenderHex),
                IsBlockingPath = isBlockingPath,
            });
        }

        return orderedCandidates
            .OrderBy(candidate => candidate.ClosestInterceptionDistanceFromBall)
            .ThenBy(candidate => candidate.DefenderDistanceFromBall)
            .ThenBy(candidate => candidate.EffectiveTackling)
            .ThenBy(candidate => candidate.DefenderToken.playerName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public static List<GroundBallPathInteraction> BuildOrderedBallPathInteractions(
        HexGrid hexGrid,
        Ball ball,
        GoalKeeperManager goalKeeperManager,
        HexCell targetHex,
        IEnumerable<HexCell> candidateDefenders = null,
        bool isQuickThrow = false,
        IEnumerable<HexCell> blockingDefenderHexes = null,
        IEnumerable<PlayerToken> excludeOutfieldDefenders = null,
        bool includeGoalkeeperWall = true,
        bool includeGoalkeeperBoxMove = true,
        int minPathIndex = 0,
        bool isFirstTimePass = false
    )
    {
        HexCell ballHex = ball != null ? ball.GetCurrentHex() : null;
        if (hexGrid == null || ballHex == null || targetHex == null)
        {
            return new List<GroundBallPathInteraction>();
        }

        List<HexCell> pathHexes = CalculateThickPath(hexGrid, ballHex, targetHex, ball.PhysicalRadius);
        HashSet<PlayerToken> excludedDefenders = excludeOutfieldDefenders != null
            ? excludeOutfieldDefenders.Where(token => token != null).ToHashSet()
            : new HashSet<PlayerToken>();
        List<GroundBallPathInteraction> interactions = new();

        foreach (GroundInterceptionCandidate candidate in BuildOrderedInterceptionCandidates(
            hexGrid,
            ball,
            targetHex,
            candidateDefenders,
            isQuickThrow,
            blockingDefenderHexes))
        {
            if (candidate?.DefenderToken == null || excludedDefenders.Contains(candidate.DefenderToken))
            {
                continue;
            }

            int pathIndex = pathHexes.IndexOf(candidate.ClosestInterceptionHex);
            if (pathIndex < minPathIndex)
            {
                continue;
            }

            interactions.Add(new GroundBallPathInteraction
            {
                Type = GroundBallPathInteractionType.OutfieldInterception,
                InterceptionCandidate = candidate,
                DefenderToken = candidate.DefenderToken,
                DefenderHex = candidate.DefenderHex,
                InteractionHex = candidate.ClosestInterceptionHex,
                PathIndex = pathIndex,
                GkPenalty = 0
            });
        }

        PlayerToken defendingGK = hexGrid.GetDefendingGK();
        HexCell gkHex = defendingGK?.GetCurrentHex();
        if (!isQuickThrow && includeGoalkeeperWall && !excludedDefenders.Contains(defendingGK))
        {
            HexCell wallHex = GoalKeeperManager.SelectTrajectoryWallHex(pathHexes, defendingGK, gkHex,
                allowOutsideContact: true, minPathIndex: minPathIndex);
            if (wallHex != null)
            {
                bool usesHands = GoalKeeperManager.IsOwnPenaltyHex(defendingGK, wallHex);
                interactions.RemoveAll(interaction => interaction.DefenderToken == defendingGK);
                interactions.Add(new GroundBallPathInteraction
                {
                    Type = GroundBallPathInteractionType.GoalkeeperWallSave,
                    DefenderToken = defendingGK,
                    DefenderHex = gkHex,
                    InteractionHex = wallHex,
                    PathIndex = pathHexes.IndexOf(wallHex),
                    GkPenalty = usesHands && Mathf.Abs(gkHex.coordinates.z - wallHex.coordinates.z) == 3 ? -1 : 0,
                    WallNaturalSuccessRoll = !usesHands && wallHex == gkHex
                        && blockingDefenderHexes?.Contains(gkHex) == true ? 5 : 6,
                    PassRecoveryType = isFirstTimePass ? "ftp" : "standard"
                });
            }
        }

        if (!isQuickThrow && includeGoalkeeperBoxMove
            && goalKeeperManager != null
            && ballHex.isInPenaltyBox == 0)
        {
            for (int i = Mathf.Max(0, minPathIndex); i < pathHexes.Count; i++)
            {
                HexCell pathHex = pathHexes[i];
                if (pathHex == null || pathHex.isInPenaltyBox == 0)
                {
                    continue;
                }

                if (goalKeeperManager.CanOfferGKMoveForPenaltyBox(pathHex.isInPenaltyBox, pathHex, out PlayerToken boxMoveGk))
                {
                    interactions.Add(new GroundBallPathInteraction
                    {
                        Type = GroundBallPathInteractionType.GoalkeeperBoxMove,
                        DefenderToken = boxMoveGk,
                        DefenderHex = boxMoveGk != null ? boxMoveGk.GetCurrentHex() : null,
                        InteractionHex = pathHex,
                        PathIndex = i,
                        GkPenalty = 0
                    });
                }

                break;
            }
        }

        return interactions
            .Where(interaction => interaction != null && interaction.InteractionHex != null)
            .OrderBy(interaction => interaction.PathIndex)
            .ThenBy(interaction => GetInteractionPriority(interaction.Type))
            .ThenBy(interaction => interaction.DefenderToken != null ? interaction.DefenderToken.playerName : string.Empty, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static int GetInteractionPriority(GroundBallPathInteractionType type)
    {
        return type switch
        {
            GroundBallPathInteractionType.GoalkeeperBoxMove => 0,
            GroundBallPathInteractionType.OutfieldInterception => 2,
            GroundBallPathInteractionType.GoalkeeperWallSave => 3,
            _ => 10,
        };
    }

    public static List<HexCell> GetRelevantInterceptionHexes(List<HexCell> pathHexes, HexCell targetHex, bool isQuickThrow = false)
    {
        if (pathHexes == null)
        {
            return new List<HexCell>();
        }

        if (isQuickThrow)
        {
            return pathHexes.Where(hex => hex == targetHex).ToList();
        }

        return pathHexes
            .Where(hex => hex != null && !hex.isAttackOccupied)
            .ToList();
    }

    public static List<HexCell> CalculateThickPath(HexGrid hexGrid, HexCell startHex, HexCell endHex, float ballRadius)
    {
        if (hexGrid == null || startHex == null || endHex == null)
        {
            return new List<HexCell>();
        }

        if (ballRadius < 0f) throw new ArgumentOutOfRangeException(nameof(ballRadius));
        int from = GridIndex(hexGrid, startHex), to = GridIndex(hexGrid, endHex);
        if (from < 0 || to < 0) return FindThickPath(hexGrid, startHex, endHex, ballRadius);
        var key = (hexGrid.cells, from, to, ballRadius);
        if (!hexGrid.groundPaths.TryGetValue(key, out HexCell[] known))
        {
            if (hexGrid.groundPaths.Count >= HexGrid.GroundPathLimit) hexGrid.groundPaths.Clear();
            known = FindThickPath(hexGrid, startHex, endHex, ballRadius).ToArray();
            hexGrid.groundPaths[key] = known;
        }
        return new List<HexCell>(known);
    }

    private static int GridIndex(HexGrid grid, HexCell hex)
    {
        if (grid.cells == null) return -1;
        int x = hex.coordinates.x + grid.GridWidth / 2, z = hex.coordinates.z + grid.GridHeight / 2;
        int rows = grid.cells.GetLength(1);
        return x >= 0 && z >= 0 && x < grid.cells.GetLength(0) && z < rows && ReferenceEquals(grid.cells[x, z], hex)
            ? x * rows + z : -1;
    }

    private static List<HexCell> FindThickPath(HexGrid hexGrid, HexCell startHex, HexCell endHex, float ballRadius)
    {
        List<HexCell> path = new List<HexCell>();
        Vector3 startPos = startHex.GetHexCenter();
        Vector3 endPos = endHex.GetHexCenter();
        Vector2 start = new Vector2(startPos.x, startPos.z), end = new Vector2(endPos.x, endPos.z);
        Vector2[] capsule = DiscPathGeometry.BuildCapsulePolygon(start, end, ballRadius);
        List<HexCell> candidateHexes = GetCandidateGroundPathHexes(hexGrid, startHex, endHex);

        foreach (HexCell candidateHex in candidateHexes)
        {
            if (DiscPathGeometry.CapsuleCoversPathHex(start, end, ballRadius, PathHexPolygon(candidateHex), capsule))
            {
                path.Add(candidateHex);
            }
        }

        path.Remove(startHex);
        Vector3 lineDirection = endPos - startPos;
        float lineLengthSquared = lineDirection.sqrMagnitude;
        if (lineLengthSquared <= Mathf.Epsilon)
        {
            return path;
        }

        return path
            .OrderBy(hex => Vector3.Dot(hex.GetHexCenter() - startPos, lineDirection) / lineLengthSquared)
            .ThenBy(hex => DistanceFromPointToLine(hex.GetHexCenter(), startPos, endPos))
            .ThenBy(hex => hex.coordinates.x)
            .ThenBy(hex => hex.coordinates.z)
            .ToList();
    }

    private static Vector2[] PathHexPolygon(HexCell hex)
    {
        Vector3[] corners = hex.GetHexCorners();
        Vector2[] polygon = new Vector2[corners.Length];
        for (int i = 0; i < corners.Length; i++) polygon[i] = new Vector2(corners[i].x, corners[i].z);
        return polygon;
    }

    public static List<HexCell> GetCandidateGroundPathHexes(HexGrid hexGrid, HexCell startHex, HexCell endHex)
    {
        List<HexCell> candidates = new List<HexCell>();
        Vector3Int startCoords = startHex.coordinates;
        Vector3Int endCoords = endHex.coordinates;

        int minX = Mathf.Min(startCoords.x, endCoords.x) - 1;
        int maxX = Mathf.Max(startCoords.x, endCoords.x) + 1;
        int minZ = Mathf.Min(startCoords.z, endCoords.z) - 1;
        int maxZ = Mathf.Max(startCoords.z, endCoords.z) + 1;

        for (int x = minX; x <= maxX; x++)
        {
            for (int z = minZ; z <= maxZ; z++)
            {
                Vector3Int coords = new Vector3Int(x, 0, z);
                HexCell hex = hexGrid.GetHexCellAt(coords);
                if (hex != null)
                {
                    candidates.Add(hex);
                }
            }
        }

        return candidates;
    }

    private static float DistanceFromPointToLine(Vector3 point, Vector3 lineStart, Vector3 lineEnd)
    {
        Vector3 lineDirection = lineEnd - lineStart;
        float lineLength = lineDirection.magnitude;
        lineDirection.Normalize();

        float projectedLength = Mathf.Clamp(Vector3.Dot(point - lineStart, lineDirection), 0, lineLength);
        Vector3 closestPoint = lineStart + lineDirection * projectedLength;
        return Vector3.Distance(point, closestPoint);
    }
}
