using UnityEngine;
using Hair = PlayerAppearance.HairStyle;
using Beard = PlayerAppearance.FacialStyle;

// Coordinates are measured from the top left of the 692 x 680 tackle crop.
// The extra headroom accommodates larger silhouettes without moving the face.
internal static class TackleAppearance
{
    internal const int Headroom = 40;
    private static Color32[] reference;
    private static int width, height;

    internal static void Apply(Texture2D image, Color skin, Hair cut, Color hair, Beard style, Color beard)
    {
        if (reference == null)
        {
            var original = Resources.Load<Texture2D>("TackleArt/White");
            reference = original.GetPixels32();
            width = original.width;
            height = original.height;
        }
        var result = new Color32[692 * (680 + Headroom)];
        var pixels = image.GetPixels32();
        for (int y = -Headroom; y < 680; y++)
        for (int x = 0; x < 692; x++)
        {
            int index = (679 - y) * 692 + x;
            Color32 pixel = y < 0 ? default : pixels[index];
            // Classify against the unpainted original so a brown kit is never mistaken for skin.
            int row = height - 1 - (2 * (y + 150) + 1) * height / 1960;
            var c = reference[row * width + (2 * x + 1) * width / 1384];
            if (c.a > 0 && y < 520 && c.r >= 32 && c.r < 110 && c.r - c.b > 16)
            {
                float shade = c.r > 72 && c.b < 36 ? 1f : Mathf.Min(c.r / 64f, 1.14f);
                pixel = Tone(skin, shade, c.a);
            }
            if (x >= 220 && x <= 410 && y < 180)
            {
                bool ink = c.a > 0 && c.r < 73 && c.r - c.b < 17;
                bool scalp = x >= 279 && x <= 356 && (y < 57 || (x < 311 && y < 76) || (x < 303 && y < 95));
                bool jaw = y >= 91 && y <= 143 && x >= 297 && x <= 357 && (x < 321 || y >= 111);
                if (scalp && c.a > 0 && c.r < 95 && (y < 70 || ink || x >= 295 && y < 91))
                    pixel = Tone(skin, 1f - .12f * Mathf.Clamp01((303 - x) / 22f) + .07f * Mathf.Clamp01((40 - y) / 15f), c.a);
                else if (jaw && c.a > 0 && c.r < 100)
                {
                    bool lip = x >= 339 && x < 353 && Mathf.Abs(y - 124 + (x - 344) * .11f) < 1.1f;
                    pixel = Tone(skin, lip ? .51f : 1f - .19f * Mathf.Clamp01((y - 96 - (x - 299) * 1.16f) / 9f) - .08f * Mathf.Clamp01((y - 132) / 9f), c.a);
                }
                else if (ink && y >= 74 && y <= 89 && x > 320)
                    pixel = Tone(hair, .72f, c.a);

                if (jaw && c.a > 0 && c.r < 110)
                {
                    bool moustache = y >= 112 && y <= 125 && x >= 329 && x <= 356 && ink;
                    bool chin = y >= 131 && x >= 325 && ink;
                    bool cover = style switch
                    {
                        Beard.Moustache => moustache,
                        Beard.Goatee => moustache || chin || (ink && x >= 326 && y >= 123),
                        Beard.FullBeard => ink || (x > 303 && y > 100 + (x - 302) * .83f && x < 331),
                        Beard.ShortBeard or Beard.Stubble => ink,
                        _ => false
                    };
                    if (cover)
                    {
                        var tint = style == Beard.Stubble ? Color.Lerp(skin, beard, .45f) : beard;
                        pixel = Tone(tint, .85f + Grain(x,y) * .23f, c.a);
                    }
                }
                if (style == Beard.FullBeard && y >= 126 &&
                    (Oval(x,y,334,137,19,14) || Oval(x,y,321,130,13,12)))
                    pixel = Tone(beard, .79f + Grain(x,y) * .22f, 255);

                bool behind = false;
                bool coverHair = cut != Hair.Bald && scalp && ink;
                float crest = Mathf.Sqrt(Mathf.Max(0, 1 - Mathf.Pow((x - 317) / 40f, 2)));
                if (cut == Hair.ShortCurly || cut == Hair.Afro)
                {
                    float size = cut == Hair.Afro ? 1.48f : 1f;
                    float dx = (x - 314) / (46 * size), dy = (y - 36) / (35 * size);
                    float angle = Mathf.Atan2(dy, dx);
                    float radius = 1 + .043f * Mathf.Cos(17 * angle) + .025f * Mathf.Sin(29 * angle);
                    coverHair |= dx * dx + dy * dy < radius * radius &&
                        (x < 302 || y < 54 + 3 * Mathf.Sin(x * .5f) - Mathf.Max(0, x - 352) * .7f);
                }
                if (cut == Hair.Medium || cut == Hair.Long || cut == Hair.ManBun)
                {
                    coverHair |= Oval(x,y,315,38,43,26) && (x < 303 || y < 52 - (x - 320) * .12f);
                    coverHair |= Oval(x,y,285,56,12,23) && y < 73;
                    if (cut == Hair.ManBun) coverHair |= Oval(x,y,276,24,21,19);
                    if (cut != Hair.ManBun)
                    {
                        float length = cut == Hair.Long ? 66 : 31;
                        float flow = x + (y - 55) * .25f + 2 * Mathf.Sin(y * .08f);
                        behind = (Oval(flow,y,284,50 + length * .63f,20,length) ||
                            Oval(flow,y,274,53 + length * .61f,11,length * .85f)) &&
                            (x < 280 || y > 91 && x < 292 || y < 72 && x < 288);
                    }
                }
                if (coverHair || behind)
                {
                    float highlight = .18f * Mathf.Clamp01((64 - crest * 36 - (cut == Hair.Afro ? 28 : 0) - y) / 18f);
                    float shade = .86f + highlight + .09f * Grain(x,y);
                    if (behind) shade = .76f + .1f * Mathf.Sin(x * .41f + y * .11f);
                    if (cut == Hair.ShortStraight) shade = c.r > 40 ? 1.24f : .93f;
                    if (cut == Hair.BuzzCut) shade = .75f + .27f * Grain(x,y);
                    var tint = cut == Hair.BuzzCut ? Color.Lerp(skin, hair, .72f) : hair;
                    pixel = Tone(tint, shade, cut is Hair.ShortStraight or Hair.BuzzCut ? c.a : (byte)255);
                }
            }
            result[index] = pixel;
        }
        image.Reinitialize(692, 680 + Headroom);
        image.SetPixels32(result);
        image.Apply(false);
    }

    private static bool Oval(float x, float y, float cx, float cy, float rx, float ry)
    {
        float a = (x - cx) / rx, b = (y - cy) / ry;
        return a * a + b * b < 1;
    }

    private static float Grain(int x, int y)
    {
        // Stable speckling without consuming the game's random sequence.
        uint seed = unchecked((uint)(x * 7919 + y * 104729));
        seed = unchecked((seed ^ (seed >> 13)) * 2654435761u);
        return (seed >> 24) / 255f;
    }

    private static Color32 Tone(Color tint, float shade, byte alpha)
    {
        var color = tint * shade;
        color.a = alpha / 255f;
        return color;
    }
}
