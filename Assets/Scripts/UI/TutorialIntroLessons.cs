using TMPro;
using UnityEngine.UI;

public static class TutorialIntroLessons
{
    public static TutorialIntro.Lesson[] Create(TutorialIntro intro)
    {
        var player = intro.fruin;
        var keeper = intro.mikhailov;
        return new[]
        {
            Step("Fruin • Pace", "Count the hexes Fruin can move in a normal move. His pace of 4 gives him four steps.", player.paceValueText),
            Step("Dribbling", "When a defender tackles, Fruin uses dribbling to keep the ball.", player.dribblingValueText),
            Step("Heading", "Fruin has 6 for heading. Aim a high pass at him to make the most of his strength in the air.", player.headingValueText),
            Step("High pass", "This rating helps Fruin deliver an accurate ball over defenders.", player.highPassValueText),
            Step("Resilience", "A high rating helps Fruin avoid injury after a foul.", player.resilienceValueText),
            Step("Shooting", "Fruin adds shooting to his roll when he shoots at goal.", player.shootingValueText),
            Step("Tackling", "With only 1 for tackling, Fruin is a poor choice to win the ball back.", player.tacklingValueText),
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
