using Godot;

public partial class Planet : HexasphereNode
{
	protected override ICellData[] CreateCellData(int count)
	{
		var data = new PlanetTileData[count];

		var noise = new FastNoiseLite
		{
			Seed = 12345,
			Frequency = 0.08f,
			FractalOctaves = 5,
			FractalGain = 0.5f,
			FractalLacunarity = 2.0f
		};

		for (int i = 0; i < count; i++)
		{
			float n = noise.GetNoise1D(i * 0.37f);
			float h = Mathf.InverseLerp(-1f, 1f, n);

			data[i] = new PlanetTileData
			{
				Height = h
			};
		}

		return data;
	}
}
