using UnityEngine;

namespace DartsMR
{
    [CreateAssetMenu(menuName = "Darts MR/Board dimensions")]
    public sealed class DartboardDimensions : ScriptableObject
    {
        // WDF Playing and Tournament Rules, revision 20, section 4.01.
        // https://site.dartswdf.com/wp-content/uploads/2020/05/2018-02-28_WDF_Playing_and_Tournament_Rules_rev20.pdf
        [Min(0.001f)] public float BoardRadius = 0.2255f;
        [Min(0.001f)] public float DoubleOuterRadius = 0.17f;
        [Min(0.001f)] public float TripleOuterRadius = 0.1074f;
        [Min(0.001f)] public float RingWidth = 0.008f;
        [Min(0.001f)] public float OuterBullRadius = 0.0159f;
        [Min(0.001f)] public float InnerBullRadius = 0.00635f;
        [Min(0.01f)] public float CenterHeight = 1.73f;
        [Min(0.1f)] public float ThrowDistance = 2.37f;
        [Min(0.001f)] public float BoardThickness = 0.04f;

        public static readonly int[] ClockwiseNumbers =
            { 20, 1, 18, 4, 13, 6, 10, 15, 2, 17, 3, 19, 7, 16, 8, 11, 14, 9, 12, 5 };

        public bool IsValid => InnerBullRadius > 0f && OuterBullRadius > InnerBullRadius &&
            TripleOuterRadius - RingWidth > OuterBullRadius && RingWidth > 0f &&
            DoubleOuterRadius - RingWidth > TripleOuterRadius && BoardRadius > DoubleOuterRadius;
    }
}
