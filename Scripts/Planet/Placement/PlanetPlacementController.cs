using Godot;
using System;
using System.Collections.Generic;

[GlobalClass]
public partial class PlanetPlacementController : Node
{
    [Export] public NodePath PlanetPath { get; set; }
    [Export] public NodePath BuildingParentPath { get; set; }
    [Export] public BuildingDefinition ActiveBuilding { get; set; }
    [Export] public bool PlaceOnClick { get; set; } = true;
    [Export] public bool LogFailedPlacement { get; set; } = true;

    [ExportGroup("Footprint Hover Preview")]
    [Export] public bool ShowFootprintHover { get; set; } = true;
    [Export] public bool DisableBuiltInSingleTileHoverVisual { get; set; } = true;
    [Export] public Color AvailableFootprintColor { get; set; } = new Color(0.15f, 1.0f, 0.25f, 1.0f);
    [Export] public Color BlockedFootprintColor { get; set; } = new Color(1.0f, 0.15f, 0.1f, 1.0f);
    [Export] public float FootprintBorderLift { get; set; } = 0.05f;

    private Planet _planet;
    private Node _buildingParent;
    private PlanetPlacementGrid _grid;
    private MeshInstance3D _footprintPreview;
    private StandardMaterial3D _footprintPreviewMaterial;

    public override void _Ready()
    {
        _planet = HasNodePath(PlanetPath) ? GetNodeOrNull<Planet>(PlanetPath) : GetParent() as Planet;

        if (_planet == null)
        {
            GD.PushWarning($"{nameof(PlanetPlacementController)} needs a PlanetPath or must be a child of Planet.");
            return;
        }

        if (DisableBuiltInSingleTileHoverVisual)
            _planet.IsHoverVisualEnabled = false;

        _buildingParent = HasNodePath(BuildingParentPath)
            ? GetNodeOrNull<Node>(BuildingParentPath)
            : _planet.GetParent() ?? _planet;

        _planet.TileClicked += OnTileClicked;
        _planet.TileHovered += OnTileHovered;
        _planet.TileDeselected += OnTileDeselected;
    }

    public override void _ExitTree()
    {
        if (_planet != null)
        {
            _planet.TileClicked -= OnTileClicked;
            _planet.TileHovered -= OnTileHovered;
            _planet.TileDeselected -= OnTileDeselected;
        }

        ClearFootprintPreview();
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

            RefreshFootprintPreview(anchorTile);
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
            RefreshFootprintPreview(anchorTile);
            return false;
        }

        RefreshFootprintPreview(anchorTile);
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

        RefreshFootprintPreview(tileIndex);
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

    private void OnTileHovered(int tileIndex)
    {
        RefreshFootprintPreview(tileIndex);
    }

    private void OnTileDeselected()
    {
        // TileDeselected is emitted when the click ray misses the planet. The hover ray also
        // sends TileHovered(-1), but this keeps the preview cleared for both input paths.
        ClearFootprintPreview();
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

    private void RefreshFootprintPreview(int anchorTile)
    {
        if (!ShowFootprintHover || ActiveBuilding == null || !EnsureGridReady() || !_planet.IsValidPlacementTile(anchorTile))
        {
            ClearFootprintPreview();
            return;
        }

        bool canPlace = _grid.CanPlace(anchorTile, ActiveBuilding, out int[] footprint, out _);
        if (footprint.Length == 0)
        {
            ClearFootprintPreview();
            return;
        }

        ShowFootprintPreview(footprint, canPlace ? AvailableFootprintColor : BlockedFootprintColor);
    }

    private void ShowFootprintPreview(int[] footprint, Color color)
    {
        EnsureFootprintPreview();

        if (_footprintPreview == null)
            return;

        SyncFootprintPreviewTransform();

        var vertices = new List<Vector3>();
        var emittedEdges = new HashSet<string>();

        foreach (int tile in footprint)
        {
            Vector3[] points = _planet.GetPlacementTilePoints(tile);
            if (points == null || points.Length < 2)
                continue;

            for (int i = 0; i < points.Length; i++)
            {
                Vector3 a = LiftBorderPoint(points[i]);
                Vector3 b = LiftBorderPoint(points[(i + 1) % points.Length]);
                string edgeKey = MakePreviewEdgeKey(a, b);

                // Shared footprint edges should still appear once, but not be emitted twice.
                if (!emittedEdges.Add(edgeKey))
                    continue;

                vertices.Add(a);
                vertices.Add(b);
            }
        }

        if (vertices.Count == 0)
        {
            ClearFootprintPreview();
            return;
        }

        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices.ToArray();

        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Lines, arrays);

        _footprintPreview.Mesh = mesh;
        _footprintPreview.Visible = true;
        _footprintPreviewMaterial.AlbedoColor = color;
    }

    private void EnsureFootprintPreview()
    {
        if (_footprintPreview != null && GodotObject.IsInstanceValid(_footprintPreview))
            return;

        _footprintPreviewMaterial = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            AlbedoColor = AvailableFootprintColor
        };

        _footprintPreview = new MeshInstance3D
        {
            Name = "PlacementFootprintPreview",
            Visible = false,
            MaterialOverride = _footprintPreviewMaterial
        };

        Node parent = _buildingParent ?? _planet.GetParent() ?? _planet;
        parent.AddChild(_footprintPreview);

        SyncFootprintPreviewTransform();
    }

    private void SyncFootprintPreviewTransform()
    {
        if (_footprintPreview == null || !GodotObject.IsInstanceValid(_footprintPreview))
            return;

        if (ReferenceEquals(_footprintPreview.GetParent(), _planet))
            _footprintPreview.Transform = Transform3D.Identity;
        else
            _footprintPreview.GlobalTransform = _planet.GlobalTransform;
    }

    private void ClearFootprintPreview()
    {
        if (_footprintPreview == null || !GodotObject.IsInstanceValid(_footprintPreview))
            return;

        _footprintPreview.Visible = false;
        _footprintPreview.Mesh = null;
    }

    private Vector3 LiftBorderPoint(Vector3 point)
    {
        Vector3 normal = point == Vector3.Zero ? Vector3.Up : point.Normalized();
        return point + normal * FootprintBorderLift;
    }

    private static string MakePreviewEdgeKey(Vector3 a, Vector3 b)
    {
        string keyA = MakePreviewPointKey(a);
        string keyB = MakePreviewPointKey(b);
        return string.CompareOrdinal(keyA, keyB) <= 0 ? $"{keyA}|{keyB}" : $"{keyB}|{keyA}";
    }

    private static string MakePreviewPointKey(Vector3 point)
    {
        const float quantize = 10000.0f;
        int x = Mathf.RoundToInt(point.X * quantize);
        int y = Mathf.RoundToInt(point.Y * quantize);
        int z = Mathf.RoundToInt(point.Z * quantize);
        return $"{x}:{y}:{z}";
    }
}
