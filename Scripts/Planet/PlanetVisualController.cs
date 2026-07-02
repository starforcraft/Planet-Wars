using Godot;

public enum PlanetBiome
{
	DeepOcean,
	ShallowWater,
	Beach,
	Grassland,
	Forest,
	Rainforest,
	Desert,
	Tundra,
	Hills,
	SnowyHills,
	Mountains,
	Snow
}

public class PlanetTileData : ICellData
{
	public float Height;
	public float Temperature;
	public float Moisture;
	public PlanetBiome Biome;
}

public partial class PlanetVisualController : HexasphereVisualController
{
	public override Color GetColor(ICellData cellData)
	{
		if (cellData is not PlanetTileData tile)
			return Colors.Black;

		return tile.Biome switch {
			PlanetBiome.DeepOcean => new Color(0.02f, 0.15f, 0.55f),
			PlanetBiome.ShallowWater => new Color(0.05f, 0.35f, 0.75f),
			PlanetBiome.Beach => new Color(0.76f, 0.68f, 0.42f),

			PlanetBiome.Grassland => new Color(0.16f, 0.55f, 0.18f),
			PlanetBiome.Forest => new Color(0.05f, 0.32f, 0.09f),
			PlanetBiome.Rainforest => new Color(0.02f, 0.42f, 0.12f),

			PlanetBiome.Desert => new Color(0.78f, 0.62f, 0.28f),
			PlanetBiome.Tundra => new Color(0.55f, 0.62f, 0.56f),

			PlanetBiome.Hills => new Color(0.38f, 0.28f, 0.12f),
			PlanetBiome.SnowyHills => new Color(0.72f, 0.74f, 0.70f),
			PlanetBiome.Mountains => new Color(0.36f, 0.34f, 0.32f),
			PlanetBiome.Snow => new Color(0.85f, 0.85f, 0.78f),

			_ => Colors.Magenta
		};
	}
}