using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;

public class TackleKitPreviewTests
{
    [Test]
    public void CatalogueLoadsAllThreeColoursForEveryKit()
    {
        var root = JObject.Parse(Resources.Load<TextAsset>("Kits/kit-picker-v1-11-supported").text);
        foreach (var item in root.Properties())
        {
            var kit = TokenKitCatalog.GetPresetByIdOrAlias(item.Name);
            Assert.AreEqual(item.Name, kit.Id);
            var config = item.Value["config"];
            void Check(string field, Color actual)
            {
                Assert.AreEqual(((string)config[field]).ToUpperInvariant(),
                    "#" + ColorUtility.ToHtmlStringRGB(actual), item.Name + " " + field);
            }
            Check("shortsColor", kit.ShortsColor);
            Check("shortsStripeColor", kit.ShortsStripeColor);
            Check("socksColor", kit.SocksColor);
        }
    }

    [Test]
    public void SleeveStopsAtArmpit()
    {
        var kit = TokenKitCatalog.GetPresetByIdOrAlias("Arsenal");
        Assert.AreEqual(kit.Style.ringColor, TackleKitRenderer.Fabric(kit, 210, 155, Color.white));
        Assert.AreEqual(kit.Style.bodyColor, TackleKitRenderer.Fabric(kit, 192, 201, Color.white));
    }

    [Test]
    public void RearHemUsesShortsColourBesideTheForwardSock()
    {
        var kit = TokenKitCatalog.GetPresetByIdOrAlias("Hull");
        var trim = new Color32(220, 90, 30, 255);
        Assert.AreEqual(kit.ShortsColor, TackleKitRenderer.Fabric(kit, 186, 310, trim));
        Assert.AreEqual(kit.SocksColor, TackleKitRenderer.Fabric(kit, 232, 310, trim));
        Assert.AreEqual(kit.SocksColor, TackleKitRenderer.Fabric(kit, 180, 350, trim));
    }

    [TestCase("Arsenal", true)]
    [TestCase("Celtic", true)]
    [TestCase("Roma", true)]
    [TestCase("Everton", false)]
    [TestCase("Boca", false)]
    [TestCase("Inter", false)]
    public void CuffChoicePreservesCollar(string id, bool plain)
    {
        var kit = TokenKitCatalog.GetPresetByIdOrAlias(id);
        var trim = new Color32(220, 90, 30, 255);
        Color collar = kit.Style.family == TokenStyleFamily.Sleeved ? kit.Style.bodyColor : kit.Style.ringColor;
        Assert.AreEqual(collar, TackleKitRenderer.Fabric(kit, 150, 140, trim));
        foreach (var point in new[] { new Vector2(82, 180), new Vector2(219, 154) })
        {
            var fabric = TackleKitRenderer.Fabric(kit, point.x, point.y, Color.white);
            Assert.AreEqual(plain ? fabric : collar, TackleKitRenderer.Fabric(kit, point.x, point.y, trim));
        }
    }

    [TestCase("Everton")]
    [TestCase("Arsenal")]
    [TestCase("Inter")]
    [TestCase("Celtic")]
    [TestCase("Roma")]
    [TestCase("Boca")]
    public void RendersShadedKitOnTransparentCanvas(string id)
    {
        var kit = TokenKitCatalog.GetPresetByIdOrAlias(id);
        var image = TackleKitRenderer.Render(kit);
        try
        {
            Assert.Zero(image.GetPixel(0, 0).a);
            Assert.Greater(image.GetPixel(310, 469).a, .9f);
            Assert.AreEqual(kit.ShortsStripeColor, TackleKitRenderer.Fabric(kit, 143, 260, new Color32(220, 90, 30, 255)));
            Assert.AreEqual(kit.ShortsColor, TackleKitRenderer.Fabric(kit, 155, 260, Color.black));
            Assert.AreEqual(kit.SocksColor, TackleKitRenderer.Fabric(kit, 245, 340, Color.white));
        }
        finally { Object.DestroyImmediate(image); }
    }
}
