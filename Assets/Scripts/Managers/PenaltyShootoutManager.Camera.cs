using UnityEngine;

public partial class PenaltyShootoutManager
{
    internal const float CelebrationHoldSeconds = 1.1f;
    internal const float WideShotSeconds = 1.5f;

    internal Vector3 ShootoutSpot => hexGrid.GetHexCenterForCoordinates(PenaltySpotCoordinates);
    internal Vector3 ShootoutCameraBase =>
        hexGrid.GetHexCenterForCoordinates(new Vector3Int(2 * GoalSign, 0, 0));
    internal Vector3 ShootoutGoal => hexGrid.GetHexCenterForCoordinates(new Vector3Int(20 * GoalSign, 0, 0));
    internal Vector3 CelebrationCorner =>
        hexGrid.GetHexCenterForCoordinates(new Vector3Int(17 * GoalSign, 0, winnerIsHome ? -11 : 11));

    internal bool TryGetCelebrationFraming(out Vector3 focus, out bool arrived)
    {
        focus = Vector3.zero;
        arrived = false;
        if (playerTokenManager == null || hexGrid == null) return false;

        Vector3 corner = CelebrationCorner;
        int count = 0;
        arrived = true;
        foreach (PlayerToken token in playerTokenManager.allTokens)
        {
            if (token == null || !token.isPlaying || token.isHomeTeam != winnerIsHome) continue;
            Vector3 position = token.transform.position;
            focus += position;
            HexCell hex = token.GetCurrentHex();
            arrived &= hex != null && (hex.GetHexCenter() - corner).sqrMagnitude < 10f;
            count++;
        }

        if (count == 0) return false;
        focus = Vector3.Lerp(focus / count, corner, .25f);
        return true;
    }
}
