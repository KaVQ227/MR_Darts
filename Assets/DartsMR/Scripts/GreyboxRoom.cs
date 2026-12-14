using System.Collections.Generic;
using UnityEngine;

namespace DartsMR
{
    public sealed class GreyboxRoom : MonoBehaviour
    {
        [SerializeField] private DartboardDimensions dimensions;
        [SerializeField] private GameObject boardCasingVisual;
        [SerializeField] private GameObject tableSurfaceVisual;
        private Transform boardRoot;
        private Transform tableRoot;
        private Transform lineRoot;
        private readonly List<Object> ownedAssets = new List<Object>();
        private readonly List<Transform> dartSpawns = new List<Transform>();
        private int dartsPerRound = 3;
        public Transform[] DartSpawnPoses => dartSpawns.ToArray();
        public Transform BoardRoot => boardRoot;
        public Transform TableRoot => tableRoot;
        public DartboardDimensions Dimensions => dimensions;

        public void Configure(DartboardDimensions boardDimensions) => dimensions = boardDimensions;
        public void ConfigureDartCount(int count) => dartsPerRound = count;

        public void ApplyBoard(WallPlacement wall, float floorHeight, float boardHeight)
        {
            if (dimensions == null || !dimensions.IsValid)
                throw new System.InvalidOperationException("Некорректные размеры мишени.");
            if (boardRoot == null) BuildBoard();
            Vector3 center = wall.Center;
            center.y = floorHeight + boardHeight;
            boardRoot.SetPositionAndRotation(center + wall.Normal * 0.025f, wall.Rotation);
            boardRoot.gameObject.SetActive(true);
            if (lineRoot == null)
            {
                lineRoot = CreateCube("Throw line", transform, Vector3.zero,
                    new Vector3(0.8f, 0.003f, 0.025f), CreateMaterial(new Color(1f, 0.7f, 0.05f)), false).transform;
            }
            Vector3 linePosition = boardRoot.position + wall.Normal * dimensions.ThrowDistance;
            linePosition.y = floorHeight + 0.004f;
            lineRoot.SetPositionAndRotation(linePosition, wall.Rotation);
            lineRoot.gameObject.SetActive(true);
        }

        public void ApplyTable(TablePlacement table)
        {
            if (tableRoot == null)
            {
                tableRoot = new GameObject("Virtual dart stand").transform;
                tableRoot.SetParent(transform, false);
                var artRoot = new GameObject("Visual").transform;
                artRoot.SetParent(tableRoot, false);
                if (tableSurfaceVisual == null)
                    CreateCube("Greybox top", artRoot, Vector3.down * 0.015f,
                        new Vector3(1f, 0.03f, 1f), CreateMaterial(new Color(0.18f, 0.22f, 0.25f)), false);
                else
                    InstantiateVisual(tableSurfaceVisual, artRoot);
                var physical = new GameObject("Physics");
                physical.transform.SetParent(tableRoot, false);
                physical.AddComponent<BoxCollider>();
                for (int i = 0; i < dartsPerRound; i++)
                {
                    var spawn = new GameObject("Dart spawn " + (i + 1)).transform;
                    spawn.SetParent(tableRoot, false);
                    dartSpawns.Add(spawn);
                }
            }
            tableRoot.SetPositionAndRotation(table.Center, table.Rotation);
            Transform visual = tableRoot.Find("Visual");
            visual.localScale = new Vector3(table.Width, 1f, table.Depth);
            var physicalCollider = tableRoot.Find("Physics").GetComponent<BoxCollider>();
            physicalCollider.size = new Vector3(table.Width, 0.03f, table.Depth);
            physicalCollider.center = new Vector3(0f, -0.015f, 0f);
            float spread = Mathf.Min(0.12f, table.Width / (dartSpawns.Count + 1f));
            for (int i = 0; i < dartSpawns.Count; i++)
            {
                // +Z points to the tip. Darts lie along the depth of the table.
                dartSpawns[i].localPosition = new Vector3((i - (dartSpawns.Count - 1) * 0.5f) * spread, 0.018f, 0f);
                dartSpawns[i].localRotation = Quaternion.identity;
            }
            tableRoot.gameObject.SetActive(true);
        }

