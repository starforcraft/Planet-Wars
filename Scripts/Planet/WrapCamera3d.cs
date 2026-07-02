using Godot;

public partial class WrapCamera3d : Camera3D
{
	[Export] public float MouseRotateSpeed = 0.005f;
	[Export] public float ZoomSpeed = 1.0f;

	[Export] public float MinZoom = 1.0f;
	[Export] public float MaxZoom = 60.0f;

	[Export] public float BorderActivationRange = 5.0f;
	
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

		UpdateBorderState(startDist);
		ApplyLookAt();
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

			float yaw = motion.Relative.X * MouseRotateSpeed * horizontalSign;
			float pitch = motion.Relative.Y * MouseRotateSpeed * verticalSign;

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

	private void SetDistance(float distance)
	{
		distance = Mathf.Clamp(distance, MinZoom, MaxZoom); //TODO: make Min take radius into account 

		UpdateBorderState(distance);

		Vector3 direction = Position.LengthSquared() > Epsilon
			? Position.Normalized()
			: Vector3.Back;

		Position = direction * distance;
		ApplyLookAt();
	}
	
	private void UpdateBorderState(float cameraDistance)
	{
		if (Hexasphere == null)
			return;

		bool shouldShowBorders = cameraDistance <= BorderActivationRange; //TODO: make Range take radius into account 

		Hexasphere.SetBordersEnabled(shouldShowBorders);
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
	}
}