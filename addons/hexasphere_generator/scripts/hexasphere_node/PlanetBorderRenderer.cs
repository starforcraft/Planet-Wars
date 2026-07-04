using System;
using Godot;
using System.Collections.Generic;

public class PlanetBorderRenderer
{
	private MeshInstance3D _bordersMeshInstance;
	private ShaderMaterial _borderMaterial;
	private Color _borderColor;

	private Tween _borderFadeTween;
	private float _borderAlpha = 1f;

	public PlanetBorderRenderer(Node parent)
	{
		_bordersMeshInstance = new MeshInstance3D();
		_bordersMeshInstance.Name = "BordersMesh";
		parent.AddChild(_bordersMeshInstance);
	}

	public void SetVisible(bool visible, float duration = 0.25f)
	{
		if (_borderMaterial == null)
		{
			_bordersMeshInstance.Visible = visible;
			return;
		}

		_borderFadeTween?.Kill();

		if (visible)
			_bordersMeshInstance.Visible = true;

		float targetAlpha = visible ? 1f : 0f;

		_borderFadeTween = _bordersMeshInstance.CreateTween();
		_borderFadeTween.TweenMethod(
			Callable.From<float>(SetBorderAlpha),
			_borderAlpha,
			targetAlpha,
			duration
		);

		if (!visible)
		{
			_borderFadeTween.TweenCallback(
				Callable.From(() => _bordersMeshInstance.Visible = false)
			);
		}
	}

	private void SetBorderAlpha(float alpha)
	{
		_borderAlpha = alpha;
		_borderMaterial?.SetShaderParameter("border_alpha", alpha);
	}

	public void BuildStaticBorders(NativeHexasphere hexasphere, ShaderMaterial planetMaterial)
	{
		var data = hexasphere.GetBorderData();
		var positions = (Vector3[])data["positions"];
		int[] tileLineCounts = (int[])data["tile_line_counts"];

		int tileCount = hexasphere.GetTileCount();
		var edges = new Dictionary<EdgeKey, BorderEdge>();
		int idx = 0;

		for (int tileIndex = 0; tileIndex < tileCount; tileIndex++)
		{
			int count = tileLineCounts[tileIndex];

			for (int j = 0; j < count; j += 2)
			{
				Vector3 p1 = positions[idx + j];
				Vector3 p2 = positions[idx + j + 1];
				var key = new EdgeKey(p1, p2);

				if (edges.TryGetValue(key, out BorderEdge existing))
				{
					existing.TileB = tileIndex;
					edges[key] = existing;
				}
				else
				{
					edges[key] = new BorderEdge {
						P1 = p1,
						P2 = p2,
						TileA = tileIndex,
						TileB = -2 // not using -1 because that's reserved for no hover
					};
				}
			}

			idx += count;
		}

		var vertPositions = new List<Vector3>();
		var uv2 = new List<Vector2>();

		foreach (BorderEdge edge in edges.Values)
		{
			Vector2 tilePair = new Vector2(edge.TileA, edge.TileB);

			vertPositions.Add(edge.P1 * 1.0001f);
			vertPositions.Add(edge.P2 * 1.0001f);

			uv2.Add(tilePair);
			uv2.Add(tilePair);
		}

		var arrays = new Godot.Collections.Array();
		arrays.Resize((int)Mesh.ArrayType.Max);
		arrays[(int)Mesh.ArrayType.Vertex] = vertPositions.ToArray();
		arrays[(int)Mesh.ArrayType.TexUV2] = uv2.ToArray();

		var mesh = new ArrayMesh();
		mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Lines, arrays);

		var shader = GD.Load<Shader>("res://addons/hexasphere_generator/scripts/hexasphere_node/shaders/hexasphere_borders.gdshader");
		_borderMaterial = new ShaderMaterial();
		_borderMaterial.Shader = shader;

		_borderMaterial.SetShaderParameter("tile_colors", planetMaterial.GetShaderParameter("tile_colors"));
		_borderMaterial.SetShaderParameter("tile_count", planetMaterial.GetShaderParameter("tile_count"));
		_borderMaterial.SetShaderParameter("tex_width", planetMaterial.GetShaderParameter("tex_width"));
		_borderMaterial.SetShaderParameter("selected_idx", -1);
		_borderMaterial.SetShaderParameter("hover_idx", -1);
		_borderMaterial.SetShaderParameter("border_color", _borderColor);
		_borderMaterial.SetShaderParameter("border_alpha", _borderAlpha);

		_bordersMeshInstance.Mesh = mesh;
		_bordersMeshInstance.MaterialOverride = _borderMaterial;
	}

	public void UpdateBorders(Color? hoverBorderColor = null, int hoverIdx = -1, Color? selectedBorderColor = null, int selectedIdx = -1)
	{
		_borderMaterial?.SetShaderParameter("selected_idx", selectedIdx);
		_borderMaterial?.SetShaderParameter("hover_idx", hoverIdx);
		if (hoverBorderColor != null)
		{
			_borderMaterial?.SetShaderParameter("hover_color",
				new Vector4(hoverBorderColor.Value.R, hoverBorderColor.Value.G, hoverBorderColor.Value.B, hoverBorderColor.Value.A));
		}
		if (selectedBorderColor != null)
		{
			_borderMaterial?.SetShaderParameter("selected_color",
				new Vector4(selectedBorderColor.Value.R, selectedBorderColor.Value.G, selectedBorderColor.Value.B, selectedBorderColor.Value.A));
		}
	}

	public void SetBorderColor(Color color)
	{
		_borderColor = color;
		_borderMaterial?.SetShaderParameter("border_color", color);
	}

	private struct BorderEdge
	{
		public Vector3 P1;
		public Vector3 P2;
		public int TileA;
		public int TileB;
	}

	private readonly struct QuantizedVector3 : IEquatable<QuantizedVector3>
	{
		public readonly int X;
		public readonly int Y;
		public readonly int Z;

		public QuantizedVector3(Vector3 v, float scale = 10000f)
		{
			X = Mathf.RoundToInt(v.X * scale);
			Y = Mathf.RoundToInt(v.Y * scale);
			Z = Mathf.RoundToInt(v.Z * scale);
		}

		public bool Equals(QuantizedVector3 other)
		{
			return X == other.X &&
			       Y == other.Y &&
			       Z == other.Z;
		}

		public override bool Equals(object obj)
		{
			return obj is QuantizedVector3 other && Equals(other);
		}

		public override int GetHashCode()
		{
			return HashCode.Combine(X, Y, Z);
		}
	}

	private readonly struct EdgeKey : IEquatable<EdgeKey>
	{
		public readonly QuantizedVector3 A;
		public readonly QuantizedVector3 B;

		public EdgeKey(Vector3 p1, Vector3 p2)
		{
			var a = new QuantizedVector3(p1);
			var b = new QuantizedVector3(p2);

			if (Compare(a, b) <= 0)
			{
				A = a;
				B = b;
			}
			else
			{
				A = b;
				B = a;
			}
		}

		public bool Equals(EdgeKey other)
		{
			return A.Equals(other.A) &&
			       B.Equals(other.B);
		}

		public override bool Equals(object obj)
		{
			return obj is EdgeKey other && Equals(other);
		}

		public override int GetHashCode()
		{
			return HashCode.Combine(A, B);
		}

		private static int Compare(QuantizedVector3 a, QuantizedVector3 b)
		{
			int x = a.X.CompareTo(b.X);
			if (x != 0) return x;

			int y = a.Y.CompareTo(b.Y);
			if (y != 0) return y;

			return a.Z.CompareTo(b.Z);
		}
	}
}