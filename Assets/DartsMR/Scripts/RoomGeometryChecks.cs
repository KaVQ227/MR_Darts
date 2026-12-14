using System;
using UnityEngine;

namespace DartsMR
{
    // Executable geometry checks for MCP. No scene or XR hardware is required.
    public static class RoomGeometryChecks
    {
        public static string Run()
        {
            WallPlacement wall;
            TablePlacement table;
            string error;
            Require(RoomGeometry.TryWall(new Vector3(-1f, 1f, 2f), new Vector3(1f, 1f, 2f),
                Vector3.zero, out wall, out error), "Valid wall rejected");
            Require(Vector3.Dot(wall.Normal, Vector3.back) > 0.999f, "Wall normal does not face viewer");
            Require(Mathf.Abs(wall.Width - 2f) < 0.0001f, "Wall width incorrect");
            Require(RoomGeometry.TryWall(new Vector3(1f, 1f, 2f), new Vector3(-1f, 1f, 2f),
                Vector3.zero, out wall, out error), "Reversed wall edge rejected");
            Require(Vector3.Dot(wall.Normal, Vector3.back) > 0.999f, "Reversed wall faces away");
            Require(!RoomGeometry.TryWall(Vector3.zero, Vector3.up, Vector3.back,
                out wall, out error), "Vertical edge accepted");
            Require(!RoomGeometry.TryWall(Vector3.zero, Vector3.right * 0.1f, Vector3.back,
                out wall, out error), "Narrow wall accepted");
            Require(!RoomGeometry.TryWall(Vector3.zero, Vector3.right, Vector3.right * 2f,
                out wall, out error), "Viewer on wall plane accepted");
            Vector3 left = new Vector3(-0.5f, 0.8f, 0f);
            Vector3 right = new Vector3(0.5f, 0.8f, 0f);
            Vector3 back = new Vector3(0.1f, 0.8f, 0.6f);
            Require(RoomGeometry.TryTable(left, right, back, out table, out error), "Valid table rejected");
            Require(Vector3.Distance(table.Center, new Vector3(0f, 0.8f, 0.3f)) < 0.0001f,
                "Table center uses third-point lateral offset");
            Require(Mathf.Abs(table.Width - 1f) < 0.0001f && Mathf.Abs(table.Depth - 0.6f) < 0.0001f,
                "Table dimensions incorrect");
            Require(RoomGeometry.TryTable(right, left, back, out table, out error), "Reversed table edge rejected");
            Require(Vector3.Distance(table.Center, new Vector3(0f, 0.8f, 0.3f)) < 0.0001f,
                "Reversed table center incorrect");
            Require(Vector3.Dot(table.Rotation * Vector3.up, Vector3.up) > 0.999f,
                "Table top normal points down");
            Require(!RoomGeometry.TryTable(left, right, (left + right) * 0.5f, out table, out error),
                "Collinear table points accepted");
            Require(!RoomGeometry.TryTable(left, right, back + Vector3.up * 0.5f, out table, out error),
                "Steep table accepted");
            return "Room geometry checks passed (wall orientation, reversed points, widths, table center, degeneracy and tilt).";
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
