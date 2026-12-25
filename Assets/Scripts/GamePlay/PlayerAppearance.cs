using System;
using System.Collections.Generic;
using CounterAttack.Online;
using UnityEngine;

/// <summary>Local artwork choices. Never used to determine player identity or ownership.</summary>
public sealed class PlayerAppearance
{
    public enum HairStyle { Bald, BuzzCut, ShortStraight, ShortCurly, Afro, Medium, Long, ManBun }
    public enum FacialStyle { None, Stubble, Goatee, ShortBeard, FullBeard, Moustache }

    public Color SkinColor { get; }
    public FacialStyle FacialType { get; }
    public Color FacialColor { get; }
    public HairStyle HairType { get; }
    public Color HairColor { get; }

    internal static readonly string[] Fields = { "skincolor", "facial_type", "facial_color", "hair_type", "hair_color" };
    private static Dictionary<(string, bool), PlayerAppearance> byPlayer;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset() => byPlayer = null;

    // Existing saves identify players by name and role. Leave unknown/custom players
    // on the artist's original appearance rather than assigning a different card.
    public static PlayerAppearance Find(string name, bool goalkeeper)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        if (byPlayer == null)
        {
            byPlayer = new Dictionary<(string, bool), PlayerAppearance>();
            foreach (var card in OnlineDraftCatalog.Load())
            {
                var key = (card.name, card.goalkeeper);
                if (!byPlayer.TryAdd(key, card.Appearance)) byPlayer[key] = null;
            }
        }
        return byPlayer.TryGetValue((name.Trim(), goalkeeper), out var value) ? value : null;
    }

    internal PlayerAppearance(Func<string, string> field)
    {
        SkinColor = ReadColor(field("skincolor"), new Color32(196, 140, 99, 255));
        HairColor = ReadColor(field("hair_color"), new Color32(33, 27, 25, 255));
        FacialColor = ReadColor(field("facial_color"), HairColor);
        HairType = Style(field("hair_type"), HairStyle.ShortStraight);
        FacialType = Style(field("facial_type"), FacialStyle.None);
    }

    private static Color ReadColor(string text, Color fallback) =>
        text?.Length == 7 && text[0] == '#' && ColorUtility.TryParseHtmlString(text, out var c) ? c : fallback;

    private static T Style<T>(string text, T fallback) where T : struct, Enum =>
        Enum.TryParse(text, true, out T parsed) && Enum.IsDefined(typeof(T), parsed) ? parsed : fallback;
}
