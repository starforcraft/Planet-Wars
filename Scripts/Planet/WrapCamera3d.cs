using Godot;

// TODO: at the north/south pole and zoomed in the movement is clunky
public partial class WrapCamera3d : Camera3D
{
	[Export] public float MouseRotateSpeed = 0.005f;
	[Export(PropertyHint.Range, "0.01,1,0.01")] public float CloseOrbitSpeedFactor = 0.15f;
	[Export] public float ZoomSpeed = 1.0f;

	[Export] public float MinZoom = 1.0f;
	[Export] public float MaxZoom = 60.0f;

	[Export] public float BorderActivationRange = 15.0f;

	[Export] public float TiltDegrees = 15.0f;
	[Export] public float TiltActivationRange = 15.0f;
	[Export] public float TiltFullActivationRange = 13.0f;

	[Export] public bool InvertHorizontal = false;
	[Export] public bool InvertVertical = false;

	[Export] public Planet Hexasphere;

	private const float Epsilon = 0.000001f;

	private bool _isDragging = false;

	private Vector3 _cameraUp = Vector3.Up;

	public override void _Ready()
	{
		Vector3 startDirection = Position.LengthSquared() > Epsilon
			? Position.Normalized()
			: Vector3.Back;

		float startDist = Mathf.Clamp(Position.Length(), MinZoom, MaxZoom);

		Position = startDirection * startDist;

		LookAt(Vector3.Zero, Vector3.Up);
		_cameraUp = Transform.Basis.Y.Normalized();

		if (Hexasphere != null)
			Hexasphere.PlanetGenerated += OnPlanetGenerated;

		UpdateBorderState(startDist);
		ApplyLookAt();
	}

	// The HUD can consume the release after a drag starts over the planet.
	public override void _Input(InputEvent @event)
	{
		if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: false })
			_isDragging = false;
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (@event is InputEventMouseButton mouseButton)
		{
			if (mouseButton.ButtonIndex == MouseButton.Right)
			{
				_isDragging = mouseButton.Pressed;
			}

			if (mouseButton.Pressed && mouseButton.ButtonIndex == MouseButton.WheelUp)
			{
				SetDistance(Position.Length() - ZoomSpeed);
			}

			if (mouseButton.Pressed && mouseButton.ButtonIndex == MouseButton.WheelDown)
			{
				SetDistance(Position.Length() + ZoomSpeed);
			}
		}

		if (@event is InputEventMouseMotion motion && _isDragging)
		{
			Vector3 pos = Position;

			float horizontalSign = InvertHorizontal ? 1.0f : -1.0f;
			float verticalSign = InvertVertical ? 1.0f : -1.0f;

			float speed = GetOrbitSpeed(pos.Length());
			float yaw = motion.Relative.X * speed * horizontalSign;
			float pitch = motion.Relative.Y * speed * verticalSign;

			// Horizontal orbit around world up.
			pos = pos.Rotated(Vector3.Up, yaw);
			_cameraUp = _cameraUp.Rotated(Vector3.Up, yaw).Normalized();

			// Vertical orbit around the camera's current right axis.
			Vector3 viewDir = (-pos).Normalized();
			Vector3 rightAxis = viewDir.Cross(_cameraUp).Normalized();

			pos = pos.Rotated(rightAxis, pitch);
			_cameraUp = _cameraUp.Rotated(rightAxis, pitch).Normalized();

			Position = pos;
			ApplyLookAt();
		}
	}

	private float GetOrbitSpeed(float distance)
	{
		// Blend back to normal speed one planet radius above the surface.
		float fullSpeedDistance = Hexasphere != null ? 2f * Hexasphere.PlanetRadius : MaxZoom;
		if (fullSpeedDistance <= MinZoom)
			return MouseRotateSpeed;

		float zoom = Mathf.SmoothStep(MinZoom, fullSpeedDistance, distance);
		return MouseRotateSpeed * Mathf.Lerp(CloseOrbitSpeedFactor, 1f, zoom);
	}

	private void SetDistance(float distance)
	{
		distance = Mathf.Clamp(distance, MinZoom, MaxZoom); //TODO: make Min take planet radius into account 

		UpdateBorderState(distance);

		Vector3 direction = Position.LengthSquared() > Epsilon
			? Position.Normalized()
			: Vector3.Back;

		Position = direction * distance;
		ApplyLookAt();
	}

	public override void _ExitTree()
	{
		if (GodotObject.IsInstanceValid(Hexasphere))
			Hexasphere.PlanetGenerated -= OnPlanetGenerated;
	}

	private void OnPlanetGenerated(int tileCount) => UpdateBorderState(Position.Length());

	private void UpdateBorderState(float cameraDistance)
	{
		// IsBordering controls generation. Keep the mesh available when zooming back in.
		if (Hexasphere == null || !Hexasphere.IsReady)
			return;

		var borders = Hexasphere.GetNodeOrNull<MeshInstance3D>("HexasphereVisual/BordersMesh");
		if (borders != null)
			borders.Visible = cameraDistance <= BorderActivationRange;
	}

	private void ApplyLookAt()
	{
		Vector3 viewDir = (-Position).Normalized();

		_cameraUp -= viewDir * _cameraUp.Dot(viewDir);

		if (_cameraUp.LengthSquared() < Epsilon)
		{
			_cameraUp = viewDir.Cross(Vector3.Right);

			if (_cameraUp.LengthSquared() < Epsilon)
			{
				_cameraUp = viewDir.Cross(Vector3.Forward);
			}
		}

		_cameraUp = _cameraUp.Normalized();

		LookAt(Vector3.Zero, _cameraUp);

		float cameraDistance = Position.Length();
		float tiltAmount = GetSmoothTiltAmount(cameraDistance);

		if (Mathf.Abs(tiltAmount) > Epsilon)
		{
			RotateObjectLocal(Vector3.Right, Mathf.DegToRad(tiltAmount));
		}
	}

	private float GetSmoothTiltAmount(float cameraDistance)
	{
		// No tilt when farther than the activation range.
		if (cameraDistance >= TiltActivationRange)
			return 0.0f;

		// Full tilt when closer than the full activation range.
		if (cameraDistance <= TiltFullActivationRange)
			return TiltDegrees;

		float range = TiltActivationRange - TiltFullActivationRange;

		if (range <= Epsilon)
			return TiltDegrees;

		// 0 at TiltActivationRange, 1 at TiltFullActivationRange.
		float t = (TiltActivationRange - cameraDistance) / range;
		t = Mathf.Clamp(t, 0.0f, 1.0f);

		// Smoothstep easing: smoother than a linear fade.
		t = t * t * (3.0f - 2.0f * t);

		return TiltDegrees * t;
	}
}