using System;
using System.Linq;
using System.Text;
using Newtonsoft.Json;
using UnityEngine;

namespace CounterAttack.Online
{
    // This is an independent wire contract. Never serialize a manager frame
    // directly or copy a nested manager object that carries choices or commands.
    public static class OnlineSpectatorRoomWire
    {
        // The live viewer baseline survives game releases. Any future incompatible
        // format needs a separate contract and continued support for this baseline.
        public const int Version = 2;
        public const int MaxBytes = 65536;

        public static bool TryEncode(OnlineGroundPassState state, MatchManager.GameSettings settings,
            long sequence, out byte[] payload) =>
            TryEncode(state, settings, state?.matchId, sequence, out payload);

        internal static bool TryEncode(OnlineGroundPassState state, MatchManager.GameSettings settings,
            string spectatorMatchId, long sequence, out byte[] payload, Vector3Int? hoveredGoal = null,
            OnlineRoomPointer homePointer = null, OnlineRoomPointer awayPointer = null,
            OnlineGroundPassMessage report = null, OnlineHexPreview[] spectatorPreviews = null)
        {
            payload = null;
            if (state?.catalogId != OnlineFullRoomBootstrap.Catalog || !OnlineProtocolIds.IsValid(spectatorMatchId)
                || sequence < 1 || settings == null)
                return false;

            bool live = !state.isSharedPaused && !state.connectionHeld && !state.matchComplete && state.stage != "blocked";
            var previews = spectatorPreviews ?? state.hexPreviews;
            var hexPreviews = live && OnlineHexPreview.Valid(previews, spectator: true) ? previews : null;
            var goalTargets = hexPreviews?.Where(hex => hex.IsRaisedGoalPreview).ToArray();
            var goalHover = hoveredGoal is Vector3Int goal
                ? goalTargets?.FirstOrDefault(hex => hex.x == goal.x && hex.z == goal.z) : null;
            var activePointer = state.owner == "Home" ? homePointer : state.owner == "Away" ? awayPointer : null;
            var targetHover = live && activePointer?.targetRevision == state.revision && activePointer.Valid()
                && activePointer.icon != 2 && activePointer.targetX is int tx && activePointer.targetZ is int tz
                ? new { x = tx, z = tz, dangerous = activePointer.targetPathDangerous } : null;
            var publication = new
            {
                version = Version,
                matchId = spectatorMatchId,
                sequence,
                stage = "room",
                homePointer = homePointer?.PublicGeometry(),
                awayPointer = awayPointer?.PublicGeometry(),
                home = new { name = settings.homeTeamName, stats = state.homeStats, scorers = Goals(state.homeScorers) },
                away = new { name = settings.awayTeamName, stats = state.awayStats, scorers = Goals(state.awayScorers) },
                settings = new
                {
                    settings.homeKit, settings.awayKit, settings.homeGKKit, settings.awayGKKit,
                    settings.halfDuration, settings.numberOfHalfs, settings.referee, settings.matchType,
                    settings.playerAssistance, settings.weatherConditions, settings.fixtureLighting, settings.ballColor,
                    settings.tiebreaker
                },
                state.homeDirection, state.awayDirection, state.possessionTeam, state.attackHasPossession,
                state.gameState, state.lastTouch,
                shotPath = live && !state.hasSelectedTarget && state.stage is ("shot.confirm" or "shot.target" or "set-piece.execution"),
                state.kickoffGroundPass,
                targetHover,
                finalThirdLabelSide = live && state.finalThirdLabelSide is -1 or 1 ? state.finalThirdLabelSide : 0,
                state.finalThirdLabelHome,
                movementPanel = OnlineMovementPanelFrame.Valid(state.movementPanel) ? state.movementPanel : null,
                movementTokenStatus = state.tokens != null && OnlineMovementTokenStatusFrame.Valid(state.movementTokenStatus, state.tokens)
                    ? state.movementTokenStatus : null,
                clock = new { state.half, state.regulationSeconds, running = state.clockRunning,
                    state.halfExpired, state.stoppageDetermined, state.stoppageTotal, state.stoppageRemaining, state.endHalfSeconds },
                paused = state.isSharedPaused,
                held = state.connectionHeld,
                state.matchComplete,
                fullTimeReport = state.matchComplete && report != null ? new
                {
                    report.kind, matchId = spectatorMatchId, report.revision, report.sequence,
                    report.reportPartCount, report.reportExpandedBytes, report.digest, report.reportChunk
                } : null,
                ball = state.ballOnBoard ? new { x = state.ballX, z = state.ballZ } : null,
                pose = PublicMotion(state),
                goalTargets = goalTargets?.Select(hex => new { hex.x, hex.z, r = hex.reason, y = hex.height }),
                hexPreviews = hexPreviews?.GroupBy(hex => hex.reason).Select(group => new
                {
                    reason = group.Key,
                    hexes = group.Select(hex => new
                    {
                        hex.x, hex.z,
                        y = hex.height != 0 ? (float?)hex.height : null,
                        d = hex.darkness != 0 ? (float?)hex.darkness : null,
                        g = hex.committedGoal ? (bool?)true : null,
                        risk = hex.RiskyShotPath ? (bool?)true : null
                    })
                }),
                instruction = live && OnlineInstructionObservation.Valid(state.instruction)
                    ? state.instruction : null,
                goalHover = goalHover == null ? null : new { goalHover.x, goalHover.z },
                movementAvailableHexes = live
                    && OnlineMovementAvailableHex.Valid(state.MovementAvailableHexes)
                    ? state.MovementAvailableHexes?.Select(hex => new { hex.x, hex.z }) : null,
                players = (state.tokens ?? Array.Empty<OnlineGroundPassTokenState>())
                    .Where(token => token?.runtime != null)
                    .Select(token => new
                    {
                        token.id,
                        name = token.runtime.playerName,
                        team = token.runtime.teamSide,
                        jersey = token.runtime.jerseyNumber,
                        playing = token.runtime.isPlaying,
                        keeper = token.runtime.isGoalKeeper,
                        booked = token.runtime.isBooked,
                        sentOff = token.runtime.isSentOff,
                        injured = token.runtime.isInjured,
                        token.runtime.wasSubbedOn, token.runtime.wasSubbedOff,
                        token.visible,
                        token.hasRecordedPlayerStats,
                        position = token.onBoard && token.visible ? new { token.x, token.z } : null,
                        attributes = new
                        {
                            token.runtime.pace, token.runtime.dribbling, token.runtime.highPass,
                            token.runtime.resilience, token.runtime.heading, token.runtime.shooting,
                            token.runtime.tackling, token.runtime.aerial, token.runtime.saving, token.runtime.handling
                        },
                        stats = token.playerStats
                    }),
                coin = PublicCoin(state.coin),
                dice = PublicDice(state.rollPanel),
                announcements = state.banners?.events?.Where(entry => entry != null)
                    .Select(entry => new { entry.sequence, entry.kind, entry.detail }),
                shootout = state.shootout == null ? null : new
                {
                    state.shootout.selecting, state.shootout.homePreGoals, state.shootout.awayPreGoals,
                    state.shootout.homeScore, state.shootout.awayScore,
                    state.shootout.homeResults, state.shootout.awayResults, state.shootout.complete, state.shootout.active,
                    shooter = state.shootout.active && state.tokens?.Any(token => token?.id == state.shootout.shooter) == true
                        ? state.shootout.shooter : null,
                    winnerHome = state.shootout.complete ? (bool?)state.shootout.winnerIsHome : null
                }
            };

            return TryEncodePublication(publication, out payload);
        }

