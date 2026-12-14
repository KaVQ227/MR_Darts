using UnityEngine;

namespace DartsMR
{
    // The local XY plane at Z = 0 is the board's front. +Z points into the room.
    public sealed class DartboardFace : MonoBehaviour
    {
        public DartboardDimensions dimensions;

        public bool TryGetEntryPoint(Vector3 contact, Vector3 contactNormal, Vector3 nose, Vector3 velocity,
            DartThrowSettings settings, out Vector3 entry)
        {
            entry = default;
            if (dimensions == null) return false;
            Vector3 normal = transform.forward;
            float normalSpeed = Vector3.Dot(-normal, velocity);
            if (normalSpeed <= 0f || normalSpeed < settings.minimumNormalSpeed ||
                Vector3.Dot(normal, contactNormal) <= 0.9f ||
                Vector3.Angle(velocity, -normal) > settings.maximumEntryAngle ||
                Vector3.Angle(nose, -normal) > settings.maximumEntryAngle)
                return false;
            float gap = Vector3.Dot(contact - transform.position, normal);
            if (Mathf.Abs(gap) > settings.tipTolerance) return false;
            entry = contact + velocity * (gap / normalSpeed);
            Vector3 local = transform.InverseTransformPoint(entry);
            float playableRadius = dimensions.DoubleOuterRadius;
            return local.x * local.x + local.y * local.y <= playableRadius * playableRadius;
        }
    }
}
