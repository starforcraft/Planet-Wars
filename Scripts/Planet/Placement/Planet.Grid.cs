using Godot;
using System;

public partial class Planet
{
    public bool HasPlacementGrid => IsReady && TileCount > 0;

    public bool IsValidPlacementTile(int tileIndex)
    {
        return HasPlacementGrid && tileIndex >= 0 && tileIndex < TileCount;
    }

    public Vector3 GetPlacementTileCenter(int tileIndex)
    {
        if (!IsValidPlacementTile(tileIndex))
            return Vector3.Zero;

        Vector3 center = CalculateRenderedTileCentroid(GetTilePoints(tileIndex));
        return center == Vector3.Zero ? GetTileCenter(tileIndex) : center;
    }

    public Vector3 GetPlacementTileNormal(int tileIndex)
    {
        return IsValidPlacementTile(tileIndex) ? GetPlacementTileCenter(tileIndex).Normalized() : Vector3.Up;
    }

    public Vector3[] GetPlacementTilePoints(int tileIndex)
    {
        return IsValidPlacementTile(tileIndex) ? GetTilePoints(tileIndex) : Array.Empty<Vector3>();
    }

    public int[] GetPlacementTileNeighbors(int tileIndex) => GetTileNeighbors(tileIndex);

    // The building must snap to the center of the rendered hex/pentagon, not the mouse hit
    // and not the generator's logical center. The generated mesh renders each tile as a
    // triangle fan from points[0], so this computes the same fan's area-weighted centroid.
    private static Vector3 CalculateRenderedTileCentroid(Vector3[] points)
    {
        if (points == null || points.Length == 0)
            return Vector3.Zero;

        if (points.Length < 3)
        {
            Vector3 average = Vector3.Zero;
            foreach (Vector3 point in points)
                average += point;
            return average / points.Length;
        }

        Vector3 weightedCentroid = Vector3.Zero;
        float totalArea = 0f;
        Vector3 fanOrigin = points[0];

        for (int i = 1; i < points.Length - 1; i++)
        {
            Vector3 a = fanOrigin;
            Vector3 b = points[i];
            Vector3 c = points[i + 1];

            float area = (b - a).Cross(c - a).Length() * 0.5f;
            if (area <= 0.000001f)
                continue;

            weightedCentroid += ((a + b + c) / 3f) * area;
            totalArea += area;
        }

        if (totalArea > 0.000001f)
            return weightedCentroid / totalArea;

        Vector3 fallbackAverage = Vector3.Zero;
        foreach (Vector3 point in points)
            fallbackAverage += point;
        return fallbackAverage / points.Length;
    }
}
