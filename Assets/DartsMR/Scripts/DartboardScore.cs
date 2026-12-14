using UnityEngine;

namespace DartsMR
{
    public readonly struct DartboardScore
    {
        public readonly int Points;
        public readonly string Label;

        private DartboardScore(int points, string label)
        {
            Points = points;
            Label = label;
        }

        public static DartboardScore Miss => new DartboardScore(0, "Промах");

        // Local +Z faces the player. On the board, clockwise from +Y moves toward -X.
        // Ring edges belong to the ring, the bull edge to the inner region, and a
        // sector edge to the next clockwise sector. Tiny tolerances cover float roundoff.
        public static DartboardScore FromLocalTip(Vector2 tip, DartboardDimensions board)
        {
            const float edge = 0.0000001f;
            float radius = tip.magnitude;
            if (float.IsNaN(radius) || radius > board.DoubleOuterRadius + edge) return Miss;
            if (radius <= board.InnerBullRadius + edge) return new DartboardScore(50, "Центр");
            if (radius <= board.OuterBullRadius + edge) return new DartboardScore(25, "Внешний центр");
            float angle = Mathf.Repeat(Mathf.Atan2(-tip.x, tip.y) * Mathf.Rad2Deg + 9f + 0.0001f, 360f);
            int sector = DartboardDimensions.ClockwiseNumbers[Mathf.Min(19, Mathf.FloorToInt(angle / 18f))];
            if (radius >= board.DoubleOuterRadius - board.RingWidth - edge)
                return new DartboardScore(sector * 2, $"D{sector}");
            if (radius >= board.TripleOuterRadius - board.RingWidth - edge && radius <= board.TripleOuterRadius + edge)
                return new DartboardScore(sector * 3, $"T{sector}");
            return new DartboardScore(sector, sector.ToString());
        }
    }
}
