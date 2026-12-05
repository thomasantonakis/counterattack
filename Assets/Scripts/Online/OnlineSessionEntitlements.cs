using CounterAttack.SteamIntegration;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json;

namespace CounterAttack.Online
{
    public enum OnlineSharingPolicy { IndividualOwnership, EitherParticipantOwns, BothParticipantsOwn, HostOwns }

    public sealed class OnlineOwnershipReport
    {
        public int policyVersion;
        public long revision;
        public EntitlementAvailability? availability;
        public bool? baseAuthorized, enforce;
        public string[] owned;
    }

    // An independently verified source can replace the development report as the
    // input to permission calculation. Trust provenance is assigned locally.
    public interface IOnlineParticipantOwnership
    {
        EntitlementOwnership GetOwnership(string entitlementId);
    }

    public sealed class OnlineSessionPermissions
    {
        private readonly IOnlineParticipantOwnership host, guest;
        private readonly IReadOnlyDictionary<string, ContentEntitlement> catalog;
        private readonly OnlineTeam hostTeam;
        public string Agreement { get; }
        public string HostAccount { get; }
        public string GuestAccount { get; }
        public bool Enforce { get; }
        public bool BaseAuthorized => Ownership(EntitlementManager.BaseGame, hostTeam) == EntitlementOwnership.Owned;

        internal OnlineSessionPermissions(string agreement, string hostAccount, string guestAccount, OnlineTeam hostTeam,
            IReadOnlyDictionary<string, ContentEntitlement> catalog, IOnlineParticipantOwnership host,
            IOnlineParticipantOwnership guest, bool enforce)
        {
            Agreement = agreement;
            HostAccount = hostAccount;
            GuestAccount = guestAccount;
            this.hostTeam = hostTeam;
            this.catalog = catalog;
            this.host = host;
            this.guest = guest;
            Enforce = enforce;
        }

        public static OnlineSharingPolicy PolicyFor(string contentType) => contentType switch
        {
            "base" => OnlineSharingPolicy.BothParticipantsOwn,
            "player_cards" or "international_teams" => OnlineSharingPolicy.EitherParticipantOwns,
            _ => OnlineSharingPolicy.IndividualOwnership
        };

        public static EntitlementOwnership Evaluate(OnlineSharingPolicy policy, EntitlementOwnership host,
            EntitlementOwnership guest, bool hostSelection) => policy switch
        {
            OnlineSharingPolicy.IndividualOwnership => hostSelection ? host : guest,
            OnlineSharingPolicy.HostOwns => host,
            OnlineSharingPolicy.EitherParticipantOwns => host == EntitlementOwnership.Owned || guest == EntitlementOwnership.Owned
                ? EntitlementOwnership.Owned : host == EntitlementOwnership.Unknown || guest == EntitlementOwnership.Unknown
                    ? EntitlementOwnership.Unknown : EntitlementOwnership.NotOwned,
            OnlineSharingPolicy.BothParticipantsOwn => host == EntitlementOwnership.NotOwned || guest == EntitlementOwnership.NotOwned
                ? EntitlementOwnership.NotOwned : host == EntitlementOwnership.Unknown || guest == EntitlementOwnership.Unknown
                    ? EntitlementOwnership.Unknown : EntitlementOwnership.Owned,
            _ => throw new ArgumentOutOfRangeException(nameof(policy))
        };

        public EntitlementOwnership PersonalOwnership(string id, OnlineTeam team) =>
            (team == hostTeam ? host : guest).GetOwnership(id);

        public EntitlementOwnership Ownership(string id, OnlineTeam team) =>
            id != null && catalog.TryGetValue(id, out var item)
                ? Evaluate(id == EntitlementManager.BaseGame ? OnlineSharingPolicy.BothParticipantsOwn
                    : Enum.TryParse<OnlineSharingPolicy>(item.MultiplayerPolicy, out var policy) ? policy : PolicyFor(item.ContentType), host.GetOwnership(id), guest.GetOwnership(id), team == hostTeam)
                : EntitlementOwnership.Unknown;

        public bool CanSelect(string id, OnlineTeam team) => !Enforce || Ownership(id, team) == EntitlementOwnership.Owned;
        public bool InternationalAvailable => CanSelect(OfflineContentAccess.InternationalTeams, hostTeam);
        internal bool CanIncludeExtraPlayers => CanSelect(OfflineContentAccess.ExtraPlayers, hostTeam);

