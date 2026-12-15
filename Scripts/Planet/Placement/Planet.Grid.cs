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

    private int[] _beltTiles;

    // The generator already cached the normalized tile centers. Avoid thousands
    // of native calls each time the player moves the trench preview.
    internal ReadOnlySpan<int> GetBeltFootprint(Basis orientation)
    {
        Vector3 axis = orientation.Z.Normalized();
        Vector3 hub = orientation.Y.Normalized();
        // Include tiles whose edges reach into the armor, even at the poles.
        float margin = 2.5f / Mathf.Sqrt(TileCount);
        float belt = Mathf.Sin(EclipseLaser.HalfWidth + margin);
        float cap = Mathf.Cos(EclipseLaser.HubRadius + margin);
        // Reuse scratch space while hovering. Only a committed building needs
        // to retain its own copy of the full route.
        if (_beltTiles == null || _beltTiles.Length < _tileDirs.Length)
            _beltTiles = new int[_tileDirs.Length];
        int count = 0;
        for (int i = 0; i < _tileDirs.Length; i++)
        {
            Vector3 direction = _tileDirs[i];
            if (Mathf.Abs(direction.Dot(axis)) <= belt || direction.Dot(hub) >= cap)
                _beltTiles[count++] = i;
        }
        return _beltTiles.AsSpan(0, count);
    }

    internal void SetBeltExcavation(Basis? orientation)
    {
        // Deform the terrain and its grid together, keeping the logical tiles
        // intact for picking and restoring the original surface on removal.
        var axis = Vector4.Zero;
        var hub = Vector4.Zero;
        if (orientation is Basis basis)
        {
            Vector3 z = basis.Z.Normalized();
            Vector3 y = basis.Y.Normalized();
            axis = new Vector4(z.X, z.Y, z.Z, Mathf.Sin(EclipseLaser.HalfWidth - 0.006f));
            hub = new Vector4(y.X, y.Y, y.Z, Mathf.Cos(EclipseLaser.HubRadius - 0.009f));
        }

        foreach (Node child in VisualController.GetChildren())
        {
            if (child is not MeshInstance3D { MaterialOverride: ShaderMaterial material }) continue;
            material.SetShaderParameter("trench_plane", axis);
            material.SetShaderParameter("trench_hub", hub);
        }
    }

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
