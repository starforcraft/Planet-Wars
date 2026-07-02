using Godot;

public partial class Planet : HexasphereNode
{
	[Export] public int Seed = 12345;

	[ExportGroup("Terrain")] [Export(PropertyHint.Range, "0.0, 1.0")]
	public float SeaLevel = 0.50f;

	[Export] public float ContinentScale = 1.35f;
	[Export] public float DetailScale = 7.5f;

	[ExportGroup("Climate")] [Export] public float TemperatureScale = 2.0f;
	[Export] public float MoistureScale = 3.5f;

	[Export(PropertyHint.Range, "0.0, 1.0")]
	public float ElevationCooling = 0.45f;

	protected override ICellData[] CreateCellData(NativeHexasphere hexasphere, int count)
	{
		var data = new PlanetTileData[count];

		var continentNoise = CreateNoise(Seed + 100, 1.0f, 5);
		var detailNoise = CreateNoise(Seed + 200, 1.0f, 4);
		var temperatureNoise = CreateNoise(Seed + 300, 1.0f, 3);
		var moistureNoise = CreateNoise(Seed + 400, 1.0f, 4);

		for (int i = 0; i < count; i++)
		{
			Vector3 center = hexasphere.GetTileCenter(i);
			Vector3 dir = center.Normalized();

			float continent = SampleNoise01(continentNoise, dir, ContinentScale);
			float detail = SampleNoise01(detailNoise, dir, DetailScale);

			float height = Mathf.Clamp(
				continent * 0.78f + detail * 0.22f,
				0f,
				1f
			);

			// Slightly push the world toward oceans instead of 50/50 land.
			height = Mathf.Pow(height, 1.12f);

			float latitude = Mathf.Abs(dir.Y);

			// 1 near equator, 0 near poles.
			float latitudeTemperature = 1f - latitude;

			float temperatureVariation = SampleNoiseSigned(
				temperatureNoise,
				dir,
				TemperatureScale
			) * 0.20f;

			float heightAboveSea = Mathf.Max(0f, height - SeaLevel);

			float temperature = Mathf.Clamp(
				latitudeTemperature + temperatureVariation - heightAboveSea * ElevationCooling,
				0f,
				1f
			);

			float moisture = SampleNoise01(moistureNoise, dir, MoistureScale);

			// Lower land tends to be wetter; high land tends to be drier.
			moisture += Mathf.Clamp((SeaLevel + 0.12f - height) * 0.65f, -0.22f, 0.22f);
			moisture = Mathf.Clamp(moisture, 0f, 1f);

			PlanetBiome biome = DetermineBiome(height, temperature, moisture);

			data[i] = new PlanetTileData {
				Height = height,
				Temperature = temperature,
				Moisture = moisture,
				Biome = biome
			};
		}

		return data;
	}

	private static FastNoiseLite CreateNoise(int seed, float frequency, int octaves)
	{
		return new FastNoiseLite {
			Seed = seed,
			Frequency = frequency,
			FractalOctaves = octaves,
			FractalGain = 0.5f,
			FractalLacunarity = 2.0f
		};
	}

	private static float SampleNoise01(FastNoiseLite noise, Vector3 dir, float scale)
	{
		float value = noise.GetNoise3D(
			dir.X * scale,
			dir.Y * scale,
			dir.Z * scale
		);

		return Mathf.Clamp(Mathf.InverseLerp(-1f, 1f, value), 0f, 1f);
	}

	private static float SampleNoiseSigned(FastNoiseLite noise, Vector3 dir, float scale)
	{
		return noise.GetNoise3D(
			dir.X * scale,
			dir.Y * scale,
			dir.Z * scale
		);
	}

	private PlanetBiome DetermineBiome(float height, float temperature, float moisture)
	{
		if (height < SeaLevel - 0.08f)
			return PlanetBiome.DeepOcean;

		if (height < SeaLevel)
			return PlanetBiome.ShallowWater;

		if (height < SeaLevel + 0.035f)
			return PlanetBiome.Beach;

		if (height > 0.84f)
			return temperature < 0.35f
				? PlanetBiome.Snow
				: PlanetBiome.Mountains;

		if (height > 0.72f)
			return temperature < 0.32f
				? PlanetBiome.SnowyHills
				: PlanetBiome.Hills;

		if (temperature < 0.22f)
			return moisture > 0.45f
				? PlanetBiome.Snow
				: PlanetBiome.Tundra;

		if (temperature > 0.72f && moisture < 0.35f)
			return PlanetBiome.Desert;

		if (temperature > 0.62f && moisture > 0.72f)
			return PlanetBiome.Rainforest;

		if (moisture > 0.58f)
			return PlanetBiome.Forest;

		return PlanetBiome.Grassland;
	}
}