        internal bool RestrictDraftSources(GameSettings settings)
        {
            if (settings.matchType == "International") return false;
            bool extraRemoved = !CanIncludeExtraPlayers && (settings.includeNonTabletopia || settings.includeNonTabletopiaGK);
            bool internationalRemoved = !InternationalAvailable && (settings.includeInternationals || settings.includeInternationalsGK);
            if (!extraRemoved && !internationalRemoved) return false;

            bool outfieldRemoved = extraRemoved && settings.includeNonTabletopia || internationalRemoved && settings.includeInternationals;
            bool goalkeeperRemoved = extraRemoved && settings.includeNonTabletopiaGK || internationalRemoved && settings.includeInternationalsGK;
            if (extraRemoved) settings.includeNonTabletopia = settings.includeNonTabletopiaGK = false;
            if (internationalRemoved) settings.includeInternationals = settings.includeInternationalsGK = false;
            if (outfieldRemoved && !settings.includeNonTabletopia && !settings.includeInternationals) settings.includeTabletopia = true;
            if (goalkeeperRemoved && !settings.includeNonTabletopiaGK && !settings.includeInternationalsGK) settings.includeTabletopiaGK = true;
            return true;
        }

        public OnlineDraftCard[] EligibleCards(IEnumerable<OnlineDraftCard> cards) =>
            cards.Where(card => CanSelect(card.EntitlementId, hostTeam) && CanSelect(card.EntitlementId, Other(hostTeam))).ToArray();

        internal string SelectionError(string id, string label, OnlineTeam team)
        {
            if (CanSelect(id, team)) return null;
            return Ownership(id, team) == EntitlementOwnership.Unknown
                ? label + ": ownership is temporarily unavailable."
                : label + " requires DLC ownership.";
        }

        internal string Validate(GameSettings settings, OnlineTeam? onlyTeam = null)
        {
            var authorization = Ownership(EntitlementManager.BaseGame, hostTeam);
            if (authorization != EntitlementOwnership.Owned)
                return authorization == EntitlementOwnership.Unknown
                    ? "Base-game authorization is temporarily unavailable."
                    : "Both managers need base-game authorization.";
            if (!Enforce) return null;
            if (settings.matchType == "International" &&
                SelectionError(OfflineContentAccess.InternationalTeams, "International Teams", hostTeam) is string internationalError)
                return internationalError;

            foreach (var team in new[] { OnlineTeam.Home, OnlineTeam.Away })
            {
                if (onlyTeam.HasValue && team != onlyTeam.Value) continue;
                var ids = team == OnlineTeam.Home ? new[] { settings.homeKit, settings.homeGKKit }
                    : new[] { settings.awayKit, settings.awayGKKit };
                foreach (string id in ids)
                {
                    var kit = TokenKitCatalog.GetPresetByIdOrAlias(id);
                    if (kit == null) return "Unknown kit.";
                    var error = SelectionError(kit.EntitlementId, kit.DisplayName, team);
                    if (error != null) return error;
                    if (settings.matchType == "International" && !kit.Id.StartsWith("gk", StringComparison.Ordinal))
                    {
                        string country = team == OnlineTeam.Home ? settings.homeTeamName : settings.awayTeamName;
                        if (CreateNewGameManager.FindInternationalTeamKit(new[] { kit }, country, false) == null
                            && CreateNewGameManager.FindInternationalTeamKit(new[] { kit }, country, true) == null)
                            return "Choose a home or away kit for the selected national team.";
                    }
                }
            }
            return null;
        }

        private static OnlineTeam Other(OnlineTeam team) => team == OnlineTeam.Home ? OnlineTeam.Away : OnlineTeam.Home;
    }

    // Lifetime is one authenticated EOS pairing. This service only reads the personal manager.
    public sealed class OnlineSessionEntitlements
    {
        public const int PolicyVersion = 1;
        private readonly EntitlementManager manager;
        private readonly Func<bool> enforce;
        private readonly string matchId, hostAccount, guestAccount;
        private readonly OnlineTeam hostTeam;
        private readonly bool hosting;
        private OnlineOwnershipReport local, remote;
        private string peerAgreement;
        public OnlineSessionPermissions Current { get; private set; }
        public OnlineSessionPermissions Frozen { get; private set; }
        public bool Agreed => Current != null && peerAgreement == Current.Agreement;

        public OnlineSessionEntitlements(EntitlementManager manager, Func<bool> enforce, string matchId,
            string hostAccount, string guestAccount, OnlineTeam hostTeam, bool hosting)
        {
            this.manager = manager;
            this.enforce = enforce;
            this.matchId = matchId;
            this.hostAccount = hostAccount;
            this.guestAccount = guestAccount;
            this.hostTeam = hostTeam;
            this.hosting = hosting;
        }

