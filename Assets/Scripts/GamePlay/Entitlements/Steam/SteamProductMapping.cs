using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace CounterAttack.SteamIntegration
{
    // Steam IDs describe distribution. The bundled DLC catalog owns product definitions.
    public sealed class SteamProductMapping
    {
        public const string ResourceName = "steam-product-mapping";
        public const string DefaultEosTicketIdentity = "epiconlineservices";

        public uint BaseAppId { get; }
        public string EosTicketIdentity { get; }
        public IReadOnlyDictionary<string, uint> Dlc { get; }

        private SteamProductMapping(uint baseAppId, string eosTicketIdentity, Dictionary<string, uint> dlc)
        {
            BaseAppId = baseAppId;
            EosTicketIdentity = eosTicketIdentity;
            Dlc = new ReadOnlyDictionary<string, uint>(dlc);
        }

        public bool TryGetAppId(string entitlementId, out uint appId)
        {
            appId = 0;
            if (entitlementId == EntitlementManager.BaseGame)
            {
                appId = BaseAppId;
                return true;
            }
            return entitlementId != null && Dlc.TryGetValue(entitlementId, out appId);
        }

        public static SteamProductMapping Load(IReadOnlyDictionary<string, ContentEntitlement> catalog, out string error) =>
            Parse(Resources.Load<TextAsset>(ResourceName)?.text, catalog, out error);

        public static SteamProductMapping Parse(string json, IReadOnlyDictionary<string, ContentEntitlement> catalog,
            out string error)
        {
            error = "Steam product mapping is missing.";
            if (string.IsNullOrWhiteSpace(json)) return null;

            error = "Steam product mapping requires a valid Counter Attack base App ID.";
            try
            {
                var root = JObject.Parse(json, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
                if (catalog == null || !catalog.ContainsKey(EntitlementManager.BaseGame) ||
                    !TryReadAppId(root["base_app_id"], out uint baseAppId)) return null;

                string identity = root["eos_ticket_identity"] == null ? DefaultEosTicketIdentity
                    : root["eos_ticket_identity"].Type == JTokenType.String ? root["eos_ticket_identity"].Value<string>() : null;
                if (string.IsNullOrWhiteSpace(identity) || identity.Length > 128 ||
                    Array.Exists(identity.ToCharArray(), character => char.IsWhiteSpace(character) || char.IsControl(character)))
                {
                    error = "Steam product mapping has an invalid EOS ticket identity.";
                    return null;
                }

                error = "Steam product mapping requires one unique Steam App ID per bundled DLC.";
                if (root["dlc"] is not JObject definitions || definitions.Count != catalog.Count - 1) return null;
                var dlc = new Dictionary<string, uint>(StringComparer.Ordinal);
                var appIds = new HashSet<uint> { baseAppId };
                foreach (var definition in definitions.Properties())
                {
                    if (definition.Name == EntitlementManager.BaseGame || !catalog.ContainsKey(definition.Name) ||
                        !TryReadAppId(definition.Value, out uint appId) || !appIds.Add(appId)) return null;
                    dlc.Add(definition.Name, appId);
                }

                error = null;
                return new SteamProductMapping(baseAppId, identity, dlc);
            }
            catch (Exception exception) when (exception is JsonException or OverflowException or FormatException or ArgumentException)
            {
                error = "Steam product mapping is malformed.";
                return null;
            }
        }

        private static bool TryReadAppId(JToken token, out uint id)
        {
            id = 0;
            return token?.Type == JTokenType.Integer && uint.TryParse(token.ToString(Formatting.None), out id)
                && id is not (0 or 480 or uint.MaxValue);
        }
    }
}
