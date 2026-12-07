using CounterAttack.Online;
using NUnit.Framework;

[Category("KitPerceptualClashes")]
public sealed class KitPerceptualClashEditorTests
{
    [TestCase("Everton", "Chelsea")]
    [TestCase("Chelsea", "Everton")]
    public void BlueAndChelseaBlueClashInEitherTeamOrder(string homeId, string awayId)
    {
        var home = TokenKitCatalog.GetPresetByIdOrAlias(homeId);
        var away = TokenKitCatalog.GetPresetByIdOrAlias(awayId);
        Assert.That(home, Is.Not.Null);
        Assert.That(away, Is.Not.Null);
        var similarity = TokenKitCatalog.GetSimilarityBreakdown(homeId, awayId);

        Assert.That(similarity.IsClash, Is.True, $"Body similarity was {similarity.BodyColorSimilarity:0.0}%.");
        Assert.That(similarity.BodyColorSimilarity, Is.EqualTo(95f).Within(1f));
        Assert.That(CreateNewGameManager.ValidateSelectedKits(home, away, null, null, similarity),
            Is.EqualTo("Home outfield too similar to Away Outfield."));

        var onlineSettings = OnlineSetupAgreementEditorTests.Valid();
        onlineSettings.homeKit = home.Id;
        onlineSettings.awayKit = away.Id;
        Assert.That(OnlineSetupRules.Validate(onlineSettings), Is.EqualTo("Home outfield too similar to Away Outfield."));
    }

    [TestCase("Everton", "Napoli")]
    [TestCase("Chelsea", "Napoli")]
    [TestCase("Everton", "ManU")]
    [TestCase("Chelsea", "Fiorentina")]
    public void DistinguishableBodyColorsRemainCompatible(string homeId, string awayId)
    {
        Assert.That(TokenKitCatalog.GetPresetByIdOrAlias(homeId), Is.Not.Null);
        Assert.That(TokenKitCatalog.GetPresetByIdOrAlias(awayId), Is.Not.Null);
        Assert.That(TokenKitCatalog.GetSimilarityBreakdown(homeId, awayId).IsClash, Is.False);
    }

    [Test]
    public void BodyAccountsForThreeQuartersOfTheSimilarityIndex()
    {
        var similarity = TokenKitCatalog.GetSimilarityBreakdown("Everton", "Chelsea");
        Assert.That(similarity.BodyColorSimilarity, Is.GreaterThan(similarity.TopFaceSimilarity));
        Assert.That(similarity.OverallScore, Is.EqualTo(
            0.75f * similarity.BodyColorSimilarity + 0.25f * similarity.TopFaceSimilarity).Within(0.01f));
    }
}
