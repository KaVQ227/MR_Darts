using System;
using System.Collections.Generic;
using UnityEngine;

namespace DartsMR
{
    public enum CalibrationStage
    {
        WallFirst, WallSecond, WallPreview,
        TableFirst, TableSecond, TableThird, TablePreview, Ready
    }

    public sealed class RoomCalibration : MonoBehaviour
    {
        [SerializeField] private Transform head;
        [SerializeField] private GreyboxRoom room;
        private bool virtualStandOnly;
        [SerializeField, Range(0.2f, 6f)] private float pointerDistance = 2f;
        [SerializeField] private float floorHeight;
        private float boardHeight = 1.73f;
        private float boardHorizontalOffset;
        private readonly List<Vector3> points = new List<Vector3>();
        private readonly List<Transform> markers = new List<Transform>();
        private WallPlacement wall;
        private TablePlacement table;
        private Transform pointer;
        private LineRenderer ray;
        private LineRenderer frame;
        private LineRenderer normalArrow;
        private Material markerMaterial;
        private string error = string.Empty;
        private bool hasPointer;

        public CalibrationStage Stage { get; private set; } = CalibrationStage.WallFirst;
        public bool PreviewValid => Stage == CalibrationStage.WallPreview || Stage == CalibrationStage.TablePreview;
        public bool IsReady => Stage == CalibrationStage.Ready;
        public float PointerDistance => pointerDistance;
        public Vector3 PointerPosition { get; private set; }
        public float FloorHeight => floorHeight;
        public event Action TableConfirmed;
        public event Action CalibrationReset;

        public string Status
        {
            get
            {
                if (!string.IsNullOrEmpty(error)) return error;
                switch (Stage)
                {
                    case CalibrationStage.WallFirst: return "Стена: отметьте левый край. Стик — дистанция, курок — точка.";
                    case CalibrationStage.WallSecond: return "Стена: отметьте правый край на той же высоте.";
                    case CalibrationStage.WallPreview: return "Проверьте мишень и направление стены. A/X — подтвердить, B/Y — назад.";
                    case CalibrationStage.TableFirst: return "Стол: курок — первая точка края. Без стола: A/X — виртуальная подставка здесь.";
                    case CalibrationStage.TableSecond: return "Столик: отметьте второй конец переднего края.";
                    case CalibrationStage.TableThird: return "Столик: отметьте точку в глубине столешницы.";
                    case CalibrationStage.TablePreview: return virtualStandOnly
                        ? "Проверьте высоту и положение виртуальной подставки. A/X — подтвердить, B/Y — назад."
                        : "Проверьте поверхность столика. A/X — подтвердить, B/Y — назад.";
                    default: return "Разметка готова. Зажмите grip у дротика, замахнитесь и отпустите.";
                }
            }
        }

        public void Configure(Transform headTransform, GreyboxRoom greyboxRoom)
        {
            head = headTransform;
            room = greyboxRoom;
            if (room.Dimensions != null) boardHeight = room.Dimensions.CenterHeight;
        }

        private void Awake()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Unlit/Color");
            markerMaterial = new Material(shader) { color = new Color(0.1f, 0.9f, 1f) };
            pointer = CreateMarker("Manual point", Vector3.zero);
            ray = CreateLine("Pointer ray", 0.003f);
            frame = CreateLine("Calibration frame", 0.008f);
            normalArrow = CreateLine("Wall normal", 0.008f);
            UpdateVisibility();
        }

        public void TickPointer(Vector3 origin, Quaternion rotation, float distanceDelta)
        {
            if (!isActiveAndEnabled || IsReady) return;
            pointerDistance = Mathf.Clamp(pointerDistance + distanceDelta, 0.2f, 6f);
            PointerPosition = origin + rotation * Vector3.forward * pointerDistance;
            hasPointer = true;
            pointer.position = PointerPosition;
            ray.positionCount = 2;
            ray.SetPosition(0, origin);
            ray.SetPosition(1, PointerPosition);
        }

        public void SetPointerVisible(bool visible)
        {
            if (pointer != null) pointer.gameObject.SetActive(visible && !IsReady);
            if (ray != null) ray.enabled = visible && !IsReady;
            if (!visible) hasPointer = false;
        }

