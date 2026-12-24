using System.Linq;
using UnityEditor;
using UnityEngine;

public sealed class TackleKitPreview : EditorWindow
{
    private int selected;
    private Texture2D preview;
    private string[] names;

    [MenuItem("Tools/Counter Attack/Tackle Kit Preview")]
    private static void Open() => GetWindow<TackleKitPreview>("Tackle kits");

    private void OnDisable()
    {
        if (preview) DestroyImmediate(preview);
    }

    private void OnGUI()
    {
        var kits = TokenKitCatalog.GetAllPresets();
        names ??= kits.Select(k => k.Id).ToArray();
        int next = EditorGUILayout.Popup("Kit", selected, names);
        if (!preview || next != selected)
        {
            OnDisable();
            selected = next;
            preview = TackleKitRenderer.Render(kits[next]);
        }
        var kit = kits[selected];
        EditorGUILayout.LabelField(kit.Style.family.ToString(),
            $"Shorts #{Hex(kit.ShortsColor)}   Stripe #{Hex(kit.ShortsStripeColor)}   Socks #{Hex(kit.SocksColor)}");
        var rect = GUILayoutUtility.GetRect(1, 10000, 1, 10000);
        EditorGUI.DrawRect(rect, new Color(.22f, .29f, .35f));
        GUI.DrawTexture(rect, preview, ScaleMode.ScaleToFit);
    }

    private static string Hex(Color color) => ColorUtility.ToHtmlStringRGB(color);
}
