using System;
using System.Collections.Generic;
using System.Linq;

public readonly struct SeasonCupQualification
{
    public int TeamCount { get; }
    public int MainRoundSize { get; }
    public int QualifyingMatchCount => TeamCount - MainRoundSize;
    public int DirectEntryCount => MainRoundSize - QualifyingMatchCount;

    private SeasonCupQualification(int teamCount, int mainRoundSize)
    {
        TeamCount = teamCount;
        MainRoundSize = mainRoundSize;
    }

    public static SeasonCupQualification ForTeams(int teamCount)
    {
        if (teamCount < 4) throw new ArgumentOutOfRangeException(nameof(teamCount));

        int mainRoundSize = 4;
        while (mainRoundSize <= teamCount / 2)
            mainRoundSize *= 2;

        return new SeasonCupQualification(teamCount, mainRoundSize);
    }

    // Team slots are zero-based league entry positions. Qualification winners join the direct entries.
    public SeasonCupDraw Draw(Random random)
    {
        var slots = Enumerable.Range(0, TeamCount).ToArray();
        for (int index = slots.Length - 1; index > 0; index--)
        {
            int other = random.Next(index + 1);
            (slots[index], slots[other]) = (slots[other], slots[index]);
        }

        var direct = slots.Take(DirectEntryCount).ToArray();
        var qualifiers = new (int First, int Second)[QualifyingMatchCount];
        for (int match = 0; match < qualifiers.Length; match++)
        {
            int first = DirectEntryCount + 2 * match;
            qualifiers[match] = (slots[first], slots[first + 1]);
        }

        return new SeasonCupDraw(direct, qualifiers);
    }
}

public sealed class SeasonCupDraw
{
    public IReadOnlyList<int> DirectEntries { get; }
    public IReadOnlyList<(int First, int Second)> QualifyingMatches { get; }

    [Newtonsoft.Json.JsonConstructor]
    internal SeasonCupDraw(int[] directEntries, (int First, int Second)[] qualifyingMatches)
    {
        DirectEntries = Array.AsReadOnly(directEntries);
        QualifyingMatches = Array.AsReadOnly(qualifyingMatches);
    }
}