        public void PlacePoint()
        {
            if (!hasPointer || PreviewValid || IsReady) return;
            if (head == null || room == null)
            {
                error = "Не настроены ссылки калибровки.";
                return;
            }
            error = string.Empty;
            points.Add(PointerPosition);
            switch (Stage)
            {
                case CalibrationStage.WallFirst:
                    Stage = CalibrationStage.WallSecond;
                    break;
                case CalibrationStage.WallSecond:
                    if (RoomGeometry.TryWall(points[0], points[1], head.position, out wall, out error))
                    {
                        if (wall.Width < room.Dimensions.BoardRadius * 2f)
                        {
                            error = "Мишень шире выбранного участка стены.";
                            points.RemoveAt(points.Count - 1);
                            break;
                        }
                        Stage = CalibrationStage.WallPreview;
                        RefreshBoard();
                    }
                    else points.RemoveAt(points.Count - 1);
                    break;
                case CalibrationStage.TableFirst:
                    Stage = CalibrationStage.TableSecond;
                    break;
                case CalibrationStage.TableSecond:
                    if (Vector3.Distance(points[0], points[1]) < 0.3f)
                    {
                        error = "Расстояние между концами переднего края должно быть хотя бы 0,3 м.";
                        points.RemoveAt(points.Count - 1);
                    }
                    else Stage = CalibrationStage.TableThird;
                    break;
                case CalibrationStage.TableThird:
                    if (RoomGeometry.TryTable(points[0], points[1], points[2], out table, out error))
                    {
                        Stage = CalibrationStage.TablePreview;
                        room.ApplyTable(table);
                    }
                    else points.RemoveAt(points.Count - 1);
                    break;
            }
            RefreshMarkers();
            RefreshFrame();
        }

        public void PlaceVirtualStand(Vector3 center, Quaternion orientation,
            float width = 0.6f, float depth = 0.4f)
        {
            if (room == null) throw new InvalidOperationException("Не настроена ссылка подставки.");
            virtualStandOnly = true;
            Vector3 forward = Vector3.ProjectOnPlane(orientation * Vector3.forward, Vector3.up);
            if (forward.sqrMagnitude < 0.001f) forward = Vector3.forward;
            table = new TablePlacement
            {
                Center = center,
                Rotation = Quaternion.LookRotation(forward.normalized, Vector3.up),
                Width = Mathf.Clamp(width, 0.3f, 3f),
                Depth = Mathf.Clamp(depth, 0.2f, 2f)
            };
            points.Clear();
            error = string.Empty;
            Stage = CalibrationStage.TablePreview;
            room.ApplyTable(table);
            RefreshMarkers();
            RefreshFrame();
            UpdateVisibility();
        }

        public void Confirm()
        {
            if (Stage == CalibrationStage.WallPreview)
            {
                points.Clear();
                virtualStandOnly = false;
                Stage = CalibrationStage.TableFirst;
            }
            else if (Stage == CalibrationStage.TablePreview)
            {
                Stage = CalibrationStage.Ready;
                TableConfirmed?.Invoke();
            }
            error = string.Empty;
            RefreshMarkers();
            RefreshFrame();
            UpdateVisibility();
        }

        public void Undo()
        {
            error = string.Empty;
            switch (Stage)
            {
                case CalibrationStage.WallPreview:
                    Stage = CalibrationStage.WallSecond;
                    points.RemoveAt(points.Count - 1);
                    room.HideAll();
                    break;
                case CalibrationStage.WallSecond:
                    Stage = CalibrationStage.WallFirst;
                    points.Clear();
                    break;
                case CalibrationStage.TablePreview:
                    Stage = virtualStandOnly ? CalibrationStage.TableFirst : CalibrationStage.TableThird;
                    if (virtualStandOnly) points.Clear();
                    else if (points.Count > 0) points.RemoveAt(points.Count - 1);
                    virtualStandOnly = false;
                    room.HideTable();
                    break;
                case CalibrationStage.TableThird:
                    Stage = CalibrationStage.TableSecond;
                    points.RemoveAt(points.Count - 1);
                    break;
                case CalibrationStage.TableSecond:
                    Stage = CalibrationStage.TableFirst;
                    points.Clear();
                    break;
                case CalibrationStage.TableFirst:
                    ResetCalibration();
                    return;
            }
            RefreshMarkers();
            RefreshFrame();
        }

        public void ResetCalibration()
        {
            points.Clear();
            error = string.Empty;
            boardHorizontalOffset = 0f;
            virtualStandOnly = false;
            Stage = CalibrationStage.WallFirst;
            room.HideAll();
            CalibrationReset?.Invoke();
            RefreshMarkers();
            RefreshFrame();
            UpdateVisibility();
        }

        public void AdjustPlacement(Vector3 translation, float yawDegrees)
        {
            if (Stage == CalibrationStage.WallPreview)
            {
                wall.Center += Vector3.ProjectOnPlane(translation, Vector3.up);
                boardHeight = Mathf.Clamp(boardHeight + translation.y, room.Dimensions.BoardRadius + 0.05f, 2.8f);
                wall.Rotation = Quaternion.AngleAxis(yawDegrees, Vector3.up) * wall.Rotation;
                RefreshBoard();
            }
            else if (Stage == CalibrationStage.TablePreview || IsReady)
            {
                table.Center += translation;
                table.Rotation = Quaternion.AngleAxis(yawDegrees, Vector3.up) * table.Rotation;
                room.ApplyTable(table);
                if (IsReady) TableConfirmed?.Invoke();
            }
            RefreshFrame();
        }

