using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Newtonsoft.Json;
namespace CounterAttack.Online
{
    public sealed class OnlineMovementAvailableHex
    {
        public int x, z;

        internal static bool Valid(OnlineMovementAvailableHex[] values)
        {
            if (values == null) return true;
            if (values.Length > 22) return false;
            var coordinates = new HashSet<Vector2Int>();
            return values.All(hex => hex != null && hex.x is >= -25 and <= 24 && hex.z is >= -19 and <= 18
                && coordinates.Add(new Vector2Int(hex.x, hex.z)));
        }
    }

    [Serializable]
    public sealed class OnlineHexPreview
    {
        public const int Limit=1900;
        public int x,z;
        [JsonProperty("r")] public string reason;
        [JsonProperty("d")] public float darkness;
        [JsonProperty("y")] public float height;
        [JsonProperty("g")] public bool committedGoal;
        // A JSON-only display hint keeps it outside the Unity recovery digest.
        [JsonProperty("risk", DefaultValueHandling = DefaultValueHandling.Ignore)]
        public bool RiskyShotPath { get; set; }
        internal bool IsRaisedGoalPreview => height > 0 && reason is ("CanShootFrom" or "MovementGoal");
        private static readonly HashSet<string> Reasons=new(StringComparer.Ordinal){"passTarget","passTargetCommitted","ballPath","dangerousPass","impossiblePass",
            "ShotSaveHex","highPass","longPass","longPassDifficult","PaceAvailable","PaceRisk","DangerousTackle","MovementGoal","HeaderTargetFree","HeaderTargetRisk",
            "DefenderZOI","reposition","nutmeggableDef","CanShootFrom"};
        private static bool SpectatorReason(string reason) => reason is "ReachOverlayAttacker" or "ReachOverlayDefender"
            or "ReachOverlayDribblerSafe" or "FreeKickSelectedMoveHover" or "MovementDestinationHover";
        public static bool Shareable(string reason)=>reason!=null && Reasons.Contains(reason);
        public static bool Valid(OnlineHexPreview[] values) => Valid(values, spectator: false);

        internal static bool Valid(OnlineHexPreview[] values, bool spectator)
        {
            if(values==null)return true;if(values.Length>Limit)return false;var seen=new HashSet<Vector2Int>();
            foreach(var p in values)
                if(p==null || p.x< -25 || p.x>24 || p.z< -19 || p.z>18 || !(Shareable(p.reason) || spectator && SpectatorReason(p.reason))
                    || p.RiskyShotPath && p.reason != "CanShootFrom"
                    || float.IsNaN(p.darkness) || float.IsInfinity(p.darkness) || p.darkness<0 || p.darkness>10
                    || float.IsNaN(p.height) || float.IsInfinity(p.height) || p.height< -1 || p.height>1 || !seen.Add(new Vector2Int(p.x,p.z)))return false;
            return true;
        }
        internal static OnlineHexPreview[] CaptureSpectator(HexGrid grid, OnlineHexPreview[] published)
        {
            var cells = grid?.highlightedHexes;
            if (cells == null) return published;
            var baseline = published ?? Array.Empty<OnlineHexPreview>();
            var additional = cells.Where(hex => hex != null && hex.hexRenderer != null)
                .Distinct().Select(hex =>
                {
                    var (reason, darkness) = hex.BasePreviewHighlight;
                    return !SpectatorReason(reason) ? null : new OnlineHexPreview
                    {
                        x = hex.coordinates.x, z = hex.coordinates.z, reason = reason,
                        darkness = darkness, height = hex.transform.position.y
                    };
                }).Where(preview => preview != null).ToArray();
            if (additional.Length == 0) return published;
            var coordinates = additional.Select(hex => new Vector2Int(hex.x, hex.z)).ToHashSet();
            var combined = baseline.Where(hex => !coordinates.Contains(new Vector2Int(hex.x, hex.z)))
                .Concat(additional).ToArray();
            return Valid(combined, spectator: true) ? combined : published;
        }

        public static OnlineHexPreview[] Capture(HexGrid grid, HexCell selected, IEnumerable<HexCell> headerAtGoalTargets = null,
            Func<HexCell, bool> shotPathRisk = null)
        {
            var result = (grid.highlightedHexes ?? new List<HexCell>()).Append(selected)
                .Concat(headerAtGoalTargets ?? Enumerable.Empty<HexCell>())
                .Where(hex => hex != null && hex.hexRenderer != null && grid.GetHexCellAt(hex.coordinates) == hex)
                .Distinct().OrderBy(hex => hex.coordinates.x).ThenBy(hex => hex.coordinates.z)
                .Select(hex =>
                {
                    // Local hover can change a raised target's fill while the base preview stays shared.
                    var (reason, darkness) = hex.BasePreviewHighlight;
                    if (!Shareable(reason)) reason = hex.IsCommittedGoalTarget ? "passTargetCommitted" : null;
                    return reason == null ? null : new OnlineHexPreview
                    {
                        x = hex.coordinates.x,
                        z = hex.coordinates.z,
                        reason = reason,
                        darkness = darkness,
                        height = hex.transform.position.y,
                        committedGoal = hex.IsCommittedGoalTarget,
                        RiskyShotPath = reason == "CanShootFrom" && shotPathRisk?.Invoke(hex) == true
                    };
                })
                .Where(preview => preview != null).ToArray();
            if (!Valid(result)) throw new InvalidOperationException("Online hex preview exceeds its bounded contract");
            return result;
        }
    }
}
