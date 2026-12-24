using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public partial class MatchEventBannerController
{
    [Header("Match illustration above Moved Players")]
    public RawImage illustration;
    private readonly Dictionary<string, Texture2D> renderedKits = new();
    private Vector2? illustrationRest;

    // Capture the team when queued. Possession can change before ShowNext.
    private static string ResolveKit(MatchBannerEvent kind, string detail)
    {
        var match = MatchManager.Instance;
        if (!match) return null;
        var settings = match.gameData?.gameSettings;
        if (settings == null) return null;
        bool home = match.teamInAttack == MatchManager.TeamInAttack.Home;
        if (kind == MatchBannerEvent.ThrowIn && (detail == "Home" || detail == "Away"))
            home = detail == "Home";
        else if (!string.IsNullOrEmpty(detail) && match.playerTokenManager)
        {
            var manager = match.playerTokenManager;
            string name = kind == MatchBannerEvent.Substitution
                ? detail.Substring(detail.LastIndexOf('→') + 1).Trim() : detail;
            var player = manager.allTokens?.Find(p => p && p.playerName == name)
                      ?? manager.benchTokens?.Find(p => p && p.playerName == name);
            if (player)
            {
                home = player.isHomeTeam;
                if (player.jerseyNumber is 1 or 12)
                {
                    string keeper = home ? settings.homeGKKit : settings.awayGKKit;
                    if (!string.IsNullOrWhiteSpace(keeper)) return keeper;
                }
            }
        }
        return home ? settings.homeKit : settings.awayKit;
    }

    private void BeginIllustration(string id, Texture2D replacement)
    {
        if (!illustration) return;
        illustrationRest ??= illustration.rectTransform.anchoredPosition;
        if (!replacement)
        {
            var kit = TokenKitCatalog.GetPresetByIdOrAlias(id) ?? TokenKitCatalog.GetPresetByIdOrAlias("Everton");
            if (kit == null) { HideIllustration(); return; }
            if (!renderedKits.TryGetValue(kit.Id, out replacement))
                renderedKits[kit.Id] = replacement = TackleKitRenderer.Render(kit);
        }
        illustration.texture = replacement;
        illustration.raycastTarget = false;
        illustration.enabled = true;
        AnimateIllustration(0);
    }

    private void AnimateIllustration(float time)
    {
        if (!illustration || !illustration.enabled || !illustrationRest.HasValue) return;
        float duration = Mathf.Min(4f, Mathf.Clamp(displaySeconds, 3f, 5f));
        if (time >= duration) { HideIllustration(); return; }
        var rect = illustration.rectTransform;
        var rest = illustrationRest.Value;
        float progress = Mathf.Clamp01(Mathf.Min(time, duration - time) / .5f);
        rect.anchoredPosition = new Vector2(Mathf.SmoothStep(-rect.rect.width - 8, rest.x, progress), rest.y);
    }

    private void HideIllustration()
    {
        if (!illustration) return;
        illustration.enabled = false;
        illustration.texture = null;
        if (illustrationRest.HasValue) illustration.rectTransform.anchoredPosition = illustrationRest.Value;
        illustrationRest = null;
    }

    private void ReleaseIllustrations()
    {
        foreach (var texture in renderedKits.Values)
        {
            if (Application.isPlaying) Destroy(texture);
            else DestroyImmediate(texture);
        }
        renderedKits.Clear();
    }
}
