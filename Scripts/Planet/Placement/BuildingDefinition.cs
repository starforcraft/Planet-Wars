using Godot;

[GlobalClass]
public partial class BuildingDefinition : Resource
{
    [Export] public string Id { get; set; } = "building";

    [Export] public string DisplayName { get; set; }
    [Export] public Texture2D Thumbnail { get; set; }

    // Optional. If left empty, the placement controller creates a small debug cube.
    [Export] public PackedScene Scene { get; set; }

    // 0 = only the clicked tile.
    // 1 = clicked tile + the first ring of neighbouring tiles.
    // 2+ = additional rings around the clicked tile.
    [Export(PropertyHint.Range, "0,4,1")]
    public int FootprintRadius { get; set; } = 0;

    // A planetary trench uses a great circle and a hub instead of local tile rings.
    [Export] public bool EncirclesPlanet { get; set; }

    // Distance above the generated sphere surface, in local planet units.
    [Export] public float SurfaceOffset { get; set; } = 0.35f;

    [Export] public float ModelScale { get; set; } = 1.0f;

    // Rotation around the surface normal.
    [Export] public float YawDegrees { get; set; } = 0.0f;
}
