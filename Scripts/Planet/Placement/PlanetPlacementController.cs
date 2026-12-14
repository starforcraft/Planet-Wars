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
    [Export] public Color OccupiedFootprintColor { get; set; } = new Color(1f, 0.58f, 0.12f);
    [Export] public float FootprintBorderLift { get; set; } = 0.006f;

    private Planet _planet;
    private Node _buildingParent;
    private PlanetPlacementGrid _grid;
    private MeshInstance3D _footprintPreview;
    private StandardMaterial3D _occupiedMaterial;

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

        if (GodotObject.IsInstanceValid(_footprintPreview))
            _footprintPreview.QueueFree();
        _footprintPreview = null;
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

        // Parent the persistent marking to its building so removal clears both.
        var marker = CreateOverlay("OccupiedFootprint", _occupiedMaterial ??= CreateMaterial(0));
        marker.Mesh = BuildFootprintMesh(footprint, OccupiedFootprintColor, preview: false);
        instance.AddChild(marker);
        marker.Transform = localTransform.AffineInverse();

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

        RefreshFootprintPreview(_planet.GetHoveredTileIndex());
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

        if (_footprintPreview == null)
        {
            _footprintPreview = CreateOverlay("PlacementFootprintPreview", CreateMaterial(1));
            _planet.AddChild(_footprintPreview);
        }

        Color outline = canPlace ? AvailableFootprintColor : BlockedFootprintColor;
        _footprintPreview.Mesh = BuildFootprintMesh(footprint, outline, preview: true);
        _footprintPreview.Visible = true;
    }

    private static StandardMaterial3D CreateMaterial(int priority) => new()
    {
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        VertexColorUseAsAlbedo = true,
        VertexColorIsSrgb = true,
        CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        RenderPriority = priority
    };

    private static MeshInstance3D CreateOverlay(string name, Material material) => new()
    {
        Name = name,
        MaterialOverride = material,
        CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
    };

    private ArrayMesh BuildFootprintMesh(int[] footprint, Color outline, bool preview)
    {
        // One surface per footprint. Inset rings keep shared edges readable at close zoom.
        var vertices = new List<Vector3>(footprint.Length * 54);
        var colors = new List<Color>(vertices.Capacity);
        float lift = FootprintBorderLift * (preview ? 1f : 0.5f);

        void Triangle(Vector3 a, Vector3 b, Vector3 c, Color color)
        {
            vertices.Add(a);
            vertices.Add(b);
            vertices.Add(c);
            colors.Add(color);
            colors.Add(color);
            colors.Add(color);
        }

        foreach (int tile in footprint)
        {
            Vector3[] points = _planet.GetPlacementTilePoints(tile);
            if (points.Length < 3)
                continue;

            // A blocked footprint has a red outline everywhere, with solid fill only at collisions.
            bool collision = preview && _grid.IsOccupied(tile);
            float opacity = !preview ? 0.33f : collision ? 0.8f : 0.12f;
            Color fill = new Color(outline, outline.A * opacity);
            Vector3 center = Vector3.Zero;
            for (int i = 0; i < points.Length; i++)
            {
                points[i] += points[i].Normalized() * lift;
                center += points[i];
            }

            center /= points.Length;
            float inset = collision ? 0.17f : 0.08f;
            for (int i = 0; i < points.Length; i++)
            {
                Vector3 a = points[i];
                Vector3 b = points[(i + 1) % points.Length];
                Vector3 innerA = a.Lerp(center, inset);
                Vector3 innerB = b.Lerp(center, inset);
                Triangle(center, innerA, innerB, fill);
                Triangle(a, b, innerB, outline);
                Triangle(a, innerB, innerA, outline);
            }
        }

        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices.ToArray();
        arrays[(int)Mesh.ArrayType.Color] = colors.ToArray();

        var mesh = new ArrayMesh();
        if (vertices.Count > 0)
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    private void ClearFootprintPreview()
    {
        if (_footprintPreview == null)
            return;

        _footprintPreview.Visible = false;
        _footprintPreview.Mesh = null;
    }
}
