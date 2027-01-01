using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Store coordinates as if attacking left to right, independent of the current half.
[System.Serializable]
public sealed class KickoffFormationMemory
{
    [System.Serializable]
    public sealed class Position
    {
        public bool home, taking;
        public int jersey, x, z;
    }

    public List<Position> positions = new();

    private static Vector3Int Orient(Vector3Int cell, MatchManager.TeamAttackingDirection direction)
    {
        // Odd columns have a half-row offset, so a half turn maps z to -z-1.
        return direction == MatchManager.TeamAttackingDirection.LeftToRight
            ? cell : new Vector3Int(-cell.x, 0, -cell.z - (cell.x & 1));
    }

    public void Remember(MatchManager match, bool home)
    {
        bool taking = home == (match.teamInAttack == MatchManager.TeamInAttack.Home);
        var direction = home ? match.homeTeamDirection : match.awayTeamDirection;
        positions.RemoveAll(p => p.home == home && p.taking == taking);
        foreach (var token in match.playerTokenManager.GetPlayingTokens(home))
        {
            if (token.isSentOff || token.GetCurrentHex() == null) continue;
            var cell = Orient(token.GetCurrentHex().coordinates, direction);
            positions.Add(new Position { home = home, taking = taking, jersey = token.jerseyNumber, x = cell.x, z = cell.z });
        }
    }

    public void Substitute(bool home, int outgoing, int incoming)
    {
        foreach (var p in positions)
            if (p.home == home && p.jersey == outgoing) p.jersey = incoming;
    }

    public Dictionary<PlayerToken, HexCell> Resolve(MatchManager match, List<PlayerToken> players, bool taking)
    {
        if (players.Count == 0) return null;
        bool home = players[0].isHomeTeam;
        if (!match.IsOnlineAuthorityControlled && AIManager.ResolveRoomPersona(match.gameData.gameSettings,
            home ? "Home" : "Away") != AIManager.RoomPersona.AskHuman) return null;

        var direction = home ? match.homeTeamDirection : match.awayTeamDirection;
        var targets = new Dictionary<PlayerToken, HexCell>();
        foreach (var player in players)
        {
            var p = positions.FirstOrDefault(entry => entry.home == home && entry.taking == taking
                && entry.jersey == player.jerseyNumber);
            // Fall back as a team so a partial save cannot assign the same cell twice.
            if (p == null || p.x > 0 || (p.x == 0 && p.z == 0)) return null;
            var cell = match.hexGrid.GetHexCellAt(Orient(new Vector3Int(p.x, 0, p.z), direction), false);
            if (cell == null || cell.isOutOfBounds || cell.isInGoal != 0 || (!taking && cell.isInCircle == 5)
                || targets.ContainsValue(cell)) return null;
            targets.Add(player, cell);
        }
        return targets;
    }
}
