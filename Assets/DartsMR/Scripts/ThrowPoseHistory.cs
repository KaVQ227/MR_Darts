using System.Collections.Generic;
using UnityEngine;

namespace DartsMR
{
    /// <summary>World-space controller poses sampled once per Update.</summary>
    public sealed class ThrowPoseHistory
    {
        private struct Sample
        {
            public double time;
            public Vector3 position;
            public Quaternion rotation;
        }

        private readonly List<Sample> samples = new List<Sample>(64);
        public int Count => samples.Count;

        public void Clear() => samples.Clear();

        public void Add(double time, Vector3 position, Quaternion rotation)
        {
            if (samples.Count > 0 && time <= samples[samples.Count - 1].time)
                return;

            samples.Add(new Sample { time = time, position = position, rotation = rotation });
            while (samples.Count > 64 || time - samples[0].time > 0.2)
                samples.RemoveAt(0);
        }

        public bool TryEstimate(double now, float window, out Vector3 velocity, out Vector3 angularVelocity)
        {
            velocity = Vector3.zero;
            angularVelocity = Vector3.zero;
            if (samples.Count < 2)
                return false;

            Sample last = samples[samples.Count - 1];
            if (now - last.time > 0.05 || now < last.time)
                return false;

            int firstIndex = samples.Count - 1;
            while (firstIndex > 0 && last.time - samples[firstIndex - 1].time <= window)
                firstIndex--;

            Sample first = samples[firstIndex];
            double span = last.time - first.time;
            if (span < 0.005)
                return false;

            // Fit controller position against actual timestamps, independent of frame rate.
            double meanTime = 0;
            Vector3 meanPosition = Vector3.zero;
            int count = samples.Count - firstIndex;
            for (int i = firstIndex; i < samples.Count; i++)
            {
                meanTime += samples[i].time - last.time;
                meanPosition += samples[i].position;
            }
            meanTime /= count;
            meanPosition /= count;

            double denominator = 0;
            Vector3 numerator = Vector3.zero;
            for (int i = firstIndex; i < samples.Count; i++)
            {
                double t = samples[i].time - last.time - meanTime;
                denominator += t * t;
                numerator += (samples[i].position - meanPosition) * (float)t;
                if (i > firstIndex)
                {
                    double dt = samples[i].time - samples[i - 1].time;
                    angularVelocity += RotationVelocity(samples[i - 1].rotation, samples[i].rotation, dt) * (float)dt;
                }
            }
            velocity = numerator / (float)denominator;
            angularVelocity /= (float)span;
            return IsFinite(velocity) && IsFinite(angularVelocity);
        }

        public static Vector3 RotationVelocity(Quaternion previous, Quaternion current, double seconds)
        {
            if (seconds <= 0)
                return Vector3.zero;
            Quaternion delta = current * Quaternion.Inverse(previous);
            Vector3 vector = new Vector3(delta.x, delta.y, delta.z);
            float sine = vector.magnitude;
            if (sine < 0.0000001f || !IsFinite(vector))
                return Vector3.zero;
            // atan2 keeps precision for small frame-to-frame rotations.
            float angle = 2f * Mathf.Atan2(sine, delta.w);
            if (angle > Mathf.PI)
                angle -= 2f * Mathf.PI;
            return vector / sine * (angle / (float)seconds);
        }

        public static Vector3 CenterOfMassVelocity(Vector3 controllerVelocity, Vector3 angularVelocity, Vector3 offset)
        {
            return controllerVelocity + Vector3.Cross(angularVelocity, offset);
        }

        public static bool IsFinite(Vector3 value)
        {
            return !(float.IsNaN(value.x) || float.IsInfinity(value.x) ||
                     float.IsNaN(value.y) || float.IsInfinity(value.y) ||
                     float.IsNaN(value.z) || float.IsInfinity(value.z));
        }
    }
}
