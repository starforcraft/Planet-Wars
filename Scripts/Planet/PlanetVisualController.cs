using Godot;

public class PlanetTileData : ICellData
{
	public Color color;
	public float Height;
	public int Biome;
}

public partial class PlanetVisualController : HexasphereVisualController
{
	public override Color GetColor(ICellData cellData)
	{
		if (cellData is not PlanetTileData tile)
			return Colors.Black;

		if (tile.Height < 0.45f)
			return new Color(0.02f, 0.15f, 0.55f); // deep ocean

		if (tile.Height < 0.52f)
			return new Color(0.05f, 0.35f, 0.75f); // shallow water

		if (tile.Height < 0.62f)
			return new Color(0.16f, 0.55f, 0.18f); // grass

		if (tile.Height < 0.78f)
			return new Color(0.38f, 0.28f, 0.12f); // hills

		return new Color(0.85f, 0.85f, 0.78f); // mountains/snow
	}
}
