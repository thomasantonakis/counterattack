using NUnit.Framework;
using UnityEngine;

public class GoalCelebrationTests
{
    static readonly Rect Canvas = new(-960, -540, 1920, 1080);

    [TestCase(960, 400)]
    [TestCase(600, 400)]
    [TestCase(240, 300)]
    public void FollowsStatsAndChangingClock(float right, float clock)
    {
        Rect rect = GoalCelebration.Fit(Canvas, right, -410, clock, 1.2f, 2);
        Assert.That(rect.center.x, Is.EqualTo((Canvas.xMin + right) / 2).Within(.01));
        Assert.That(rect.yMin, Is.EqualTo(-410).Within(.01));
        Assert.That(rect.yMax, Is.EqualTo(clock).Within(.01));
        Assert.That(rect.width / rect.height, Is.EqualTo(1.2f).Within(.001));
    }

    [Test]
    public void NarrowViewKeepsShortsAboveInstructionsAndFitsWidth()
    {
        Rect rect = GoalCelebration.Fit(Canvas, 0, -410, 400, 2, 1);
        Assert.That(rect.width, Is.EqualTo(960));
        Assert.That(rect.height, Is.EqualTo(480));
        Assert.That(rect.yMin, Is.EqualTo(-410));
    }

    [Test]
    public void SlidesFromBelowHoldsThreeSecondsThenReturnsBelow()
    {
        Rect Frame(float time) => GoalCelebration.Fit(Canvas, 960, -410, 400, 1, time);
        Assert.That(Frame(0).yMax, Is.LessThan(Canvas.yMin));
        Assert.That(Frame(.25f).yMin, Is.InRange(Frame(0).yMin + 1, -411f));
        Assert.That(Frame(.5f), Is.EqualTo(Frame(3.5f)));
        Assert.That(Frame(3.75f), Is.EqualTo(Frame(.25f)));
        Assert.That(Frame(4).yMax, Is.LessThan(Canvas.yMin));
    }

    [TestCase("plain", "Everton", TokenStyleFamily.Plain)]
    [TestCase("horizontal", "Celtic", TokenStyleFamily.HorizontalStripes)]
    [TestCase("vertical stripes", "Haag", TokenStyleFamily.VerticalStripes)]
    [TestCase("vertical stripes", "Werder", TokenStyleFamily.VerticalStripes)]
    [TestCase("vertical stripes", "Olympiacos", TokenStyleFamily.VerticalStripes)]
    [TestCase("vertical stripes", "Feyenoord", TokenStyleFamily.VerticalStripes)]
    [TestCase("vertical stripes", "Eintracht", TokenStyleFamily.VerticalStripes)]
    [TestCase("roma", "mex", TokenStyleFamily.Roma)]
    [TestCase("vertical stripes", "Juventus", TokenStyleFamily.VerticalStripes)]
    [TestCase("sleeved", "Arsenal", TokenStyleFamily.Sleeved)]
    [TestCase("singleStriped", "Ajax", TokenStyleFamily.SingleStriped)]
    [TestCase("roma", "Roma", TokenStyleFamily.Roma)]
    public void RendersKitWhilePreservingFacesAndAlpha(string file, string id, TokenStyleFamily family)
    {
        var art = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Art/UI/MatchEvents/Goals/{file}.png");
        var template = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/GoalCelebration.mat");
        Assert.That(art.width, Is.EqualTo(1920));
        Assert.That(art.height, Is.EqualTo(1080));
        var kit = TokenKitCatalog.GetPresetByIdOrAlias(id);
        var style = kit.Style;
        Assert.That(style.family, Is.EqualTo(family));
        var mat = new Material(template);
        var previous = RenderTexture.active;
        var target = RenderTexture.GetTemporary(1920, 1080, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var sample = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        try
        {
            var plain = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/UI/MatchEvents/Goals/plain.png");
            GoalCelebration.ApplyKit(mat, kit, plain);
            RenderTexture.active = target;
            GL.Clear(true, true, Color.clear);
            Graphics.Blit(art, target, mat);
            RenderTexture.active = target;
            Color Pixel(int x, int y)
            {
                sample.ReadPixels(new Rect(x, 1079 - y, 1, 1), 0, 0);
                return sample.GetPixel(0, 0);
            }
            void Check(Color actual, Color expected) =>
                Assert.That(Vector4.Distance(actual, expected), Is.LessThan(.04f));
            Check(Pixel(405, 345), new Color32(190, 113, 67, 255));
            Check(Pixel(350, 1050), kit.ShortsColor);
            Check(Pixel(800, 1050), kit.ShortsColor);
            if (id == "Ajax")
            {
                Check(Pixel(350, 1050), new Color32(230, 230, 230, 255));
                Check(Pixel(390, 660), new Color32(173, 21, 39, 255));
            }
            if (family == TokenStyleFamily.VerticalStripes)
            {
                var bands = new[] { style.leftStripeColor, style.leftMidStripeColor,
                    style.centerStripeColor, style.rightMidStripeColor, style.rightStripeColor };
                if (id == "Haag" || id == "Werder")
                {
                    // Shoulder, sleeve and side pixels outside the two outer stripes.
                    Check(Pixel(27 + 205, 220 + 320), style.bodyColor);
                    Check(Pixel(27 + 500, 220 + 350), style.bodyColor);
                    Check(Pixel(27 + 800, 220 + 380), style.bodyColor);
                    Check(Pixel(27 + 985, 220 + 400), style.bodyColor);
                    Check(Pixel(27 + 284, 220 + 250), style.leftMidStripeColor);
                    Check(Pixel(27 + 440, 220 + 260), style.rightMidStripeColor);
                }
                // Sample both torsos at unshaded points, from left to right.
                foreach (var xs in new[] { new[] { 245, 300, 360, 400, 460 }, new[] { 787, 814, 844, 870, 904 } })
                    for (int i = 0; i < bands.Length; i++)
                        Check(Pixel(27 + xs[i], 720), bands[i]);
            }
            else if (family == TokenStyleFamily.HorizontalStripes)
            {
                var bands = new[] { style.leftStripeColor, style.leftMidStripeColor,
                    style.centerStripeColor, style.rightMidStripeColor, style.rightStripeColor };
                int[] left = { 350, 410, 490, 580, 640 };
                int[] right = { 416, 480, 550, 600, 670 };
                for (int i = 0; i < bands.Length; i++)
                {
                    Check(Pixel(350, 214 + left[i]), bands[i]);
                    Check(Pixel(810, 214 + right[i]), bands[i]);
                }
            }
            else if (family == TokenStyleFamily.Roma)
            {
                Check(Pixel(377, 599), style.accentColor);
                Check(Pixel(377, 634), style.ringColor);
                Check(Pixel(847, 647), style.accentColor);
                Check(Pixel(837, 672), style.ringColor);
            }
            else if (family == TokenStyleFamily.SingleStriped)
            {
                // Colin's stripe widens below the collar at the same x coordinate.
                Check(Pixel(333, 528), style.bodyColor);
                Check(Pixel(333, 588), style.accentColor);
            }
            else Check(Pixel(910, 700), style.bodyColor);
            Assert.That(Pixel(50, 250).a, Is.Zero);
        }
        finally
        {
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            Object.DestroyImmediate(sample);
            Object.DestroyImmediate(mat);
        }
    }
}
