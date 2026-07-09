using Godot;
using System;

[GlobalClass]
public partial class PlanetPlacementController : Node
{
    [Export] public NodePath PlanetPath { get; set; }
    [Export] public NodePath BuildingParentPath { get; set; }
    [Export] public BuildingDefinition ActiveBuilding { get; set; }
    [Export] public bool PlaceOnClick { get; set; } = true;
    [Export] public bool LogFailedPlacement { get; set; } = true;

    private Planet _planet;
    private Node _buildingParent;
    private PlanetPlacementGrid _grid;

    public override void _Ready()
    {
        _planet = HasNodePath(PlanetPath) ? GetNodeOrNull<Planet>(PlanetPath) : GetParent() as Planet;

        if (_planet == null)
        {
            GD.PushWarning($"{nameof(PlanetPlacementController)} needs a PlanetPath or must be a child of Planet.");
            return;
        }

        _buildingParent = HasNodePath(BuildingParentPath)
            ? GetNodeOrNull<Node>(BuildingParentPath)
            : _planet.GetParent() ?? _planet;

        _planet.TileClicked += OnTileClicked;
    }

    public override void _ExitTree()
    {
        if (_planet != null)
            _planet.TileClicked -= OnTileClicked;
    }

    public int[] GetFootprintForTile(int tileIndex, BuildingDefinition definition = null)
    {
        definition ??= ActiveBuilding;

        if (!EnsureGridReady() || definition == null)
            return Array.Empty<int>();

        return _grid.GetFootprint(tileIndex, definition.FootprintRadius);
    }

    public bool TryPlace(int anchorTile, BuildingDefinition definition, out PlacedBuilding placedBuilding)
    {
        placedBuilding = null;
        definition ??= ActiveBuilding;

        if (!EnsureGridReady())
            return false;

        if (!_grid.CanPlace(anchorTile, definition, out int[] footprint, out string reason))
        {
            if (LogFailedPlacement)
                GD.Print($"Placement blocked on tile {anchorTile}: {reason}");

            return false;
        }

        Node3D instance = CreateBuildingInstance(definition);
        Transform3D localTransform = CreatePlanetSurfaceTransform(anchorTile, definition);
        Node parent = _buildingParent ?? _planet.GetParent() ?? _planet;

        parent.AddChild(instance);

        if (ReferenceEquals(parent, _planet))
            instance.Transform = localTransform;
        else
            instance.GlobalTransform = _planet.GlobalTransform * localTransform;

        placedBuilding = new PlacedBuilding(definition, instance, anchorTile, footprint);

        if (!_grid.Occupy(placedBuilding))
        {
            instance.QueueFree();
            placedBuilding = null;
            return false;
        }

        return true;
    }

    public bool TryPlace(int anchorTile)
    {
        return TryPlace(anchorTile, ActiveBuilding, out _);
    }

    public bool RemoveBuildingAtTile(int tileIndex)
    {
        if (!EnsureGridReady())
            return false;

        PlacedBuilding building = _grid.GetBuildingAt(tileIndex);
        if (building == null)
            return false;

        bool freed = _grid.Free(building);
        if (freed && GodotObject.IsInstanceValid(building.Instance))
            building.Instance.QueueFree();

        return freed;
    }

    private static bool HasNodePath(NodePath path)
    {
        return path != null && !string.IsNullOrEmpty(path.ToString());
    }

    private void OnTileClicked(int tileIndex, Vector3 worldPosition)
    {
        if (!PlaceOnClick)
            return;

        // worldPosition is intentionally ignored for final placement. It is the exact mouse
        // hit point inside the tile, so using it makes the building appear off-center.
        TryPlace(tileIndex, ActiveBuilding, out _);
    }

    private bool EnsureGridReady()
    {
        if (_planet == null || !_planet.IsReady || !_planet.HasPlacementGrid)
            return false;

        _grid ??= new PlanetPlacementGrid(_planet.TileCount, _planet.GetPlacementTileNeighbors);
        return true;
    }

    private Node3D CreateBuildingInstance(BuildingDefinition definition)
    {
        if (definition.Scene != null)
            return definition.Scene.Instantiate<Node3D>();

        var debugMesh = new MeshInstance3D();
        var box = new BoxMesh { Size = new Vector3(0.75f, 0.75f, 0.75f) };
        debugMesh.Mesh = box;
        debugMesh.Name = definition.Id;
        return debugMesh;
    }

    private Transform3D CreatePlanetSurfaceTransform(int anchorTile, BuildingDefinition definition)
    {
        Vector3 center = _planet.GetPlacementTileCenter(anchorTile);
        Vector3 normal = _planet.GetPlacementTileNormal(anchorTile).Normalized();
        Vector3 localPosition = center + normal * definition.SurfaceOffset;

        Basis basis = CreateSurfaceBasis(
            normal,
            Mathf.DegToRad(definition.YawDegrees),
            Mathf.Max(0.001f, definition.ModelScale));

        return new Transform3D(basis, localPosition);
    }

    private static Basis CreateSurfaceBasis(Vector3 surfaceNormal, float yawRadians, float scale)
    {
        Vector3 up = surfaceNormal.Normalized();
        Vector3 referenceForward = Mathf.Abs(up.Dot(Vector3.Forward)) > 0.98f ? Vector3.Right : Vector3.Forward;
        Vector3 right = referenceForward.Cross(up).Normalized();
        Vector3 forward = up.Cross(right).Normalized();

        // Basis columns are local X, Y, Z. This keeps model local +Y aligned to the planet normal.
        var basis = new Basis(right, up, -forward).Rotated(up, yawRadians).Orthonormalized();
        return basis.Scaled(new Vector3(scale, scale, scale));
    }
}
