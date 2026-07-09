using System;
using System.Collections.Generic;

public sealed class PlanetPlacementGrid
{
    private readonly int _tileCount;
    private readonly Func<int, int[]> _getNeighbors;
    private readonly Dictionary<int, PlacedBuilding> _occupiedByTile = new();

    public PlanetPlacementGrid(int tileCount, Func<int, int[]> getNeighbors)
    {
        _tileCount = tileCount;
        _getNeighbors = getNeighbors;
    }

    public bool IsOccupied(int tileIndex)
    {
        return _occupiedByTile.ContainsKey(tileIndex);
    }

    public PlacedBuilding GetBuildingAt(int tileIndex)
    {
        return _occupiedByTile.TryGetValue(tileIndex, out var building) ? building : null;
    }

    public int[] GetFootprint(int anchorTile, int radius)
    {
        if (anchorTile < 0 || anchorTile >= _tileCount)
            return Array.Empty<int>();

        radius = Math.Max(0, radius);

        var visited = new HashSet<int> { anchorTile };
        var ordered = new List<int> { anchorTile };
        var queue = new Queue<(int Tile, int Distance)>();
        queue.Enqueue((anchorTile, 0));

        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            if (current.Distance >= radius)
                continue;

            var neighbors = _getNeighbors(current.Tile);
            if (neighbors == null)
                continue;

            foreach (int next in neighbors)
            {
                if (next < 0 || next >= _tileCount || !visited.Add(next))
                    continue;

                ordered.Add(next);
                queue.Enqueue((next, current.Distance + 1));
            }
        }

        return ordered.ToArray();
    }

    public bool CanPlace(
        int anchorTile,
        BuildingDefinition definition,
        out int[] footprint,
        out string reason)
    {
        footprint = Array.Empty<int>();
        reason = string.Empty;

        if (definition == null)
        {
            reason = "No active building definition is assigned.";
            return false;
        }

        footprint = GetFootprint(anchorTile, definition.FootprintRadius);
        if (footprint.Length == 0)
        {
            reason = "The selected tile is outside the placement grid.";
            return false;
        }

        foreach (int tile in footprint)
        {
            if (_occupiedByTile.TryGetValue(tile, out var existing))
            {
                reason = $"Tile {tile} is already occupied by '{existing.Definition?.Id ?? "building"}'.";
                return false;
            }
        }

        return true;
    }

    public bool Occupy(PlacedBuilding building)
    {
        if (building == null || building.OccupiedTiles == null)
            return false;

        foreach (int tile in building.OccupiedTiles)
        {
            if (_occupiedByTile.ContainsKey(tile))
                return false;
        }

        foreach (int tile in building.OccupiedTiles)
            _occupiedByTile[tile] = building;

        return true;
    }

    public bool Free(PlacedBuilding building)
    {
        if (building == null || building.OccupiedTiles == null)
            return false;

        bool removedAny = false;
        foreach (int tile in building.OccupiedTiles)
        {
            if (_occupiedByTile.TryGetValue(tile, out var stored) && ReferenceEquals(stored, building))
            {
                _occupiedByTile.Remove(tile);
                removedAny = true;
            }
        }

        return removedAny;
    }
}
