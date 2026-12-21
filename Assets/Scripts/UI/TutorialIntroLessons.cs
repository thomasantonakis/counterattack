using TMPro;
using UnityEngine.UI;

public static class TutorialIntroLessons
{
    public static TutorialIntro.Lesson[] Create(TutorialIntro intro)
    {
        var player = intro.fruin;
        var keeper = intro.mikhailov;
        // Move whole Step lines to reorder. The third argument identifies the card and attribute.
        return new[]
        {
            Step("Pace", "During Movement Phase, each player can move a certain number of hexes based on their pace.", player.paceValueText),
            Step("Dribbling", "When a defender tackles, the dribbler uses their dribbling attribute and a D6 roll to try to keep the ball.", player.dribblingValueText),
            Step("Tackling", "The defender tackles the dribbler using this attribute plus a D6 roll. Highest score wins. A roll of 1 is usually a foul.", player.tacklingValueText),
            Step("Resilience", "In case of a foul, roll a D6 to determine if you are injured. Rolling equal or above Resilience means you are injured.", player.resilienceValueText),
            Step("High pass", "This attribute is used with a D6 roll to decide a High Pass and Long Ball accuracy. High Pass needs 8+ total score, Long Ball needs 9+ or 10 in certain cases.", player.highPassValueText),
            Step("Heading", "After a High Pass, a header is contested. Use this attribute plus a D6 roll to win the header. You can score from headers too!.", player.headingValueText),
            Step("Shooting", "When Shooting, a D6 roll is added to the shooting attribute. Snapshots and Shots outside the penalty box have a -1 penalty!", player.shootingValueText),
            Step("Goalkeeper • Saving", "A goalkeeper uses saving to stop shots. Add Saving plus a D6 roll and compare with shooter's total score. Saving is used as tackling from keeper in their own box.", keeper.savingValueText),
            Step("Goalkeeper • Handling", "After a save, handling helps the keeper hold the ball and prevent a rebound or a corner. Roll under your Handling with a D6, and gk saved and held.", keeper.handlingValueText),
            Step("Pace", "During Movement Phase, even goalkeepers can move a certain number of hexes based on their pace.", keeper.paceValueText),
            Step("Goalkeeper • Aerial", "The goalkeeper uses aerial ability + a D6 roll to compete for HighPasses. Compare scores with headers from attackers.", keeper.aerialValueText),
            Step("High pass", "This attribute is used with a D6 roll to decide a High Pass and Long Ball accuracy. High Pass needs 8+ total score, Long Ball needs 9+ or 10 in certain cases.", keeper.highPassValueText),
            Step("Dribbling", "Dribbling works exactly as outfielders, but Goalkeepers are not that good with ball in their feet, beware of tackles.", keeper.dribblingValueText),
            Step("Resilience", "In case of a foul, roll a D6 to determine if you are injured. Rolling equal or above Resilience means you are injured.", keeper.resilienceValueText),
            Step("Bakker • Leniency", "This is a referee. In case of a foul, the offender rolls a D6. Rolling equal or above means a booking, usually a yellow card.", intro.leniency),
            Step("The pitch", "Each hex is one space. Count adjacent hexes to measure movement and look for clear paths between teammates.", photo: intro.pitch),
            Step("Zones of influence", "A defender threatens the six surrounding hexes. A ground pass through one of them risks interception.", photo: intro.zonesOfInfluence),
            Step("Final thirds", "The areas nearest each goal are the final thirds. When final-third movement is offered, eligible players get a free move of 6 paces. Now choose your squad.", photo: intro.finalThirds),
        };
    }

    private static TutorialIntro.Lesson Step(string title, string explanation, TMP_Text target = null, RawImage photo = null)
    {
        return new TutorialIntro.Lesson { title = title, explanation = explanation, target = target?.rectTransform, photo = photo };
    }
}
