using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace CounterAttack.Online
{
    public sealed partial class OnlineBoardInput
    {
        private readonly HashSet<HexCell> publishedHintHexes=new();
        private readonly Dictionary<HexCell,float> publishedPreviewHeights=new();
        private readonly HashSet<HexCell> publishedGoalMarkers=new();
        private readonly HashSet<HexCell> passHoverHexes = new();
        private HexCell passHoverOrigin, passHoverTarget;
        private long passHoverRevision = -1;
        private bool passHoverDangerous;
        private readonly List<HexCell> shotHoverPath = new();
        private HexCell shotHoverOrigin, shotHoverTarget;
        private string shotHoverReason;
        private Vector3 publishedGoalBallPose;
        private readonly RepositionHighlights publishedReposition = new();

        private void ClearPublishedHighlights()
        {
            publishedReposition.Select(null);
            foreach (var hex in publishedHintHexes)
                if (hex != null) hex.ClearRaisedGoalTarget();
            foreach(var item in publishedPreviewHeights)if(item.Key!=null)
            {
                item.Key.SetCommittedGoalTarget(false);var position=item.Key.transform.position;position.y=item.Value;item.Key.transform.position=position;
            }
            publishedPreviewHeights.Clear();publishedGoalMarkers.Clear();
            foreach(var hex in publishedHintHexes)if(hex!=null)hex.ResetHighlight();
            publishedHintHexes.Clear();
        }
        private void RefreshPublishedHighlights(OnlineGroundPassState publication)
        {
            ClearPublishedHighlights();
            if(!isActiveAndEnabled || board==null || !board.liveFullRoom)return;
            if(publication==null || publication.connectionHeld || publication.isSharedPaused || publication.stage=="blocked")return;
            if (!OnlineRoomSession.IsGuest) return;

            // The snapshot includes the selected actor even on the first frame after reconnect.
            if (publication.selectedPlayer != null
                && publication.stage is "kickoff.setup" or "set-piece.target" or "final-third.target")
                publishedReposition.Select(board.tokens.FirstOrDefault(player =>
                    OnlineRollPublication.ActorId(player) == publication.selectedPlayer));

            // Replicate the authority's gameplay previews without deriving colors from legal actions.
            foreach(var preview in publication.hexPreviews??System.Array.Empty<OnlineHexPreview>())
            {
                var hex=board.grid.GetHexCellAt(new Vector3Int(preview.x,0,preview.z));if(hex==null)continue;
                if(preview.committedGoal || Mathf.Abs(hex.transform.position.y-preview.height)>.000001f)publishedPreviewHeights[hex]=hex.transform.position.y;
                if(preview.committedGoal)publishedGoalMarkers.Add(hex);
                hex.SetCommittedGoalTarget(preview.committedGoal);
                if (hex.isInGoal != 0 && preview.IsRaisedGoalPreview)
                    hex.HighlightRaisedGoalTarget(preview.reason, preview.height, preview.darkness);
                else
                {
                    var position = hex.transform.position;
                    position.y = preview.height;
                    hex.transform.position = position;
                    hex.HighlightHex(preview.reason, preview.darkness);
                }
                publishedHintHexes.Add(hex);
            }
        }

        private void PresentGroundPassHover(HexCell target, bool? peerDanger = null)
        {
            var origin = board?.match?.ball?.GetCurrentHex();
            if (origin == null) target = null;

            long revision = state?.revision ?? -1;
            if (target == passHoverTarget && origin == passHoverOrigin && revision == passHoverRevision
                && (target == null || peerDanger == null || peerDanger == passHoverDangerous)) return;
            foreach (var hex in passHoverHexes) if (hex != null) hex.SetLocalPassPreview(null);
            passHoverHexes.Clear();
            passHoverTarget = target;
            passHoverOrigin = origin;
            passHoverRevision = revision;
            if (target == null) return;

            var match = board.match;
            bool safeKickoff = state.kickoffGroundPass && GroundPassCommon.IsInAttackingTeamOwnHalf(match, target);
            passHoverDangerous = peerDanger ?? (!safeKickoff && GroundPassCommon.CountDangerousInteractions(
                GroundPassCommon.BuildOrderedBallPathInteractions(board.grid, match.ball, match.groundBallManager.goalKeeperManager, target,
                    isQuickThrow: state.gameState == nameof(MatchManager.GameState.QuickThrow))) > 0);
            var selected = state.hasSelectedTarget
                ? board.grid.GetHexCellAt(new Vector3Int(state.selectedX, 0, state.selectedZ)) : null;

            passHoverHexes.UnionWith(GroundPassCommon.CalculateThickPath(board.grid, origin, target, match.ball.PhysicalRadius));
            passHoverHexes.Add(target);
            foreach (var hex in passHoverHexes)
                if (hex != null) hex.SetLocalPassPreview(GroundPassCommon.HoverPreviewReason(hex, target, selected, passHoverDangerous));
        }

        private string AssistedHoverAction(HexCell hex, out bool passPath)
        {
            passPath = false;
            if (hex == null || board == null || !board.liveFullRoom) return null;
            var action = OnlineBoardActionPicker.Hex(state, hex.coordinates.x, hex.coordinates.z);
            if (action == null) return null;

            var actionKind = action.Substring(0, action.IndexOf(':'));
            if (actionKind == "long.keeper.move") return action;
            if (board.match.difficulty_level >= 3)
                return actionKind is "final-third.target" or "movement.target" or "high.move"
                    or "ftp.move" or "keeper.move" or "high.keeper.move" or "shot.move" or "duel.target"
                    or "ground.target" or "ftp.target" or "high.target" or "long.target" or "header.target"
                    ? action : null;
            passPath = board.match.difficulty_level == 1 && actionKind is ("ground.target" or "ftp.target");
            bool assisted = actionKind switch
            {
                "ground.target" or "ftp.target" => true,
                "ftp.move" => board.match.difficulty_level == 2,
                "long.target" or "high.target" or "penalty.target" or "throw.target" => true,
                "set-piece.target" or "kickoff.move" or "final-third.target" => true,
                "shot.target" => board.match.difficulty_level == 2,
                "shot.move" => hex.BasePreviewHighlight.Reason != null,
                "header.target" => hex.BasePreviewHighlight.Reason is "HeaderTargetFree" or "HeaderTargetRisk",
                _ => hex.BasePreviewHighlight.Reason is "PaceAvailable" or "PaceRisk" or "DangerousTackle" or "reposition"
            };
            return assisted ? action : null;
        }

        private void PresentTargetHover(HexCell hex)
        {
            localHoveredHex = hex;
            if (OnlineRoomSession.IsSpectator) return;
            var targetAction = AssistedHoverAction(hex, out bool passPath);
            bool legalTarget = targetAction != null && board.controls?.CanSubmitAction(targetAction) == true;
            if (state?.owner == board?.localTeam.ToString()) PresentGroundPassHover(legalTarget && passPath ? hex : null);
            var goalAction = GoalHoverAction(hex);
            SetLocalGoalHover((hex != null && hex.IsRaisedGoalTarget && !hex.IsCommittedGoalTarget
                && state is { connectionHeld: false, isSharedPaused: false })
                || (legalTarget && !passPath)
                || (goalAction != null && board.controls?.CanSubmitAction(goalAction) == true) ? hex : null);
            RefreshShotHoverPath();
        }

        private void RefreshShotHoverPath()
        {
            HexCell origin = null;
            HexCell target = null;
            if (isActiveAndEnabled && board?.match?.difficulty_level == 1
                && state is { connectionHeld: false, isSharedPaused: false, hasSelectedTarget: false, ballOnBoard: true }
                && state.stage is "shot.confirm" or "shot.target" or "set-piece.execution")
            {
                bool ownsDecision = state.owner == board.localTeam.ToString();
                var hovered = ownsDecision ? localGoalHover : remoteGoalHover;
                if (GoalHoverAction(hovered) != null)
                {
                    origin = board.grid.GetHexCellAt(new Vector3Int(state.ballX, 0, state.ballZ));
                    target = hovered;
                }
            }

            PresentShotHoverPath(origin, target);
        }

        private void PresentShotHoverPath(HexCell origin, HexCell target)
        {
            string reason = null;
            if (target != null)
            {
                var coordinates = target.coordinates;
                bool risky = state.hexPreviews?.Any(preview => preview.RiskyShotPath
                    && preview.x == coordinates.x && preview.z == coordinates.z) == true;
                reason = risky ? "dangerousPass" : "ballPath";
            }
            if (origin == shotHoverOrigin && target == shotHoverTarget && reason == shotHoverReason) return;
            foreach (var hex in shotHoverPath)
                if (hex != null) hex.SetOnlineShotPathHover(null);
            shotHoverPath.Clear();
            shotHoverOrigin = origin;
            shotHoverTarget = target;
            shotHoverReason = reason;
            if (origin == null || target == null) return;
            var path = board.grid.GetPrecomputedShotPath(origin, target);
            if (path == null) return;

            foreach (var hex in path)
            {
                if (hex == null || hex == target) continue;
                hex.SetOnlineShotPathHover(reason);
                shotHoverPath.Add(hex);
            }
        }
        internal void SynchronizePreviewMarkerPose()
        {if(board!=null && publishedGoalMarkers.Count>0)publishedGoalBallPose=board.displayedBall.position;}
        internal void AdvancePreviewMarkers()
        {
            if(board==null || publishedGoalMarkers.Count==0 || (board.displayedBall.position-publishedGoalBallPose).sqrMagnitude<=.0000000001f)return;
            foreach(var hex in publishedGoalMarkers)if(hex!=null)hex.SetCommittedGoalTarget(false);
            publishedGoalMarkers.Clear();
        }
        private void OnDisable(){localHoveredHex=null;SetLocalGoalHover(null);PresentPeerHover(null);PresentGroundPassHover(null);ClearPublishedHighlights();}
    }
}
