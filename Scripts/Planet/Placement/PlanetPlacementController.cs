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

    public int BuildingCount { get; private set; }
    public event Action<int> BuildingCountChanged;
    public event Action<int, bool> PreviewChanged;

    private Planet _planet;
    private Node _buildingParent;
    private PlanetPlacementGrid _grid;
    private MeshInstance3D _footprintPreview;
    private StandardMaterial3D _occupiedMaterial;
    private Node3D _ghost;
    private int _previewTile = -1;
    private int _clockwiseSteps;
    private Vector3 _headingNormal;
    private Vector3 _headingFront;
    private Transform3D _lastView;
    private Vector2 _lastMouse;
    private Vector2 _lastSize;
    private bool _pickPending = true;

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
    }

    public override void _ExitTree()
    {
        if (_planet != null)
            _planet.TileClicked -= OnTileClicked;

        if (GodotObject.IsInstanceValid(_footprintPreview))
            _footprintPreview.QueueFree();
        _footprintPreview = null;
        ReleaseGhost();
    }

    public void SelectBuilding(BuildingDefinition definition)
    {
        ClearFootprintPreview();
        if (definition != ActiveBuilding)
        {
            _clockwiseSteps = 0;
            _headingNormal = Vector3.Zero;
            ReleaseGhost();
        }
        ActiveBuilding = definition;
        _pickPending = true;
    }

    public void RotatePreview(int clockwiseSteps)
    {
        if (ActiveBuilding == null) return;
        _clockwiseSteps = Mathf.PosMod(_clockwiseSteps + clockwiseSteps, 6);
        if (_previewTile >= 0)
            _ghost.Transform = CreatePlanetSurfaceTransform(_previewTile, ActiveBuilding);
    }

    public override void _Process(double delta)
    {
        if (ActiveBuilding == null || !EnsureGridReady()) return;
        var viewport = GetViewport();
        var camera = viewport.GetCamera3D();
        if (camera == null || viewport.GuiGetHoveredControl() != null ||
            HexasphereInputRouter.IsUvProjectionOpenFor(viewport))
        {
            ClearFootprintPreview();
            _pickPending = true;
            return;
        }

        // Camera orbit and zoom can move the hovered tile without a mouse-motion event.
        Vector2 mouse = viewport.GetMousePosition();
        Vector2 size = viewport.GetVisibleRect().Size;
        Transform3D view = _planet.GlobalTransform.AffineInverse() * camera.GetCameraTransform();
        if (!_pickPending && view == _lastView && mouse == _lastMouse && size == _lastSize)
            return;
        _pickPending = false;
        _lastView = view;
        _lastMouse = mouse;
        _lastSize = size;

        int tile = -1;
        if (_planet.TryGetRayIntersectionWorldDistance(mouse, camera, out float distance))
        {
            Vector3 hit = camera.ProjectRayOrigin(mouse) + camera.ProjectRayNormal(mouse) * distance;
            tile = _planet.FindTileByDirection(hit - _planet.GlobalPosition);
        }

        if (tile != _previewTile)
            RefreshFootprintPreview(tile);
        else if (tile >= 0)
            _ghost.Transform = CreatePlanetSurfaceTransform(tile, ActiveBuilding);
    }

    private void ReleaseGhost()
    {
        if (GodotObject.IsInstanceValid(_ghost))
        {
            _ghost.Hide();
            _ghost.QueueFree();
        }
        _ghost = null;
        _previewTile = -1;
    }

    private Node3D CreateGhost()
    {
        var ghost = CreateBuildingInstance(ActiveBuilding);
        ghost.Name = "BuildingPreview";
        ghost.ProcessMode = ProcessModeEnum.Disabled;
        MakeTranslucent(ghost);
        _planet.AddChild(ghost);
        return ghost;
    }

    private static void MakeTranslucent(Node node)
    {
        if (node is MeshInstance3D mesh && mesh.Mesh != null)
        {
            mesh.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            // Instance overrides preserve the original materials for permanent buildings.
            for (int i = 0; i < mesh.Mesh.GetSurfaceCount(); i++)
            {
                var material = mesh.GetActiveMaterial(i)?.Duplicate() as BaseMaterial3D
                    ?? new StandardMaterial3D();
                material.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
                material.AlbedoColor = new Color(material.AlbedoColor, 0.48f);
                material.RenderPriority = 2;
                mesh.SetSurfaceOverrideMaterial(i, material);
            }
            mesh.MaterialOverride = null;
        }
        foreach (Node child in node.GetChildren())
            MakeTranslucent(child);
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

            RefreshFootprintPreview(_previewTile);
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
            RefreshFootprintPreview(_previewTile);
            return false;
        }

        // Parent the persistent marking to its building so removal clears both.
        var marker = CreateOverlay("OccupiedFootprint", _occupiedMaterial ??= CreateMaterial(0));
        marker.Mesh = BuildFootprintMesh(footprint, OccupiedFootprintColor, preview: false);
        instance.AddChild(marker);
        marker.Transform = localTransform.AffineInverse();

        BuildingCount++;
        BuildingCountChanged?.Invoke(BuildingCount);
        RefreshFootprintPreview(_previewTile);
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
        if (freed)
        {
            if (GodotObject.IsInstanceValid(building.Instance))
                building.Instance.QueueFree();
            BuildingCount--;
            BuildingCountChanged?.Invoke(BuildingCount);
        }

        RefreshFootprintPreview(_previewTile);
        return freed;
    }

    private static bool HasNodePath(NodePath path)
    {
        return path != null && !string.IsNullOrEmpty(path.ToString());
    }

    private void OnTileClicked(int tileIndex, Vector3 worldPosition)
    {
        if (!PlaceOnClick || ActiveBuilding == null)
            return;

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
        Vector3 normal = center.Normalized();
        Vector3 localPosition = center + normal * definition.SurfaceOffset;

        bool selected = definition == ActiveBuilding;
        Vector3 front;
        if (selected && _headingNormal != Vector3.Zero)
        {
            // Carry the chosen heading along the shortest arc, without accumulating drag drift.
            front = new Quaternion(_headingNormal, normal) * _headingFront;
        }
        else
        {
            front = CameraFacingFront(center, normal);
            if (selected && _clockwiseSteps != 0)
            {
                _headingNormal = normal;
                _headingFront = front;
            }
        }

        Vector3 right = normal.Cross(front).Normalized();
        var basis = new Basis(right, normal, right.Cross(normal));
        int steps = selected ? _clockwiseSteps : 0;
        float yaw = Mathf.DegToRad(definition.YawDegrees - steps * 60f);
        float scale = Mathf.Max(0.001f, definition.ModelScale);
        return new Transform3D(basis.Rotated(normal, yaw).Scaled(Vector3.One * scale), localPosition);
    }

    private Vector3 CameraFacingFront(Vector3 center, Vector3 normal)
    {
        // The models face local +Z. Project the direction to the camera onto the tile.
        var camera = GetViewport().GetCamera3D();
        Vector3 front = Vector3.Back.Slide(normal);
        if (camera != null)
        {
            Transform3D view = _planet.GlobalTransform.AffineInverse() * camera.GetCameraTransform();
            front = (view.Origin - center).Normalized().Slide(normal);
            // At the sub-camera point, face the bottom of the screen instead of spinning.
            if (front.LengthSquared() < 0.0025f)
                front = (-view.Basis.Y).Slide(normal);
        }
        if (front.LengthSquared() < 0.000001f)
            front = (Mathf.Abs(normal.Y) < 0.9f ? Vector3.Up : Vector3.Right).Slide(normal);

        return front.Normalized();
    }

    private void RefreshFootprintPreview(int anchorTile)
    {
        if (ActiveBuilding == null || !EnsureGridReady() || !_planet.IsValidPlacementTile(anchorTile))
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

        _previewTile = anchorTile;
        _ghost ??= CreateGhost();
        _ghost.Transform = CreatePlanetSurfaceTransform(anchorTile, ActiveBuilding);
        _ghost.Show();
        PreviewChanged?.Invoke(footprint.Length, canPlace);
        if (!ShowFootprintHover) return;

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
        ShadingMode = BaseMaterial3D.ShadingModeEnum.PerPixel,
        DiffuseMode = BaseMaterial3D.DiffuseModeEnum.Lambert,
        SpecularMode = BaseMaterial3D.SpecularModeEnum.Disabled,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        VertexColorUseAsAlbedo = true,
        VertexColorIsSrgb = true,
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
            // Godot uses clockwise front faces. Keep the overlay facing out on every tile.
            if ((b - a).Cross(c - a).Dot(a) > 0)
                (b, c) = (c, b);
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
        var positions = vertices.ToArray();
        arrays[(int)Mesh.ArrayType.Vertex] = positions;
        arrays[(int)Mesh.ArrayType.Normal] = Array.ConvertAll(positions, point => point.Normalized());
        arrays[(int)Mesh.ArrayType.Color] = colors.ToArray();

        var mesh = new ArrayMesh();
        if (vertices.Count > 0)
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    private void ClearFootprintPreview()
    {
        if (_previewTile < 0) return;
        _previewTile = -1;
        _ghost?.Hide();
        if (_footprintPreview != null)
        {
            _footprintPreview.Hide();
            _footprintPreview.Mesh = null;
        }
        PreviewChanged?.Invoke(0, false);
    }
}
