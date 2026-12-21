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
            Step("Fruin • Pace", "During Movement Phase, each player can move a certain number of hexes based on their pace. Fruin's pace of 4 gives him four steps.", player.paceValueText),
            Step("Heading", "Fruin has 6 for heading. Aim a high pass at him to make the most of his strength in the air.", player.headingValueText),
            Step("High pass", "This rating helps Fruin deliver an accurate ball over defenders.", player.highPassValueText),
            Step("Dribbling", "When a defender tackles, The dribbler uses their dribbling attribute and a D6 roll to try to keep the ball.", player.dribblingValueText),
            Step("Tackling", "The defender tackles the dribbler using this attribute plus a D6 roll. Highest score wins. A roll of 1 is usually a foul.", player.tacklingValueText),
            Step("Resilience", "A high rating helps Fruin avoid injury after a foul.", player.resilienceValueText),
            Step("Shooting", "When Shooting, a D6 roll is added to the shooting attribute. Snapshots and Shots outside the penalty box have a -1 penalty!", player.shootingValueText),
            Step("Mikhailov • Aerial", "The goalkeeper uses aerial ability to compete for high balls.", keeper.aerialValueText),
            Step("Dribbling", "Mikhailov has only 1 for dribbling. Pass before a forward can challenge him.", keeper.dribblingValueText),
            Step("Pace", "Pace determines how far Mikhailov can move in a normal move.", keeper.paceValueText),
            Step("Resilience", "Resilience helps the keeper withstand fouls.", keeper.resilienceValueText),
            Step("Saving", "Mikhailov uses saving to stop shots. A rating of 6 makes him a strong shot stopper.", keeper.savingValueText),
            Step("Handling", "After a save, handling helps the keeper hold the ball and prevent a rebound.", keeper.handlingValueText),
            Step("High pass", "Mikhailov can send the ball over the press to a teammate upfield.", keeper.highPassValueText),
            Step("Bakker • Leniency", "Bakker is the referee. His leniency of 4 affects whether a foul earns a booking.", intro.leniency),
            Step("The pitch", "Each hex is one space. Count adjacent hexes to measure movement and look for clear paths between teammates.", photo: intro.pitch),
            Step("Zones of influence", "A defender threatens the six surrounding hexes. A ground pass through one of them risks interception.", photo: intro.zonesOfInfluence),
            Step("Final thirds", "The areas nearest each goal are the final thirds. When final-third movement is offered, reposition players there to cover a run or create space. Now choose your squad.", photo: intro.finalThirds),
        };
    }

    private static TutorialIntro.Lesson Step(string title, string explanation, TMP_Text target = null, RawImage photo = null)
    {
        return new TutorialIntro.Lesson { title = title, explanation = explanation, target = target?.rectTransform, photo = photo };
    }
}
