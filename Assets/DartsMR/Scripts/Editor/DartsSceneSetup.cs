using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace DartsMR.Editor
{
    public static class DartsSceneSetup
    {
        public static string CreateMainScene()
        {
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty)
                throw new InvalidOperationException("Save the current scene before creating the darts scene.");
            EnsureFolder("Assets/DartsMR/Prefabs");
            EnsureFolder("Assets/DartsMR/Settings");
            var settings = ScriptableObject.CreateInstance<DartThrowSettings>();
            AssetDatabase.CreateAsset(settings, "Assets/DartsMR/Settings/ThrowSettings.asset");
            var dimensions = ScriptableObject.CreateInstance<DartboardDimensions>();
            AssetDatabase.CreateAsset(dimensions, "Assets/DartsMR/Settings/BoardDimensions.asset");
            var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/DartsMR/Materials/ProbeUnlit.mat");
            if (material == null) throw new InvalidOperationException("Missing retained unlit material.");

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var content = new GameObject("XR Session Content");
            content.SetActive(false);
            var rigPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Packages/com.meta.xr.sdk.core/Prefabs/OVRCameraRig.prefab");
            var rigObject = (GameObject)PrefabUtility.InstantiatePrefab(rigPrefab);
            rigObject.transform.SetParent(content.transform, false);
            var rig = rigObject.GetComponent<OVRCameraRig>();
            var manager = rigObject.GetComponent<OVRManager>();
            manager.isInsightPassthroughEnabled = true;
            manager.trackingOriginType = OVRManager.TrackingOrigin.FloorLevel;
            rigObject.AddComponent<OVRPassthroughLayer>();
            foreach (Camera camera in rigObject.GetComponentsInChildren<Camera>(true))
            {
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.clear;
                camera.nearClipPlane = 0.05f;
                var extra = camera.GetComponent<UniversalAdditionalCameraData>();
                if (extra != null) extra.renderPostProcessing = false;
            }
            var left = new GameObject("Left hand input").AddComponent<MrHandInput>();
            left.transform.SetParent(content.transform, false);
            left.Configure(rig, true);
            var right = new GameObject("Right hand input").AddComponent<MrHandInput>();
            right.transform.SetParent(content.transform, false);
            right.Configure(rig, false);

            var room = new GameObject("Calibrated room").AddComponent<GreyboxRoom>();
            room.transform.SetParent(content.transform, false);
            room.Configure(dimensions);
            PrefabUtility.SaveAsPrefabAsset(room.gameObject, "Assets/DartsMR/Prefabs/Room.prefab");
            var calibration = new GameObject("Room calibration").AddComponent<RoomCalibration>();
            calibration.transform.SetParent(content.transform, false);
            calibration.Configure(rig.centerEyeAnchor, room);

            var dart = new GameObject("Dart");
            var body = dart.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            var physics = new GameObject("Physics");
            physics.transform.SetParent(dart.transform, false);
            var collider = physics.AddComponent<CapsuleCollider>();
            collider.direction = 2;
            collider.radius = 0.004f;
            collider.height = 0.138f;
            collider.center = new Vector3(0f, 0f, -0.009f);
            collider.contactOffset = 0.001f;
            var visual = new GameObject("Visual");
            visual.transform.SetParent(dart.transform, false);
            Shape("Barrel", visual.transform, PrimitiveType.Cylinder, Vector3.zero,
                new Vector3(0.008f, 0.025f, 0.008f), Quaternion.Euler(90, 0, 0), material);
            Shape("Tip", visual.transform, PrimitiveType.Cylinder, new Vector3(0,0,0.05f),
                new Vector3(0.002f, 0.025f, 0.002f), Quaternion.Euler(90, 0, 0), material);
            Shape("Shaft", visual.transform, PrimitiveType.Cylinder, new Vector3(0,0,-0.05f),
                new Vector3(0.003f, 0.025f, 0.003f), Quaternion.Euler(90, 0, 0), material);
            Shape("Flight horizontal", visual.transform, PrimitiveType.Cube, new Vector3(0,0,-0.065f),
                new Vector3(0.03f, 0.001f, 0.025f), Quaternion.identity, material);
            Shape("Flight vertical", visual.transform, PrimitiveType.Cube, new Vector3(0,0,-0.065f),
                new Vector3(0.001f, 0.03f, 0.025f), Quaternion.identity, material);
            var tip = new GameObject("TipPoint");
            tip.transform.SetParent(dart.transform, false);
            tip.transform.localPosition = new Vector3(0, 0, 0.075f);
            var tipCollider = tip.AddComponent<SphereCollider>();
            tipCollider.radius = 0.002f;
            tipCollider.center = new Vector3(0f, 0f, -0.002f);
            tipCollider.contactOffset = 0.001f;
            new GameObject("GripPoint").transform.SetParent(dart.transform, false);
            dart.AddComponent<DartBody>();
            var dartAsset = PrefabUtility.SaveAsPrefabAsset(dart, "Assets/DartsMR/Prefabs/Dart.prefab");
            UnityEngine.Object.DestroyImmediate(dart);

            var app = new GameObject("Darts Application").AddComponent<DartsApp>();
            app.transform.SetParent(content.transform, false);
            app.rig = rig;
            app.left = left;
            app.right = right;
            app.room = room;
            app.calibration = calibration;
            app.dartPrefab = dartAsset.GetComponent<DartBody>();
            app.throwSettings = settings;
            var gate = new GameObject("XR Session Gate").AddComponent<XrSessionGate>();
            gate.content = content;
            var lightObject = new GameObject("Directional Light", typeof(Light));
            lightObject.GetComponent<Light>().type = LightType.Directional;
            lightObject.transform.rotation = Quaternion.Euler(45, -30, 0);
            // The renderer reference retains the procedural room's shader in Player builds.
            var shaderReference = Shape("Shader reference", gate.transform, PrimitiveType.Cube,
                new Vector3(0,-100,0), Vector3.one * 0.001f, Quaternion.identity, material);
            shaderReference.GetComponent<Renderer>().enabled = false;
            EditorSceneManager.SaveScene(scene, "Assets/Scenes/DartsMR.unity");
            AssetDatabase.SaveAssets();
            return scene.path;
        }

        private static GameObject Shape(string name, Transform parent, PrimitiveType type,
            Vector3 position, Vector3 scale, Quaternion rotation, Material material)
        {
            var shape = GameObject.CreatePrimitive(type);
            shape.name = name;
            shape.transform.SetParent(parent, false);
            shape.transform.localPosition = position;
            shape.transform.localRotation = rotation;
            shape.transform.localScale = scale;
            shape.GetComponent<Renderer>().sharedMaterial = material;
            UnityEngine.Object.DestroyImmediate(shape.GetComponent<Collider>());
            return shape;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = System.IO.Path.GetDirectoryName(path).Replace('\\','/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
        }
    }
}
