using Godot;
using System.Collections.Generic;

// Modeled on a unit sphere. Local +Y is the clicked tile, +Z is the belt pole.
// The placement transform supplies the radius and the player-selected heading.
public partial class EclipseLaser : MeshInstance3D
{
    public const float HalfWidth = 0.062f;
    public const float HubRadius = 0.205f;
    [Export] public Shader PreviewShader { get; set; }

    public override void _Ready() => Mesh = new Shell().Build();

    internal void UsePreviewMaterial()
    {
        GetNode<MeshInstance3D>("Corona").Hide();
        MaterialOverride = new ShaderMaterial { Shader = PreviewShader, RenderPriority = 2 };
    }

    internal void SetPreviewColor(Color color) =>
        ((ShaderMaterial)MaterialOverride).SetShaderParameter("tint", color);

    // Pack the armor, ribs, conduits and iris into one indexed surface.
    private sealed class Shell
    {
        private static readonly Color Recess = new("101420");
        private static readonly Color Gunmetal = new("293443");
        private static readonly Color Steel = new("596b82");
        private static readonly Color Plate = new("98aabd");
        private static readonly Color Edge = new("cedae4");
        private static readonly Color Paint = new("df4a24");
        private static readonly Color Hot = new("ff3915");
        private static readonly Color Beacon = new("8dffff");

        private readonly List<Vector3> _points = new();
        private readonly List<Vector3> _normals = new();
        private readonly List<Color> _colors = new();
        private readonly List<Vector2> _uv = new();
        private readonly List<int> _indices = new();

        public ArrayMesh Build()
        {
            BuildBelt();
            BuildHub();
            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = _points.ToArray();
            arrays[(int)Mesh.ArrayType.Normal] = _normals.ToArray();
            arrays[(int)Mesh.ArrayType.Color] = _colors.ToArray();
            arrays[(int)Mesh.ArrayType.TexUV] = _uv.ToArray();
            arrays[(int)Mesh.ArrayType.Index] = _indices.ToArray();
            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            return mesh;
        }

        private void BuildBelt()
        {
            // End both halves under the raised collar of the iris.
            const float join = 0.171f;
            const int bays = 120;
            float pitch = (Mathf.Tau - 2 * join) / bays;
            for (int i = 0; i < bays; i++)
            {
                float a = join + i * pitch;
                float b = a + pitch;
                void Band(float left, float h1, float right, float h2, Color color,
                    float inset = 0, float light = 0)
                    => Strip(false, a + inset, b - inset, left, h1, right, h2, color, light);

                Band(-0.020f, -0.040f, 0.020f, -0.040f, Recess);
                Band(-0.010f, -0.038f, 0.010f, -0.038f, Hot, light: 1);
                for (int side = -1; side <= 1; side += 2)
                {
                    Band(side * 0.016f, -0.040f, side * 0.026f, -0.023f, Gunmetal);
                    Band(side * 0.026f, -0.023f, side * 0.032f, -0.023f, Steel);
                    Band(side * 0.032f, -0.023f, side * 0.040f, 0.003f, Recess);
                    Band(side * 0.033f, -0.012f, side * 0.035f, -0.008f, Hot, 0.004f, 1);
                    Band(side * 0.029f, -0.022f, side * 0.031f, -0.022f, Edge, 0.004f);
                    Band(side * 0.040f, 0.003f, side * HalfWidth, 0.003f, Gunmetal);
                    Band(side * 0.041f, 0.004f, side * 0.056f, 0.007f,
                        i % 4 == 0 ? Plate : Steel, 0.0015f);
                    Band(side * 0.057f, 0.004f, side * HalfWidth, 0.004f, Plate, 0.001f);
                    if (i % 4 == 0)
                    {
                        Band(side * 0.043f, 0.007f, side * 0.047f, 0.008f, Paint, 0.004f);
                        for (int j = 0; j < 5; j++)
                        {
                            float vent = a + 0.005f + j * 0.008f;
                            Strip(false, vent, vent + 0.004f, side * 0.049f, 0.008f,
                                side * 0.055f, 0.008f, Recess, twist: 0.003f);
                        }
                    }
                    // Buttresses descend into the illuminated channel.
                    Strip(false, a, a + 0.005f, side * 0.019f, -0.033f,
                        side * 0.042f, 0.005f, i % 3 == 0 ? Plate : Steel);
                }
                if (i % 4 == 2)
                {
                    Band(-0.046f, 0.006f, 0.046f, 0.006f, Gunmetal, 0.015f);
                    Band(-0.043f, 0.008f, 0.043f, 0.008f, Steel, 0.019f);
                    Band(-0.009f, 0.009f, 0.009f, 0.009f, Beacon, 0.023f, 1);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        Band(side * 0.030f, 0.009f, side * 0.038f, 0.014f, Plate, 0.011f);
                        Band(side * 0.038f, 0.014f, side * 0.052f, 0.014f, Plate, 0.011f);
                        Band(side * 0.052f, 0.014f, side * 0.058f, 0.006f, Steel, 0.011f);
                        Band(side * 0.041f, 0.015f, side * 0.048f, 0.015f, Gunmetal, 0.014f);
                    }
                }
            }
        }