        public void HideTable()
        {
            if (tableRoot != null) tableRoot.gameObject.SetActive(false);
        }

        public void HideAll()
        {
            if (boardRoot != null) boardRoot.gameObject.SetActive(false);
            if (lineRoot != null) lineRoot.gameObject.SetActive(false);
            HideTable();
        }

        private void BuildBoard()
        {
            boardRoot = new GameObject("Dartboard").transform;
            boardRoot.SetParent(transform, false);
            var visual = new GameObject("Visual").transform;
            visual.SetParent(boardRoot, false);
            var backing = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            backing.name = "Backing";
            backing.transform.SetParent(visual, false);
            backing.transform.localPosition = new Vector3(0f, 0f, -dimensions.BoardThickness * 0.5f);
            backing.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            backing.transform.localScale = new Vector3(dimensions.BoardRadius * 2f,
                dimensions.BoardThickness * 0.5f, dimensions.BoardRadius * 2f);
            Collider temporaryCollider = backing.GetComponent<Collider>();
            temporaryCollider.enabled = false;
            Destroy(temporaryCollider);
            backing.GetComponent<Renderer>().sharedMaterial = CreateMaterial(new Color(0.055f, 0.06f, 0.065f));
            var physics = new GameObject("Physics");
            physics.transform.SetParent(boardRoot, false);
            var boardCollider = physics.AddComponent<MeshCollider>();
            boardCollider.contactOffset = 0.001f;
            physics.AddComponent<DartboardFace>().dimensions = dimensions;
            // A separate flattened cylinder gives a static board collider matching the rim.
            var colliderMesh = Instantiate(backing.GetComponent<MeshFilter>().sharedMesh);
            Vector3[] points = colliderMesh.vertices;
            Matrix4x4 shape = Matrix4x4.TRS(backing.transform.localPosition,
                backing.transform.localRotation, backing.transform.localScale);
            for (int i = 0; i < points.Length; i++) points[i] = shape.MultiplyPoint3x4(points[i]);
            colliderMesh.vertices = points;
            colliderMesh.RecalculateBounds();
            ownedAssets.Add(colliderMesh);
            boardCollider.sharedMesh = colliderMesh;
            if (boardCasingVisual != null)
            {
                backing.GetComponent<Renderer>().enabled = false;
                InstantiateVisual(boardCasingVisual, visual);
            }

            var face = new GameObject("Sectors");
            face.transform.SetParent(visual, false);
            face.transform.localPosition = new Vector3(0f, 0f, 0.001f);
            var vertices = new List<Vector3>();
            var triangles = new List<int>[4];
            for (int i = 0; i < triangles.Length; i++) triangles[i] = new List<int>();
            for (int sector = 0; sector < 20; sector++)
            {
                float start = sector * 18f - 9f;
                int single = sector % 2;
                int narrow = sector % 2 == 0 ? 2 : 3;
                AddRing(vertices, triangles[single], dimensions.OuterBullRadius,
                    dimensions.TripleOuterRadius - dimensions.RingWidth, start, start + 18f, 6);
                AddRing(vertices, triangles[narrow], dimensions.TripleOuterRadius - dimensions.RingWidth,
                    dimensions.TripleOuterRadius, start, start + 18f, 6);
                AddRing(vertices, triangles[single], dimensions.TripleOuterRadius,
                    dimensions.DoubleOuterRadius - dimensions.RingWidth, start, start + 18f, 6);
                AddRing(vertices, triangles[narrow], dimensions.DoubleOuterRadius - dimensions.RingWidth,
                    dimensions.DoubleOuterRadius, start, start + 18f, 6);
                var number = new GameObject("Number " + DartboardDimensions.ClockwiseNumbers[sector]);
                number.transform.SetParent(visual, false);
                float angle = sector * 18f * Mathf.Deg2Rad;
                float radius = dimensions.BoardRadius * 0.88f;
                number.transform.localPosition = new Vector3(-Mathf.Sin(angle) * radius,
                    Mathf.Cos(angle) * radius, 0.003f);
                number.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                var text = number.AddComponent<TextMesh>();
                text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                number.GetComponent<MeshRenderer>().sharedMaterial = text.font.material;
                text.text = DartboardDimensions.ClockwiseNumbers[sector].ToString();
                text.anchor = TextAnchor.MiddleCenter;
                text.alignment = TextAlignment.Center;
                text.fontSize = 64;
                text.characterSize = 0.003f;
                text.color = Color.white;
            }
            AddRing(vertices, triangles[3], dimensions.InnerBullRadius, dimensions.OuterBullRadius, 0f, 360f, 64);
            AddRing(vertices, triangles[2], 0f, dimensions.InnerBullRadius, 0f, 360f, 64);
            var mesh = new Mesh { name = "Dartboard sectors" };
            mesh.SetVertices(vertices);
            mesh.subMeshCount = 4;
            for (int i = 0; i < triangles.Length; i++) mesh.SetTriangles(triangles[i], i);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            ownedAssets.Add(mesh);
            face.AddComponent<MeshFilter>().sharedMesh = mesh;
            face.AddComponent<MeshRenderer>().sharedMaterials = new[]
            {
                CreateMaterial(new Color(0.035f, 0.035f, 0.04f)),
                CreateMaterial(new Color(0.8f, 0.76f, 0.64f)),
                CreateMaterial(new Color(0.65f, 0.03f, 0.035f)),
                CreateMaterial(new Color(0.015f, 0.36f, 0.18f))
            };
        }

