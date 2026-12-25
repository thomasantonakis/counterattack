using NUnit.Framework;
using UnityEngine;
using Hair = PlayerAppearance.HairStyle;
using Beard = PlayerAppearance.FacialStyle;

public class TackleAppearanceTests
{
    [Test]
    public void RepaintsSkinAndHairWithoutTouchingKitOrBoots()
    {
        var image = TackleKitRenderer.Render(TokenKitCatalog.GetPresetByIdOrAlias("Arsenal"));
        try
        {
            Color At(int x, int y) => image.GetPixel(x, 679 - y);
            var anchors = new[] { At(310,200), At(414,151), At(300,342), At(480,490), At(590,550) };
            TackleAppearance.Apply(image, Color.green, Hair.ShortStraight, Color.red, Beard.ShortBeard, Color.blue);
            Assert.Greater(At(330,65).g, .8f);
            Assert.Greater(At(97,265).g, .8f);
            Assert.Greater(At(415,430).g, .8f);
            Assert.Greater(At(315,41).r, .8f);
            Assert.Greater(At(339,138).b, .8f);
            CollectionAssert.AreEqual(anchors, new[] { At(310,200), At(414,151), At(300,342), At(480,490), At(590,550) });
        }
        finally { Object.DestroyImmediate(image); }
    }

    [Test]
    public void StylesProduceDistinctSilhouettesAndShading()
    {
        var heads = new System.Collections.Generic.HashSet<string>();
        void Capture(Hair hair, Beard beard)
        {
            var image = TackleKitRenderer.Render(TokenKitCatalog.GetPresetByIdOrAlias("Everton"));
            try
            {
                TackleAppearance.Apply(image, Color.white, hair, Color.black, beard, Color.black);
                var pixels = image.GetPixels(220, 500, 192, 220);
                var values = System.Array.ConvertAll(pixels, p => (byte)(p.r * 128 + p.a * 127));
                Assert.IsTrue(heads.Add(System.Convert.ToBase64String(values)), $"{hair} / {beard}");
            }
            finally { Object.DestroyImmediate(image); }
        }
        foreach (Hair hair in System.Enum.GetValues(typeof(Hair))) Capture(hair, Beard.None);
        foreach (Beard beard in System.Enum.GetValues(typeof(Beard)))
            if (beard != Beard.None) Capture(Hair.Bald, beard);
    }
}
