using System;
using System.Collections.Generic;

namespace DartsMR
{
    internal sealed class RoundMatch
    {
        public enum Stage { Setup, Playing, BetweenRounds, Finished }
        private enum DartState { Available, InFlight, Resolved }

        private readonly DartState[] darts;
        private readonly List<int> results;
        public Stage Current { get; private set; }
        public int Round { get; private set; }
        public int Remaining { get; private set; }
        public int Total { get; private set; }
        public int? Previous { get; private set; }
        public int Best { get; private set; }
        public IReadOnlyList<int> Results => results;

        public RoundMatch(int dartsPerRound)
        {
            if (dartsPerRound <= 0) throw new ArgumentOutOfRangeException(nameof(dartsPerRound));
            darts = new DartState[dartsPerRound];
            results = new List<int>(dartsPerRound);
        }

        public void ReturnToSetup()
        {
            Current = Stage.Setup;
        }

        public void Start()
        {
            Round = 1;
            Previous = null;
            ResetRound();
        }

        public bool BeginThrow(int dart)
        {
            if (Current != Stage.Playing || dart < 0 || dart >= darts.Length || darts[dart] != DartState.Available)
                return false;
            darts[dart] = DartState.InFlight;
            Remaining--;
            return true;
        }

        public bool ResolveThrow(int dart, int points)
        {
            if (Current != Stage.Playing || dart < 0 || dart >= darts.Length || darts[dart] != DartState.InFlight)
                return false;
            darts[dart] = DartState.Resolved;
            Total += points;
            results.Add(points);
            if (results.Count == darts.Length)
            {
                Best = Math.Max(Best, Total);
                Current = !Previous.HasValue || Total > Previous.Value ? Stage.BetweenRounds : Stage.Finished;
            }
            return true;
        }

        public bool NextRound()
        {
            if (Current != Stage.BetweenRounds) return false;
            Previous = Total;
            Round++;
            ResetRound();
            return true;
        }

        private void ResetRound()
        {
            Array.Clear(darts, 0, darts.Length);
            results.Clear();
            Remaining = darts.Length;
            Total = 0;
            Current = Stage.Playing;
        }
    }
}
