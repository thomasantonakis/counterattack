using System;
using UnityEngine;

public static class TackleKitRenderer
{
    // Match the top-down coordinates used to trace the garment seams.
    private const int Width = 692, Height = 980;

    private static Color32[] Read(string file)
    {
        var texture = Resources.Load<Texture2D>("TackleArt/" + file);
        var source = texture.GetPixels32();
        int w = texture.width, h = texture.height;
        var pixels = new Color32[Width * Height];
        for (int row = 0; row < Height; row++)
        {
            int y = h - 1 - (2 * row + 1) * h / (2 * Height);
            for (int x = 0; x < Width; x++)
                pixels[row * Width + x] = source[y * w + (2 * x + 1) * w / (2 * Width)];
        }
        return pixels;
    }

    private static Color32[] white, trim;

    public static Texture2D Render(TokenKitPreset kit)
    {
        white ??= Read("White");
        trim ??= Read("Trim");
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
        result.Apply(false, Application.isPlaying);
        return result;
    }

    public static Color Fabric(TokenKitPreset kit, float x, float y, Color32 reference)
    {
        // The rear shorts hem extends below the top of the forward sock.
        if (y > 305) return x < 200 && y < 317 ? kit.ShortsColor : kit.SocksColor;
        bool orange = reference.r > 120 && reference.r > reference.g * 1.65f;
        if (y > 230 + .003f * (x - 164) * (x - 164) || (reference.r < 80 && y > 224))
            return orange ? kit.ShortsStripeColor : kit.ShortsColor;

        var s = kit.Style;
        bool sleeve = (y < 190 && x < 109 + (165 - y) * .25f)
                   || (y < 169 && x > 197 + Mathf.Max(0, 166 - y) * .23f);
        bool plainCuff = sleeve && s.family is TokenStyleFamily.Sleeved
            or TokenStyleFamily.HorizontalStripes or TokenStyleFamily.Roma;
        if (orange && !plainCuff) return s.family == TokenStyleFamily.Sleeved ? s.bodyColor : s.ringColor;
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
