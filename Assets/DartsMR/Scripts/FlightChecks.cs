#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DartsMR
{
    public static class FlightChecks
    {
        public static string Run()
        {
            if (!Application.isPlaying) throw new InvalidOperationException("Run the collision checks in Play Mode.");
            var scene = SceneManager.CreateScene("Dart tests " + Guid.NewGuid(), new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            const string root = "Assets/DartsMR/";
            var settings = AssetDatabase.LoadAssetAtPath<DartThrowSettings>(root + "Settings/ThrowSettings.asset");
            var dimensions = AssetDatabase.LoadAssetAtPath<DartboardDimensions>(root + "Settings/BoardDimensions.asset");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(root + "Prefabs/Dart.prefab");
            var observations = new List<string>();
            try
            {
                var roomObject = new GameObject("Test room");
                SceneManager.MoveGameObjectToScene(roomObject, scene);
                var room = roomObject.AddComponent<GreyboxRoom>();
                room.Configure(dimensions);
                room.ApplyBoard(new WallPlacement { Center = Vector3.zero, Rotation = Quaternion.identity, Width = 1f }, 0f, 1.73f);
                Vector3 center = room.BoardRoot.position;
                var dartObject = UnityEngine.Object.Instantiate(prefab);
                SceneManager.MoveGameObjectToScene(dartObject, scene);
                var dart = dartObject.GetComponent<DartBody>();
                dart.Configure(null, null, settings);
                var physics = scene.GetPhysicsScene();
                int events = 0;
                dart.ImpactResolved += (_, _) => events++;

                void Shot(string label, float speed, float velocityYaw, float dartYaw, bool shouldStick)
                {
                    events = 0;
                    Vector3 direction = Quaternion.Euler(0, velocityYaw, 0) * Vector3.back;
                    Quaternion orientation = Quaternion.LookRotation(Quaternion.Euler(0, dartYaw, 0) * Vector3.back);
                    Vector3 start = center - direction * 0.14f;
                    dart.SetHomePose(start, orientation);
                    Physics.SyncTransforms();
                    dart.BeginFlight(direction * speed, Vector3.zero);
                    for (int i = 0; i < 35; i++)
                    {
                        physics.Simulate(0.01f);
                        dart.SampleFlight(0.01f);
                    }
                    observations.Add($"{label} {speed:F1} m/s: stuck={dart.IsStuck}, events={events}");
                    Require(dart.IsStuck == shouldStick && events == 1, observations[observations.Count - 1]);
                    if (shouldStick) Require(Mathf.Abs(dart.EntryPoint.z - center.z) < 0.001f, "Entry plane");
                    dart.CheckFlightLimits(float.MaxValue);
                    Require(events == 1, "Duplicate contact or timeout: " + label);
                }
                Shot("straight", 2f, 0, 0, true);
                Shot("straight", 8f, 0, 0, true);
                Shot("CCD", 24f, 0, 0, true);
                Shot("oblique valid", 5f, 20, 20, true);
                Shot("weak", 0.8f, 0, 0, false);
                Shot("glancing", 8f, 65, 65, false);
                Shot("shaft", 8f, 0, 90, false);
                Shot("tail", 8f, 0, 180, false);

                events = 0;
                Vector3 launch = center + Vector3.forward * 1.55f;
                dart.SetHomePose(launch, Quaternion.LookRotation(Vector3.left));
                Physics.SyncTransforms();
                Vector3 launchVelocity = new Vector3(0f, 1.25f, -6f);
                var body = dart.GetComponent<Rigidbody>();
                dart.BeginFlight(launchVelocity, Vector3.up * 35f);
                Require(Vector3.Distance(body.linearVelocity, launchVelocity) < 0.0001f, "Assist does not alter launch velocity");
                float assistedAngle = 180f;
                for (int i = 0; i < 40 && dart.IsFlying; i++)
                {
                    physics.Simulate(0.01f);
                    dart.SampleFlight(0.01f);
                    if (i == 18) assistedAngle = Vector3.Angle(body.rotation * Vector3.forward, body.linearVelocity);
                }
                Require(assistedAngle < 35f && dart.IsStuck && events == 1, $"Assisted release: {assistedAngle:F1} degrees, stuck={dart.IsStuck}, events={events}");
                observations.Add($"Assisted sideways release with wrist spin: {assistedAngle:F1} degrees after 190 ms, one hit");

                dart.SetHomePose(center + Vector3.right, Quaternion.identity);
                events = 0;
                dart.BeginFlight(Vector3.right, Vector3.zero);
                dart.CheckFlightLimits(float.MaxValue);
                dart.CheckFlightLimits(float.MaxValue);
                Require(!dart.IsFlying && !dart.IsStuck && events == 1, "Timeout must resolve once");
                dart.ResetToHome();
                events = 0;
                dart.BeginFlight(Vector3.right, Vector3.zero);
                dart.GetComponent<Rigidbody>().position += Vector3.right * (settings.maximumFlightRange + 1);
                dart.CheckFlightLimits(Time.time);
                Require(!dart.IsFlying && events == 1, "Outside range must resolve once on reuse");
                observations.Add("timeout, bounds and reuse: passed");
                return string.Join("\n", observations);
            }
            finally { SceneManager.UnloadSceneAsync(scene); }
        }

        private static void Require(bool valid, string message)
        {
            if (!valid) throw new InvalidOperationException(message);
        }
    }
}
#endif