        public void AdjustBoard(float horizontalDelta, float heightDelta)
        {
            float maxHorizontal = Mathf.Max(0f, wall.Width * 0.5f - room.Dimensions.BoardRadius);
            boardHorizontalOffset = Mathf.Clamp(boardHorizontalOffset + horizontalDelta, -maxHorizontal, maxHorizontal);
            boardHeight = Mathf.Clamp(boardHeight + heightDelta, room.Dimensions.BoardRadius + 0.05f, 2.8f);
            if (Stage == CalibrationStage.WallPreview || (int)Stage >= (int)CalibrationStage.TableFirst) RefreshBoard();
        }

        public void AdjustTableSize(float widthDelta, float depthDelta)
        {
            if (Stage != CalibrationStage.TablePreview && !IsReady) return;
            table.Width = Mathf.Clamp(table.Width + widthDelta, 0.3f, 3f);
            table.Depth = Mathf.Clamp(table.Depth + depthDelta, 0.2f, 2f);
            room.ApplyTable(table);
            if (IsReady) TableConfirmed?.Invoke();
            RefreshFrame();
        }

        public void SetFloorHeight(float worldY)
        {
            floorHeight = worldY;
            if (Stage == CalibrationStage.WallPreview || (int)Stage >= (int)CalibrationStage.TableFirst) RefreshBoard();
        }

        private void RefreshBoard()
        {
            WallPlacement adjusted = wall;
            adjusted.Center += wall.Rotation * Vector3.right * boardHorizontalOffset;
            room.ApplyBoard(adjusted, floorHeight, boardHeight);
        }

        private void RefreshMarkers()
        {
            foreach (Transform marker in markers) if (marker != null) Destroy(marker.gameObject);
            markers.Clear();
            if (IsReady) return;
            foreach (Vector3 position in points) markers.Add(CreateMarker("Confirmed point", position));
        }

        private void RefreshFrame()
        {
            if (frame == null) return;
            frame.positionCount = 0;
            normalArrow.positionCount = 0;
            if (Stage == CalibrationStage.WallPreview)
            {
                Vector3 right = wall.Rotation * Vector3.right * (wall.Width * 0.5f);
                Vector3 low = new Vector3(wall.Center.x, floorHeight + 0.1f, wall.Center.z);
                Vector3 high = low + Vector3.up * 2.2f;
                frame.positionCount = 5;
                frame.SetPositions(new[] { low - right, low + right, high + right, high - right, low - right });
                Vector3 arrowTip = wall.Center + wall.Normal * 0.4f;
                Vector3 arrowBase = arrowTip - wall.Normal * 0.075f;
                Vector3 arrowWing = wall.Rotation * Vector3.right * 0.045f;
                normalArrow.positionCount = 5;
                normalArrow.SetPositions(new[] { wall.Center, arrowTip, arrowBase + arrowWing,
                    arrowTip, arrowBase - arrowWing });
            }
            if (Stage == CalibrationStage.TablePreview)
            {
                Vector3 x = table.Rotation * Vector3.right * table.Width * 0.5f;
                Vector3 z = table.Rotation * Vector3.forward * table.Depth * 0.5f;
                frame.positionCount = 5;
                frame.SetPositions(new[] { table.Center-x-z, table.Center+x-z, table.Center+x+z,
                    table.Center-x+z, table.Center-x-z });
            }
        }

        private Transform CreateMarker(string label, Vector3 position)
        {
            var marker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            marker.name = label;
            marker.transform.SetParent(transform, false);
            marker.transform.position = position;
            marker.transform.localScale = Vector3.one * 0.025f;
            marker.GetComponent<Renderer>().sharedMaterial = markerMaterial;
            Destroy(marker.GetComponent<Collider>());
            return marker.transform;
        }

        private LineRenderer CreateLine(string label, float width)
        {
            var obj = new GameObject(label);
            obj.transform.SetParent(transform, false);
            var line = obj.AddComponent<LineRenderer>();
            line.sharedMaterial = markerMaterial;
            line.widthMultiplier = width;
            line.positionCount = 0;
            line.useWorldSpace = true;
            return line;
        }

        private void UpdateVisibility()
        {
            if (pointer != null) pointer.gameObject.SetActive(!IsReady);
            if (ray != null) ray.enabled = !IsReady;
        }

        private void OnDestroy()
        {
            if (markerMaterial != null) Destroy(markerMaterial);
        }
    }
}