        private static void AddRing(List<Vector3> vertices, List<int> triangles,
            float inner, float outer, float startDegrees, float endDegrees, int segments)
        {
            for (int part = 0; part < segments; part++)
            {
                float a = Mathf.Lerp(startDegrees, endDegrees, part / (float)segments) * Mathf.Deg2Rad;
                float b = Mathf.Lerp(startDegrees, endDegrees, (part + 1f) / segments) * Mathf.Deg2Rad;
                int first = vertices.Count;
                // +Z faces the viewer, so visual clockwise moves toward local -X.
                vertices.Add(new Vector3(-Mathf.Sin(a) * inner, Mathf.Cos(a) * inner, 0f));
                vertices.Add(new Vector3(-Mathf.Sin(a) * outer, Mathf.Cos(a) * outer, 0f));
                vertices.Add(new Vector3(-Mathf.Sin(b) * outer, Mathf.Cos(b) * outer, 0f));
                vertices.Add(new Vector3(-Mathf.Sin(b) * inner, Mathf.Cos(b) * inner, 0f));
                triangles.Add(first); triangles.Add(first + 1); triangles.Add(first + 2);
                triangles.Add(first); triangles.Add(first + 2); triangles.Add(first + 3);
            }
        }

        private Material CreateMaterial(Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Unlit/Color");
            if (shader == null) throw new System.InvalidOperationException("Не найден Unlit shader.");
            var material = new Material(shader) { color = color };
            ownedAssets.Add(material);
            return material;
        }

        private static void InstantiateVisual(GameObject prefab, Transform parent)
        {
            GameObject visual = Instantiate(prefab, parent, false);
            foreach (Collider collider in visual.GetComponentsInChildren<Collider>(true))
                collider.enabled = false;
        }

        private static GameObject CreateCube(string label, Transform parent, Vector3 position,
            Vector3 scale, Material material, bool collider)
        {
            var obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            obj.name = label;
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = position;
            obj.transform.localScale = scale;
            obj.GetComponent<Renderer>().sharedMaterial = material;
            if (!collider)
            {
                Collider temporaryCollider = obj.GetComponent<Collider>();
                temporaryCollider.enabled = false;
                Destroy(temporaryCollider);
            }
            return obj;
        }

        private void OnDestroy()
        {
            foreach (Object asset in ownedAssets) if (asset != null) Destroy(asset);
        }
    }
}
