using Godot;

public partial class HexasphereVisualController : Node
{
	[Signal]
	public delegate void ShaderReadyEventHandler();

	public NativeHexasphere Hexasphere { get; private set; }

	private MeshInstance3D _planetMeshInstance;
	private ArrayMesh _planetArrayMesh;
	private PlanetBorderRenderer _borderRenderer;

	private ShaderMaterial _planetMaterial;
	private ImageTexture _tileColorTexture;
	private Image _tileColorImage;
	private int _tileCount;

	private bool _isBorderVisible = true;
	private float _roughness = 0.6f;


	public virtual Color GetColor(ICellData cellData)
	{
		if (cellData is HexCellData hexCellData)
			return hexCellData.color;
		return Colors.Black;
	}


	public virtual void SetNativeHexasphere(NativeHexasphere hex)
	{
		Hexasphere = hex;
	}

	public virtual void SetBorderColor(Color color) => _borderRenderer?.SetBorderColor(color);

	public virtual void SetBorderVisible(bool visible) => _borderRenderer?.SetVisible(visible);

	public virtual void SetRoughness(float value)
	{
		_roughness = value;
		_planetMaterial?.SetShaderParameter("roughness", value);
	}

	public virtual void ApplyGenerated(ArrayMesh mesh, bool isBorderVisible)
	{
		_planetArrayMesh = mesh;
		_tileCount = Hexasphere.GetTileCount();
		_isBorderVisible = isBorderVisible;

		_planetMeshInstance = new MeshInstance3D();
		_planetMeshInstance.Mesh = _planetArrayMesh;
		_planetMeshInstance.Name = "PlanetMesh";
		AddChild(_planetMeshInstance);

		if (_isBorderVisible)
			_borderRenderer = new PlanetBorderRenderer(this);

		CreateGlobalCollider();

		CallDeferred(MethodName.InitShaderMaterial);
	}

	private int _texWidth;
	private int _texHeight;

	protected virtual void InitShaderMaterial()
	{
		_texWidth = Mathf.CeilToInt(Mathf.Sqrt(_tileCount));
		_texHeight = Mathf.CeilToInt((float)_tileCount / _texWidth);

		_tileColorImage = Image.CreateEmpty(_texWidth, _texHeight, false, Image.Format.Rgba8);
		_tileColorTexture = ImageTexture.CreateFromImage(_tileColorImage);

		var shader = GD.Load<Shader>("res://addons/hexasphere_generator/scripts/hexasphere_node/shaders/hexasphere_colors.gdshader");
		_planetMaterial = new ShaderMaterial();
		_planetMaterial.Shader = shader;
		_planetMaterial.SetShaderParameter("tile_colors", _tileColorTexture);
		_planetMaterial.SetShaderParameter("tile_count", _tileCount);
		_planetMaterial.SetShaderParameter("tex_width", _texWidth);
		_planetMaterial.SetShaderParameter("roughness", _roughness);
		_planetMaterial.SetShaderParameter("selected_idx", -1);
		_planetMaterial.SetShaderParameter("hover_idx", -1);

		_planetMeshInstance.MaterialOverride = _planetMaterial;

		if (_isBorderVisible)
			_borderRenderer.BuildStaticBorders(Hexasphere, _planetMaterial);

		EmitSignal(SignalName.ShaderReady);
	}

	public virtual void Draw(ICellData[] cellDatas, float? selectedDarkenStrength = null, Color? selectedBorderColor = null, int selectedIdx = -1, Color? hoverBorderColor = null, int hoverIdx = -1)
	{
		if (_tileColorImage == null || cellDatas == null || cellDatas.Length == 0) return;

		int safeLength = Mathf.Min(cellDatas.Length, _tileCount);
		for (int i = 0; i < safeLength; i++)
		{
			Color c = GetColor(cellDatas[i]);
			int px = i % _texWidth;
			int py = i / _texWidth;
			_tileColorImage.SetPixel(px, py, c);
		}

		_tileColorTexture.Update(_tileColorImage);

		if (selectedDarkenStrength != null)
		{
			_planetMaterial?.SetShaderParameter("selected_darken_strength", (float)selectedDarkenStrength);
			_planetMaterial?.SetShaderParameter("selected_idx", selectedIdx);
		}

		if (_isBorderVisible)
			_borderRenderer.UpdateBorders(hoverBorderColor, hoverIdx, selectedBorderColor, selectedIdx);
	}

	public virtual void DisposeHexasphere()
	{
		Hexasphere?.Dispose();
		Hexasphere = null;
	}

	protected virtual void CreateGlobalCollider()
	{
		if (_planetMeshInstance?.Mesh == null) return;
		var staticBody = new StaticBody3D();
		var collisionShape = new CollisionShape3D();
		var concaveShape = new ConcavePolygonShape3D();
		concaveShape.Data = _planetMeshInstance.Mesh.GetFaces();
		collisionShape.Shape = concaveShape;
		staticBody.AddChild(collisionShape);
		AddChild(staticBody);
	}
}