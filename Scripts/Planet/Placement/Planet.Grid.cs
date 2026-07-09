using Godot;
using System;
using System.Collections.Generic;

public partial class Planet
{
    private Vector3[] _placementTileCenters = Array.Empty<Vector3>();
    private Vector3[] _placementTileNormals = Array.Empty<Vector3>();
    private int[][] _placementTileNeighbors = Array.Empty<int[]>();

    public bool HasPlacementGrid => _placementTileNeighbors.Length > 0;

    protected override void BuildSpatialIndex(NativeHexasphere hexasphere)
    {
        base.BuildSpatialIndex(hexasphere);
        BuildPlacementGridData(hexasphere);
    }

    public Vector3 GetPlacementTileCenter(int tileIndex)
    {
        return IsValidPlacementTile(tileIndex) ? _placementTileCenters[tileIndex] : Vector3.Zero;
    }

    public Vector3 GetPlacementTileNormal(int tileIndex)
    {
        return IsValidPlacementTile(tileIndex) ? _placementTileNormals[tileIndex] : Vector3.Up;
    }

    public int[] GetPlacementTileNeighbors(int tileIndex)
    {
        return IsValidPlacementTile(tileIndex) ? _placementTileNeighbors[tileIndex] : Array.Empty<int>();
    }

    public bool IsValidPlacementTile(int tileIndex)
    {
        return tileIndex >= 0 && tileIndex < _placementTileCenters.Length;
    }

    private void BuildPlacementGridData(NativeHexasphere hexasphere)
    {
        int count = hexasphere.GetTileCount();
        _placementTileCenters = new Vector3[count];
        _placementTileNormals = new Vector3[count];

        for (int i = 0; i < count; i++)
        {
            Vector3 center = hexasphere.GetTileCenter(i);
            _placementTileCenters[i] = center;
            _placementTileNormals[i] = center.Normalized();
        }

        _placementTileNeighbors = BuildNeighborGraph(hexasphere, count);
    }

    private static int[][] BuildNeighborGraph(NativeHexasphere hexasphere, int tileCount)
    {
        var edgeOwners = new Dictionary<string, List<int>>();

        for (int tile = 0; tile < tileCount; tile++)
        {
            Vector3[] points = hexasphere.GetTilePoints(tile);
            if (points == null || points.Length < 2)
                continue;

            for (int i = 0; i < points.Length; i++)
            {
                Vector3 a = points[i];
                Vector3 b = points[(i + 1) % points.Length];
                string edgeKey = MakeEdgeKey(a, b);

                if (!edgeOwners.TryGetValue(edgeKey, out var owners))
                {
                    owners = new List<int>(2);
                    edgeOwners[edgeKey] = owners;
                }

                owners.Add(tile);
            }
        }

        var neighborSets = new HashSet<int>[tileCount];
        for (int i = 0; i < tileCount; i++)
            neighborSets[i] = new HashSet<int>();

        foreach (var owners in edgeOwners.Values)
        {
            if (owners.Count < 2)
                continue;

            for (int i = 0; i < owners.Count; i++)
            {
                for (int j = i + 1; j < owners.Count; j++)
                {
                    int a = owners[i];
                    int b = owners[j];

                    if (a == b)
                        continue;

                    neighborSets[a].Add(b);
                    neighborSets[b].Add(a);
                }
            }
        }

        var neighbors = new int[tileCount][];
        for (int i = 0; i < tileCount; i++)
        {
            neighbors[i] = new int[neighborSets[i].Count];
            neighborSets[i].CopyTo(neighbors[i]);
        }

        return neighbors;
    }

    private static string MakeEdgeKey(Vector3 a, Vector3 b)
    {
        string keyA = MakePointKey(a);
        string keyB = MakePointKey(b);
        return string.CompareOrdinal(keyA, keyB) <= 0 ? $"{keyA}|{keyB}" : $"{keyB}|{keyA}";
    }

    private static string MakePointKey(Vector3 point)
    {
        const float quantize = 10000.0f;
        int x = Mathf.RoundToInt(point.X * quantize);
        int y = Mathf.RoundToInt(point.Y * quantize);
        int z = Mathf.RoundToInt(point.Z * quantize);
        return $"{x}:{y}:{z}";
    }
}
