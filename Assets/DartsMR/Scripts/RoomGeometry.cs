using UnityEngine;

namespace DartsMR
{
    public struct WallPlacement
    {
        public Vector3 Center;
        public Quaternion Rotation;
        public float Width;
        public Vector3 Normal => Rotation * Vector3.forward;
    }

    public struct TablePlacement
    {
        public Vector3 Center;
        public Quaternion Rotation;
        public float Width;
        public float Depth;
    }

    public static class RoomGeometry
    {
        public static bool TryWall(Vector3 first, Vector3 second, Vector3 viewer,
            out WallPlacement wall, out string error)
        {
            wall = default;
            Vector3 edge = Vector3.ProjectOnPlane(second - first, Vector3.up);
            if (edge.magnitude < 0.5f)
            {
                error = "Между точками стены нужно хотя бы 0,5 м.";
                return false;
            }
            if (Mathf.Abs(second.y - first.y) > 0.3f)
            {
                error = "Отметьте края стены примерно на одной высоте.";
                return false;
            }
            Vector3 center = (first + second) * 0.5f;
            Vector3 normal = Vector3.Cross(edge.normalized, Vector3.up);
            if (Vector3.Dot(normal, viewer - center) < 0f) normal = -normal;
            if (Mathf.Abs(Vector3.Dot(normal, viewer - center)) < 0.15f)
            {
                error = "Встаньте перед выбранной стеной и повторите разметку.";
                return false;
            }
            wall = new WallPlacement
            {
                Center = center,
                Rotation = Quaternion.LookRotation(normal, Vector3.up),
                Width = edge.magnitude
            };
            error = string.Empty;
            return true;
        }

        public static bool TryTable(Vector3 first, Vector3 second, Vector3 back,
            out TablePlacement table, out string error)
        {
            table = default;
            Vector3 edge = second - first;
            float width = edge.magnitude;
            if (width < 0.3f)
            {
                error = "Ширина столика должна быть хотя бы 0,3 м.";
                return false;
            }
            Vector3 right = edge / width;
            Vector3 depthVector = Vector3.ProjectOnPlane(back - first, right);
            float depth = depthVector.magnitude;
            if (depth < 0.2f)
            {
                error = "Третья точка должна быть в глубине столика, хотя бы на 0,2 м от края.";
                return false;
            }
            Vector3 forward = depthVector / depth;
            Vector3 normal = Vector3.Cross(forward, right);
            if (normal.y < 0f)
            {
                right = -right;
                normal = -normal;
                first = second;
            }
            if (Vector3.Angle(normal, Vector3.up) > 8f)
            {
                error = "Плоскость наклонена. Отметьте три точки на горизонтальной столешнице.";
                return false;
            }
            table = new TablePlacement
            {
                Center = first + right * (width * 0.5f) + forward * (depth * 0.5f),
                Rotation = Quaternion.LookRotation(forward, normal),
                Width = width,
                Depth = depth
            };
            error = string.Empty;
            return true;
        }
    }
}
