using System;
using System.IO;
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
            preview = Render(kits[next]);
        }
        var kit = kits[selected];
        EditorGUILayout.LabelField(kit.Style.family.ToString(),
            $"Shorts #{Hex(kit.ShortsColor)}   Stripe #{Hex(kit.ShortsStripeColor)}   Socks #{Hex(kit.SocksColor)}");
        var rect = GUILayoutUtility.GetRect(1, 10000, 1, 10000);
        EditorGUI.DrawRect(rect, new Color(.22f, .29f, .35f));
        GUI.DrawTexture(rect, preview, ScaleMode.ScaleToFit);
    }

    private static string Hex(Color color) => ColorUtility.ToHtmlStringRGB(color);

    // Keep source artwork outside player builds. Sample in the browser study's
    // top-down 346 x 490 coordinate system at twice its resolution.
    private const int Width = 692, Height = 980;
    private static Color32[] Read(string file)
    {
        var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        try
        {
            if (!texture.LoadImage(File.ReadAllBytes(Path.Combine(Application.dataPath, "../Tools/TackleArt", file))))
                throw new InvalidDataException(file);
            var pixels = new Color32[Width * Height];
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = texture.GetPixelBilinear((i % Width + .5f) / Width, 1 - (i / Width + .5f) / Height);
            return pixels;
        }
        finally { DestroyImmediate(texture); }
    }

    private static Color32[] white, trim;

    internal static Texture2D Render(TokenKitPreset kit)
    {
        white ??= Read("White.png");
        trim ??= Read("Trim.png");
        // The poses have different top padding. Align at the crown.
        int offset = Array.FindIndex(trim, p => p.a > 150) / Width
                   - Array.FindIndex(white, p => p.a > 150) / Width;
        var pixels = new Color32[Width * 680];
        for (int row = 0; row < 680; row++)
        for (int col = 0; col < Width; col++)
        {
            int i = (row + 150) * Width + col;
            Color32 source = white[i];
            if (source.a == 0) continue;
            float x = col * .5f, y = 75 + row * .5f;
            if (source.r > 75 && Mathf.Abs(source.r - source.b) < 16 &&
                (y <= 305 || (x > 141 && y < 378)))
            {
                Color color = Fabric(kit, x, y, trim[i + offset * Width]) * (source.r / 214f);
                color.a = source.a / 255f;
                source = color;
            }
            pixels[(679 - row) * Width + col] = source;
        }
        var result = new Texture2D(Width, 680, TextureFormat.RGBA32, false);
        result.SetPixels32(pixels);
        result.Apply();
        return result;
    }

    internal static Color Fabric(TokenKitPreset kit, float x, float y, Color32 reference)
    {
        if (y > 305) return kit.SocksColor;
        bool orange = reference.r > 120 && reference.r > reference.g * 1.65f;
        if (y > 230 + .003f * (x - 164) * (x - 164) || (reference.r < 80 && y > 224))
            return orange ? kit.ShortsStripeColor : kit.ShortsColor;

        var s = kit.Style;
        if (orange) return s.family == TokenStyleFamily.Sleeved ? s.bodyColor : s.ringColor;
        bool sleeve = (y < 190 && x < 109 + (165 - y) * .25f)
                   || (y < 169 && x > 197 + Mathf.Max(0, 166 - y) * .23f);
        if (sleeve) return s.family == TokenStyleFamily.Sleeved ? s.ringColor : s.bodyColor;

        // Follow the shoulder slope and narrow the shirt at the waist.
        float v = (y - 132 - .13f * (x - 155)) / 99;
        float u = .5f + (x - 155 - 5 * v) / (100 - 27 * v);
        switch (s.family)
        {
            case TokenStyleFamily.VerticalStripes:
            case TokenStyleFamily.HorizontalStripes:
                float t = s.family == TokenStyleFamily.VerticalStripes ? u : v;
                return t < .2f ? s.leftStripeColor : t < .4f ? s.leftMidStripeColor :
                       t < .6f ? s.centerStripeColor : t < .8f ? s.rightMidStripeColor : s.rightStripeColor;
            case TokenStyleFamily.SingleStriped:
                float distance = s.stripeDirectionDegrees == 90 ? u - .5f :
                    s.stripeDirectionDegrees == 135 ? (u + v - 1) * .707f : v - .44f;
                if (Mathf.Abs(distance) < s.stripeWidth * .35f) return s.accentColor;
                break;
            case TokenStyleFamily.Roma:
                if (v > .3f && v < .52f) return v < .41f ? s.accentColor : s.ringColor;
                break;
        }
        return s.bodyColor;
    }
}