        private static object PublicMotion(OnlineGroundPassState state)
        {
            var pose = state.roomPose;
            if (pose == null || !state.ShouldStreamPresentation()) return null;
            var visible = (state.tokens ?? Array.Empty<OnlineGroundPassTokenState>())
                .Where(token => token?.onBoard == true && token.visible).Select(token => token.id).ToHashSet();
            return new
            {
                ball = state.ballOnBoard && state.ballMoving ? new { x = pose.ballX, y = pose.ballY, z = pose.ballZ } : null,
                players = state.playerMoving ? pose.players?.Where(player => player != null && visible.Contains(player.id))
                    .Select(player => new { player.id, player.x, player.y, player.z }) : null
            };
        }

        internal static bool TryEncodePublication(object publication, out byte[] payload)
        {
            payload = null;
            var bytes = Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(publication,
                new JsonSerializerSettings { NullValueHandling = NullValueHandling.Ignore }));
            if (bytes.Length > MaxBytes) return false;
            payload = bytes;
            return true;
        }

        private static object Goals(MatchManager.GoalEvent[] goals) =>
            (goals ?? Array.Empty<MatchManager.GoalEvent>()).Where(goal => goal != null)
                .Select(goal => new { goal.scorer, goal.minute, goal.minuteLabel, goal.isPenalty, goal.assist });

        private static object PublicCoin(OnlineCoinTossSnapshot coin) => coin?.Valid() != true ? null : new
        {
            coin.purpose, coin.stage, coin.homeRoll, coin.awayRoll, coin.choosingHome,
            winnerHome = coin.hasWinner ? (bool?)coin.winnerHome : null
        };

        private static uint PackColor(Color32 color) =>
            (uint)color.r << 24 | (uint)color.g << 16 | (uint)color.b << 8 | color.a;

        private static object PublicDice(OnlineRollPanelFrame panel)
        {
            if (panel?.dice == null || panel.diceAnimating?.Length != panel.dice.Length) return null;
            bool hasPresentation = panel.Valid();
            return new
            {
                labels = hasPresentation ? panel.labels : null,
                labelColors = hasPresentation ? panel.labelColors.Select(PackColor) : null,
                imageColors = hasPresentation ? panel.imageColors.Select(PackColor) : null,
                imageEnabled = hasPresentation ? panel.imageEnabled : null,
                panel.panel,
                panel.active, panel.duelExpanded, panel.recoveryAttached, panel.attackColumnX,
                faces = panel.dice.Select((value, index) =>
                {
                    bool rolling = panel.diceAnimating[index];
                    return new { rolling, value = rolling ? 0 : value,
                        jackpot = rolling && hasPresentation && panel.diceAllowJackpot[index] };
                })
            };
        }
    }
}
