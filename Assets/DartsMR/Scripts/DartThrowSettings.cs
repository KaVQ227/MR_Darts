using UnityEngine;

namespace DartsMR
{
    [CreateAssetMenu(menuName = "Darts MR/Throw Settings")]
    public sealed class DartThrowSettings : ScriptableObject
    {
        [Min(0.005f)] public float mass = 0.024f;
        public Vector3 centerOfMass = Vector3.zero;
        [Min(0.01f)] public float grabRadius = 0.11f;
        public Vector3 heldLocalPosition = new Vector3(0f, 0.015f, 0.065f);
        public Vector3 heldLocalEuler = Vector3.zero;
        [Range(0.015f, 0.12f)] public float velocityWindow = 0.055f;
        [Min(1f)] public float maximumReleaseSpeed = 25f;
        [Min(1f)] public float maximumAngularSpeed = 120f;
        [Min(1f)] public float returnAfterSeconds = 10f;
        [Min(0f)] public float linearDamping = 0.08f;
        [Min(0f)] public float angularDamping = 0.18f;
        [Range(0f, 1f)] public float releaseTumbleRetention = 0.22f;
        [Min(0f)] public float flightAlignmentRate = 12f;
        [Min(0f)] public float flightAngularResponse = 23f;
        [Min(0.1f)] public float maximumFlightRange = 18f;
        [Min(0.1f)] public float maximumFall = 2.5f;
        [Min(0f)] public float minimumNormalSpeed = 1.4f;
        [Range(0f, 85f)] public float maximumEntryAngle = 42f;
        [Range(0.001f, 0.015f)] public float tipTolerance = 0.009f;
        [Range(0f, 0.02f)] public float embeddedDepth = 0.008f;
        [Range(0f, 1f)] public float soundVolume = 0.65f;
        [Range(0f, 1f)] public float hapticStrength = 0.55f;
    }
}
