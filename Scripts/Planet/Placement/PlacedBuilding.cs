using Godot;

public sealed class PlacedBuilding
{
    public PlacedBuilding(
        BuildingDefinition definition,
        Node3D instance,
        int anchorTile,
        int[] occupiedTiles)
    {
        Definition = definition;
        Instance = instance;
        AnchorTile = anchorTile;
        OccupiedTiles = occupiedTiles;
    }

    public BuildingDefinition Definition { get; }
    public Node3D Instance { get; }
    public int AnchorTile { get; }
    public int[] OccupiedTiles { get; }
}
