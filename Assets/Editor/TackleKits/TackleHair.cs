using System.Collections.Generic;
using UnityEngine;
using Hair = PlayerAppearance.HairStyle;

// Pose-specific layered locks in the same top-down coordinates as TackleAppearance.
internal static class TackleHair
{
    internal static void Draw(Color32[] pixels, Hair cut, Color hair)
    {
        if (cut is not (Hair.ShortStraight or Hair.Medium or Hair.Long)) return;
        var edges = new List<Vector2>();
        var crossings = new List<float>();
        // Each closed shape starts at x,y followed by quadratic control/end pairs.
        void Layer(float light, params int[] path)
        {
            edges.Clear();
            var start = new Vector2(path[0], path[1]);
            edges.Add(start);
            for (int i = 2; i < path.Length; i += 4)
            {
                var control = new Vector2(path[i], path[i+1]);
                var end = new Vector2(path[i+2], path[i+3]);
                for (int step = 1; step <= 12; step++)
                {
                    float t = step / 12f;
                    edges.Add(start * ((1-t)*(1-t)) + control * (2*t*(1-t)) + end * (t*t));
                }
                start = end;
            }
            edges.Add(edges[0]);
            Color tone = hair * light + Color.white * Mathf.Max(0, light - 1) * .32f;
            tone.a = 1;
            for (int y = -TackleAppearance.Headroom; y < 130; y++)
            {
                crossings.Clear();
                for (int i = 1; i < edges.Count; i++)
                {
                    var a = edges[i-1];
                    var b = edges[i];
                    if ((a.y > y) == (b.y > y)) continue;
                    crossings.Add(a.x + (y-a.y)*(b.x-a.x)/(b.y-a.y));
                }
                crossings.Sort();
                for (int i = 1; i < crossings.Count; i += 2)
                {
                    float left = crossings[i-1], right = crossings[i];
                    for (int x = Mathf.FloorToInt(left); x < right; x++)
                    {
                        float coverage = Mathf.Min(x+1, right) - Mathf.Max(x, left);
                        int index = (679-y)*692 + x;
                        Color under = pixels[index];
                        float alpha = coverage + under.a * (1-coverage);
                        var color = Color.Lerp(under, tone, coverage / alpha);
                        color.a = alpha;
                        pixels[index] = color;
                    }
                }
            }
        }

        if (cut == Hair.ShortStraight)
        {
            // Tapered temples and a lifted, side-swept forelock.
            Layer(.84f, 280,75, 276,52,286,40, 282,40,278,43, 284,30,299,25,
                294,24,290,25, 303,16,317,18, 336,11,353,20, 346,20,342,23,
                355,24,363,18, 362,29,355,33, 359,32,362,31, 359,45,345,49,
                329,54,313,49, 307,53,306,65, 301,69,301,88, 295,68,280,75);
            Layer(1.02f, 281,58, 287,28,321,22, 312,26,308,31, 335,17,354,28,
                345,27,337,33, 350,32,357,28, 347,44,327,43, 296,36,281,58);
            Layer(1.22f, 291,43, 306,24,343,26, 322,26,307,37, 311,32,318,29, 303,33,291,43);
            Layer(1.12f, 320,42, 342,39,354,34, 346,42,320,42);
        }
        else if (cut == Hair.Medium)
        {
            // Layers flick backwards at the nape, leaving the ear visible.
            Layer(.79f, 298,94, 291,109,270,115, 277,111,279,103, 270,111,252,104,
                269,102,270,85, 263,96,250,93, 265,88,266,64, 259,72,252,72,
                265,66,270,47, 279,19,309,17, 341,6,355,32, 365,41,361,61,
                352,44,333,42, 342,46,344,56, 334,46,312,44, 316,58,304,68,
                301,76,302,90, 295,70,283,74, 277,80,286,91, 292,99,298,94);
            Layer(.99f, 259,91, 272,84,275,60, 271,68,265,68, 275,28,306,22,
                330,11,345,24, 321,16,304,45, 296,63,282,70, 281,87,259,91);
            Layer(1.17f, 272,60, 286,22,322,21, 304,25,292,43, 294,36,299,32, 285,40,272,60);
            Layer(1.07f, 315,34, 342,9,359,48, 345,30,332,34, 338,35,342,39, 331,32,315,34);
            Layer(.96f, 263,104, 277,101,279,79, 284,101,263,104);
            Layer(.86f, 325,33, 310,38,309,56, 307,64,298,70, 307,60,305,49, 306,36,325,33);
        }
        else
        {
            // The ponytail trails up and left, opposite the slide.
            Layer(.76f, 287,39, 264,37,244,13, 230,-3,207,4, 192,8,178,-3,
                196,3,211,-10, 194,-4,177,-18, 193,-11,211,-22, 239,-35,260,-12,
                272,-1,282,23, 289,27,287,39);
            Layer(.98f, 278,30, 250,-8,221,-4, 198,2,189,-2, 205,-1,223,-14,
                203,-10,192,-13, 228,-16,233,-24, 260,-25,278,30);
            Layer(1.19f, 270,14, 246,-16,219,-10, 246,-23,270,14);
            Layer(1.08f, 282,29, 262,-20,240,-26, 264,-24,282,29);
            Layer(.92f, 274,29, 250,11,233,9, 215,9,203,15, 235,-4,274,29);
            Layer(.52f, 274,35, 271,24,285,19, 293,23,295,31, 285,32,281,43, 276,41,274,35);
            Layer(.85f, 279,76, 268,51,286,30, 305,11,335,19, 353,25,356,49,
                329,39,315,48, 310,65,304,67, 299,76,301,89, 295,69,279,76);
            Layer(1.04f, 280,57, 284,19,321,19, 341,20,351,37, 321,18,280,57);
            Layer(1.19f, 289,38, 314,10,343,31, 318,17,289,38);
            Layer(1.02f, 280,48, 284,57,304,61, 288,62,280,48);
            Layer(.66f, 282,44, 303,27,337,34, 305,30,282,44);
            Layer(.81f, 281,64, 272,89,281,95, 270,90,281,64);
        }
    }
}
