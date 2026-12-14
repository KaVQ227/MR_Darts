#if UNITY_EDITOR
using System;
using UnityEngine;

namespace DartsMR
{
    public static class ThrowMathChecks
    {
        public static string Run()
        {
            var history = new ThrowPoseHistory();
            Assert(!history.TryEstimate(1, 0.06f, out _, out _), "Empty history must reject release");
            history.Add(1, Vector3.zero, Quaternion.identity);
            Assert(!history.TryEstimate(1, 0.06f, out _, out _), "Single sample must reject release");

            Vector3 expected = new Vector3(2f, -1f, 4f);
            double[] times = { 1.0, 1.011, 1.027, 1.049 };
            history.Clear();
            foreach (double time in times)
                history.Add(time, expected * (float)(time - 1), Quaternion.AngleAxis((float)(time - 1) * 90f, Vector3.up));
            Assert(history.TryEstimate(1.049, 0.06f, out Vector3 linear, out Vector3 angular), "Valid history rejected");
            Near(linear, expected, "Irregular frame-rate linear fit");
            Near(angular, Vector3.up * (Mathf.PI / 2), "Angular velocity must be radians per second in world coordinates", 0.002f);
            Assert(!history.TryEstimate(1.2, 0.06f, out _, out _), "Stale samples must reject release");

            Near(ThrowPoseHistory.CenterOfMassVelocity(Vector3.right, Vector3.up * 2, Vector3.forward * 0.1f),
                Vector3.right * 1.2f, "Rotating wrist velocity must be added exactly once");
            Quaternion rotateFrame = Quaternion.Euler(27f, 80f, -12f);
            Vector3 shifted = ThrowPoseHistory.CenterOfMassVelocity(rotateFrame * Vector3.right,
                rotateFrame * (Vector3.up * 2), rotateFrame * (Vector3.forward * 0.1f));
            Near(shifted, rotateFrame * (Vector3.right * 1.2f), "Coordinate-frame covariance");
            Near(ThrowPoseHistory.RotationVelocity(Quaternion.Euler(0, 179, 0), Quaternion.Euler(0, -179, 0), 0.02),
                Vector3.up * (2f * Mathf.Deg2Rad / 0.02f), "Quaternion wraparound", 0.002f);
            return "PASS: empty/single/stale samples, irregular timestamps, angular radians, COM rotation, coordinate frame, quaternion wraparound";
        }

        private static void Near(Vector3 actual, Vector3 expected, string name, float tolerance = 0.0002f)
        {
            Assert(Vector3.Distance(actual, expected) <= tolerance, $"{name}: expected {expected}, got {actual}");
        }

        private static void Assert(bool condition, string name)
        {
            if (!condition)
                throw new InvalidOperationException(name);
        }
    }
}
#endif
