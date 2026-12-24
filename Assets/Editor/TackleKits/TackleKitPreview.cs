using System.Linq;
using CounterAttack.Online;
using UnityEditor;
using UnityEngine;

public sealed class TackleKitPreview : EditorWindow
{
    private int selected, player;
    private Texture2D preview;
    private string[] names, players;
    private OnlineDraftCard[] cards;
    private Color skin, hair, beard;
    private PlayerAppearance.HairStyle cut;
    private PlayerAppearance.FacialStyle style;
    private bool original, closeUp;

    [MenuItem("Tools/Counter Attack/Tackle Kit Preview")]
    private static void Open() => GetWindow<TackleKitPreview>("Tackle kits");

    private void OnEnable()
    {
        minSize = new Vector2(365, 480);
        cards = OnlineDraftCatalog.Load().OrderBy(c => c.name).ToArray();
        players = cards.Select(c => (c.goalkeeper ? "Goalkeepers/" : "Outfield/") +
            c.name.Substring(0, 1).ToUpperInvariant() + "/" + c.name).ToArray();
        LoadPlayer();
    }

    private void LoadPlayer()
    {
        var appearance = cards[player].Appearance;
        skin = appearance.SkinColor;
        hair = appearance.HairColor;
        beard = appearance.FacialColor;
        cut = appearance.HairType;
        style = appearance.FacialType;
    }

    private void OnDisable()
    {
        if (preview) DestroyImmediate(preview);
    }

    private void OnGUI()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorGUILayout.HelpBox("Stop Play Mode to preview player appearances.", MessageType.Info);
            return;
        }
        var kits = TokenKitCatalog.GetAllPresets();
        names ??= kits.Select(k => k.Id).ToArray();
        EditorGUI.BeginChangeCheck();
        selected = EditorGUILayout.Popup("Kit", selected, names);
        int next = EditorGUILayout.Popup("Player", player, players);
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Previous")) next = (player + cards.Length - 1) % cards.Length;
            if (GUILayout.Button("Next")) next = (player + 1) % cards.Length;
            if (GUILayout.Button("Reset to CSV") || next != player)
            {
                player = next;
                LoadPlayer();
                original = false;
                GUI.changed = true;
            }
        }
        original = EditorGUILayout.Toggle("Original artwork", original);
        using (new EditorGUI.DisabledScope(original))
        {
            skin = EditorGUILayout.ColorField("Skin", skin);
            cut = (PlayerAppearance.HairStyle)EditorGUILayout.EnumPopup("Hairstyle", cut);
            hair = EditorGUILayout.ColorField("Hair colour", hair);
            style = (PlayerAppearance.FacialStyle)EditorGUILayout.EnumPopup("Facial hair", style);
            beard = EditorGUILayout.ColorField("Facial hair colour", beard);
        }
        var kit = kits[selected];
        if (EditorGUI.EndChangeCheck() || !preview)
        {
            OnDisable();
            preview = TackleKitRenderer.Render(kit);
            if (!original) TackleAppearance.Apply(preview, skin, cut, hair, style, beard);
        }
        EditorGUILayout.LabelField(kit.Style.family.ToString(),
            $"Shorts #{Hex(kit.ShortsColor)}   Stripe #{Hex(kit.ShortsStripeColor)}   Socks #{Hex(kit.SocksColor)}");
        closeUp = GUILayout.Toolbar(closeUp ? 1 : 0, new[] { "Full tackle", "Face close-up" }) == 1;
        var rect = GUILayoutUtility.GetRect(1, 10000, 1, 10000);
        EditorGUI.DrawRect(rect, new Color(.22f, .29f, .35f));
        if (closeUp)
        {
            float side = Mathf.Min(rect.width, rect.height);
            GUI.DrawTextureWithTexCoords(new Rect(rect.center.x - side/2, rect.center.y - side/2, side, side),
                preview, new Rect(166f/692, (preview.height - 232f)/preview.height, 232f/692, 232f/preview.height));
        }
        else GUI.DrawTexture(rect, preview, ScaleMode.ScaleToFit);
        EditorGUILayout.LabelField("Preview only • Changes are not saved", EditorStyles.centeredGreyMiniLabel);
    }

    private static string Hex(Color color) => ColorUtility.ToHtmlStringRGB(color);
}