        private void BuildHub()
        {
            // Stepped, concave bowl. Different angular pitches break up the
            // silhouette into nested rings, a segmented collar and iris leaves.
            const int segments = 144;
            const float step = Mathf.Tau / segments;
            for (int i = 0; i < segments; i++)
            {
                float a = i * step;
                float b = a + step;
                void Ring(float inner, float h1, float outer, float h2, Color color, float light = 0)
                    => Strip(true, a, b, inner, h1, outer, h2, color, light);

                Ring(0, -0.049f, 0.043f, -0.082f, Hot, 2);
                Ring(0.043f, -0.082f, 0.052f, -0.066f, Recess);
                Ring(0.052f, -0.066f, 0.057f, -0.062f, Hot, 1);
                Ring(0.057f, -0.062f, 0.064f, -0.059f, Steel);
                Ring(0.064f, -0.059f, 0.104f, -0.029f, Recess);
                Ring(0.104f, -0.029f, 0.112f, -0.023f, Hot, 1);
                Ring(0.112f, -0.023f, 0.124f, -0.017f, i % 6 == 0 ? Steel : Gunmetal);
                Ring(0.124f, -0.017f, 0.132f, 0.009f, Recess);
                Ring(0.132f, 0.009f, 0.136f, 0.013f, Edge);
                Ring(0.136f, 0.013f, 0.145f, 0.013f, Gunmetal);
                Ring(0.145f, 0.013f, 0.149f, 0.011f, i % 12 < 9 ? Hot : Recess, 1);
                // Close the side where the recessed channel meets the collar.
                Ring(0.195f, -0.055f, 0.187f, 0.011f, Gunmetal);
                Ring(0.207f, -0.018f, HubRadius, 0.002f, Recess);
                Ring(0.149f, 0.011f, 0.188f, 0.011f, Gunmetal);
                Ring(0.188f, 0.011f, 0.194f, 0.004f, Steel);
                Ring(0.194f, 0.004f, HubRadius, 0.002f, Recess);
                if (i % 3 != 2)
                    Ring(0.195f, 0.005f, 0.201f, 0.004f, Plate);

                if (i % 6 == 0)
                {
                    Strip(true, a, a + 5.2f * step, 0.065f, -0.056f,
                        0.103f, -0.025f, i % 12 == 0 ? Steel : Gunmetal, twist: 0.15f);
                    Strip(true, a, a + 0.022f, 0.071f, -0.050f,
                        0.100f, -0.026f, Hot, 1, 0.12f);
                    Strip(true, a, a + 0.048f, 0.114f, -0.020f, 0.133f, 0.011f, Plate);
                    // Alternating raised keys around the armored rim.
                    bool raised = i % 12 == 0;
                    float h = raised ? 0.024f : 0.016f;
                    Strip(true, a + 0.015f, a + 0.24f, 0.151f, 0.011f, 0.157f, h, Steel);
                    Strip(true, a + 0.015f, a + 0.24f, 0.157f, h,
                        0.181f, h, raised ? Plate : Steel);
                    Strip(true, a + 0.015f, a + 0.24f, 0.181f, h, 0.188f, 0.011f, Steel);
                    Strip(true, a + 0.04f, a + 0.21f, 0.170f, h + 0.001f,
                        0.178f, h + 0.001f, raised ? Paint : Gunmetal);
                    Strip(true, a + 0.08f, a + 0.17f, 0.159f, h + 0.001f,
                        0.163f, h + 0.001f, Beacon, 1);
                }
            }
        }

        // Sweep a cross section around either the planet or the aperture.
        // Width and radius are angles. Heights are relative to the surface.
        private static Vector3 Point(bool hub, float angle, float radius, float height)
        {
            float s = Mathf.Sin(angle), c = Mathf.Cos(angle);
            float r = Mathf.Sin(radius), y = Mathf.Cos(radius);
            return (hub ? new Vector3(c * r, y, s * r) : new Vector3(s * y, c * y, r)) * (1 + height);
        }

        private void Strip(bool hub, float a, float b, float inner, float h1, float outer,
            float h2, Color color, float light = 0, float twist = 0)
        {
            Vector3 p = Point(hub, a, inner, h1);
            Vector3 q = Point(hub, b, inner, h1);
            Vector3 r = Point(hub, b + twist, outer, h2);
            Vector3 s = Point(hub, a + twist, outer, h2);
            Vector3 n = (s - q).Cross(r - p).Normalized();
            if (n.Dot(p) < 0)
            {
                n = -n;
                (q, s) = (s, q);
            }
            int start = _points.Count;
            _points.Add(p);
            _points.Add(q);
            _points.Add(r);
            _points.Add(s);
            for (int j = 0; j < 4; j++)
            {
                _normals.Add(n);
                _colors.Add(color);
                _uv.Add(new Vector2(light, hub ? 1 : 0));
            }
            _indices.Add(start);
            _indices.Add(start + 1);
            _indices.Add(start + 2);
            _indices.Add(start);
            _indices.Add(start + 2);
            _indices.Add(start + 3);
        }
    }
}
