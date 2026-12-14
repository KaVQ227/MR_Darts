#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;

namespace DartsMR
{
    public static class CalibrationChecks
    {
        public static string Run()
        {
            if (!Application.isPlaying) throw new InvalidOperationException("Run the calibration checks in Play Mode.");
            var root = new GameObject("Calibration test");
            try
            {
                var room = root.AddComponent<GreyboxRoom>();
                room.Configure(AssetDatabase.LoadAssetAtPath<DartboardDimensions>("Assets/DartsMR/Settings/BoardDimensions.asset"));
                var calibration = root.AddComponent<RoomCalibration>();
                calibration.Configure(root.transform, room);
                int confirmed = 0;
                calibration.TableConfirmed += () => confirmed++;

                void Point(Vector3 point)
                {
                    calibration.TickPointer(point - Vector3.forward * calibration.PointerDistance, Quaternion.identity, 0f);
                    calibration.PlacePoint();
                }

                Point(new Vector3(-0.5f, 1.6f, 2f));
                Point(new Vector3(-0.4f, 1.6f, 2f));
                Require(calibration.Stage == CalibrationStage.WallSecond, "Short wall rejected");
                Point(new Vector3(0.5f, 1.6f, 2f));
                Require(calibration.Stage == CalibrationStage.WallPreview && Vector3.Dot(room.BoardRoot.forward, Vector3.back) > 0.99f,
                    "Wall preview orientation");
                calibration.SetFloorHeight(0.2f);
                Require(Mathf.Abs(room.BoardRoot.position.y - 1.93f) < 0.001f, "Board height above calibrated floor");
                calibration.Confirm();
                Point(new Vector3(-0.4f, 0.8f, 0.5f));
                Point(new Vector3(0.4f, 0.8f, 0.5f));
                Point(new Vector3(0.1f, 0.8f, 0.5f));
                Require(calibration.Stage == CalibrationStage.TableThird, "Collinear table rejected");
                Point(new Vector3(0.2f, 0.8f, 0.9f));
                Require(calibration.Stage == CalibrationStage.TablePreview, "Three-point table preview");
                calibration.AdjustTableSize(0.1f, 0.05f);
                var collider = room.TableRoot.Find("Physics").GetComponent<BoxCollider>();
                Require(Mathf.Abs(collider.size.x - 0.9f) < 0.001f && Mathf.Abs(collider.size.z - 0.45f) < 0.001f,
                    "Adjusted table dimensions");
                calibration.Confirm();
                Require(calibration.IsReady && confirmed == 1 && room.DartSpawnPoses.Length == 3, "Ready with three darts");
                foreach (Transform spawn in room.DartSpawnPoses)
                    Require(Mathf.Abs(spawn.localPosition.x) + 0.015f < collider.size.x / 2f &&
                        Mathf.Abs(spawn.localPosition.z) + 0.075f < collider.size.z / 2f, "Dart inside table bounds");

                calibration.ResetCalibration();
                Require(calibration.Stage == CalibrationStage.WallFirst && !room.TableRoot.gameObject.activeSelf, "Reset scene");
                Point(new Vector3(2f, 1.5f, -0.5f));
                Point(new Vector3(2f, 1.5f, 0.5f));
                Require(calibration.PreviewValid && Vector3.Dot(room.BoardRoot.forward, Vector3.left) > 0.99f, "Rotated wall");
                calibration.Confirm();
                calibration.PlaceVirtualStand(new Vector3(0.2f, 0.7f, 0.6f), Quaternion.identity);
                calibration.Confirm();
                Require(calibration.IsReady && confirmed == 2, "Explicit virtual stand path");
                return "PASS: two walls, invalid points, floor, three-point table, adjustment, dart poses, reset, virtual stand";
            }
            finally { UnityEngine.Object.Destroy(root); }
        }

        private static void Require(bool valid, string message)
        {
            if (!valid) throw new InvalidOperationException(message);
        }
    }
}
#endif
