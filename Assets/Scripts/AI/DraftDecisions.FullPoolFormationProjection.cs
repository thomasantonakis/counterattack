using System.Collections.Generic;

public static partial class DraftDecisions
{
    // Match the regular solver's skip-first, then jersey-order tie breaking. Reuse
    // numeric memo storage and fixed roster scores across a full catalog of candidates.
    private sealed class FullPoolFormationProjection
    {
        private readonly int seatCount = FormationSlots.Length;
        private readonly int maskCount = 1 << FormationSlots.Length;
        private readonly Player[] players;
        private readonly float[] roleScores;
        private readonly int[] generationByState;
        private readonly float[] scoreByState;
        private readonly byte[] choiceByState;
        private int generation;

        public FullPoolFormationProjection(List<Player> roster)
        {
            players = new Player[roster.Count + 1];
            roster.CopyTo(players);
            roleScores = new float[players.Length * seatCount];
            generationByState = new int[players.Length * maskCount];
            scoreByState = new float[generationByState.Length];
            choiceByState = new byte[generationByState.Length];
            for (int index = 0; index < roster.Count; index++)
                ScoreRoles(index);
        }

        public List<StarterAssignment> Project(Player candidate)
        {
            int candidateIndex = players.Length - 1;
            players[candidateIndex] = candidate;
            ScoreRoles(candidateIndex);
            generation++;
            BestScore(0, 0);

            int mask = 0;
            var assignments = new List<StarterAssignment>(seatCount);
            for (int index = 0; index < players.Length && mask != maskCount - 1; index++)
            {
                int seat = choiceByState[index * maskCount + mask] - 1;
                if (seat < 0) continue;
                var slot = FormationSlots[seat];
                assignments.Add(new StarterAssignment(players[index], slot.Role, slot.RoleName, slot.JerseyNumber,
                    roleScores[index * seatCount + seat]));
                mask |= 1 << seat;
            }

            assignments.Sort((first, second) => first.JerseyNumber.CompareTo(second.JerseyNumber));
            return assignments;
        }

        private void ScoreRoles(int playerIndex)
        {
            for (int seat = 0; seat < seatCount; seat++)
                roleScores[playerIndex * seatCount + seat] = GetSlotScore(players[playerIndex], FormationSlots[seat]);
        }

        private float BestScore(int playerIndex, int mask)
        {
            if (playerIndex == players.Length || mask == maskCount - 1) return 0f;
            int state = playerIndex * maskCount + mask;
            if (generationByState[state] == generation) return scoreByState[state];

            int next = playerIndex + 1;
            float best = BestScore(next, mask);
            byte choice = 0;
            for (int seat = 0; seat < seatCount; seat++)
            {
                int bit = 1 << seat;
                if ((mask & bit) != 0) continue;
                float score = roleScores[playerIndex * seatCount + seat] + BestScore(next, mask | bit);
                if (score <= best) continue;
                best = score;
                choice = (byte)(seat + 1);
            }

            generationByState[state] = generation;
            scoreByState[state] = best;
            choiceByState[state] = choice;
            return best;
        }
    }
}
