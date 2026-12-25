/// <summary>
/// How long a person takes for each choice. A CPU answers at once, so without this a match between CPUs holds several
/// times the football that two people play in the same minutes. The match clock is charged this time, and nobody waits.
/// </summary>
public static class HumanPace
{
    /// <summary>Seconds for one choice. Never more than the game itself allows for a choice of that kind.</summary>
    public static float Seconds(RoomActionCandidate choice)
    {
        if (choice == null) return 0f;
        if (choice.actionType == RoomActionType.Roll || choice.step == RoomDecisionStep.Roll) return 1f;
        if (choice.isForfeit) return 2f;
        return choice.step switch
        {
            RoomDecisionStep.ChooseActionType => 6f,
            RoomDecisionStep.ChooseActor => 5f,
            RoomDecisionStep.ChooseTarget => 4f,
            RoomDecisionStep.Confirm => 1f,
            _ => 3f
        };
    }
}