        public OnlineOwnershipReport RefreshLocal(bool refreshProvider = false)
        {
            if (Frozen != null) return null;
            if (refreshProvider) manager.RefreshCommercialOwnership();
            var report = new OnlineOwnershipReport
            {
                policyVersion = PolicyVersion,
                revision = (local?.revision ?? 0) + 1,
                availability = manager.Status,
                baseAuthorized = manager.IsOwned(EntitlementManager.BaseGame),
                enforce = enforce(),
                owned = manager.GetOwnedEntitlements().Where(id => id != EntitlementManager.BaseGame)
                    .OrderBy(id => id, StringComparer.Ordinal).ToArray()
            };
            if (local != null && report.availability == local.availability && report.baseAuthorized == local.baseAuthorized
                && report.enforce == local.enforce && report.owned.SequenceEqual(local.owned)) return null;
            local = Copy(report);
            Recalculate();
            return report;
        }

        public bool AcceptReportedOwnership(OnlineOwnershipReport report)
        {
            if (Frozen != null || report == null || report.policyVersion != PolicyVersion || report.revision <= (remote?.revision ?? 0)
                || !report.availability.HasValue || !Enum.IsDefined(typeof(EntitlementAvailability), report.availability.Value)
                || !report.baseAuthorized.HasValue || !report.enforce.HasValue || report.owned == null
                || report.owned.Length >= manager.Catalog.Count
                || report.availability != EntitlementAvailability.Ready && report.owned.Length != 0
                || report.owned.Any(id => id == null || id == EntitlementManager.BaseGame || !manager.Catalog.ContainsKey(id))
                || report.owned.Distinct(StringComparer.Ordinal).Count() != report.owned.Length) return false;

            remote = Copy(report);
            Recalculate();
            return true;
        }

        internal bool Acknowledge(string agreement)
        {
            if (Current == null || agreement != Current.Agreement) return false;
            peerAgreement = agreement;
            return true;
        }

        internal void Freeze(OnlineSessionPermissions permissions) => Frozen = permissions;

        internal void ResetSetup()
        {
            local = remote = null;
            Current = Frozen = null;
            peerAgreement = null;
        }

        private static OnlineOwnershipReport Copy(OnlineOwnershipReport report) => new()
        {
            policyVersion = report.policyVersion,
            revision = report.revision,
            availability = report.availability,
            baseAuthorized = report.baseAuthorized,
            enforce = report.enforce,
            owned = report.owned.OrderBy(id => id, StringComparer.Ordinal).ToArray()
        };

        private void Recalculate()
        {
            peerAgreement = null;
            if (local == null || remote == null) return;
            var host = hosting ? local : remote;
            var guest = hosting ? remote : local;
            string serialized = JsonConvert.SerializeObject(new { matchId, hostAccount, guestAccount, hostTeam, host, guest });
            using var sha = SHA256.Create();
            string agreement = BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(serialized))).Replace("-", "");
            Current = new OnlineSessionPermissions(agreement, hostAccount, guestAccount, hostTeam, manager.Catalog,
                new ReportedOwnership(host), new ReportedOwnership(guest), host.enforce.Value || guest.enforce.Value);
        }

        private sealed class ReportedOwnership : IOnlineParticipantOwnership
        {
            private readonly OnlineOwnershipReport report;
            internal ReportedOwnership(OnlineOwnershipReport report) => this.report = report;
            public EntitlementOwnership GetOwnership(string id)
            {
                if (id == EntitlementManager.BaseGame && report.baseAuthorized.Value)
                    return EntitlementOwnership.Owned;
                // The existing wire carries an affirmative authorization bit and provider readiness.
                // With no affirmative authorization, a pending or failed read cannot establish denial.
                if (id == EntitlementManager.BaseGame && report.availability == EntitlementAvailability.Ready)
                    return EntitlementOwnership.NotOwned;
                if (report.availability != EntitlementAvailability.Ready) return EntitlementOwnership.Unknown;
                return report.owned.Contains(id, StringComparer.Ordinal) ? EntitlementOwnership.Owned : EntitlementOwnership.NotOwned;
            }
        }
    }

    public static class OnlineEntitlementDevelopment
    {
        public static bool Enforce
        {
            get
            {
#if UNITY_EDITOR
                return UnityEditor.SessionState.GetBool("CounterAttack.OnlineDlcEnforcement", false);
#else
                return EntitlementDistribution.IsSteam;
#endif
            }
#if UNITY_EDITOR
            set => UnityEditor.SessionState.SetBool("CounterAttack.OnlineDlcEnforcement", value);
#endif
        }
    }
}
