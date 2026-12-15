shader_type spatial;
render_mode diffuse_lambert, specular_disabled;
#include "res://addons/hexasphere_generator/scripts/hexasphere_node/shaders/surface_cut.gdshaderinc"

uniform sampler2D tile_colors;
uniform int tile_count;
uniform int tex_width;
uniform int selected_idx;
uniform vec4 border_color : source_color = vec4(0.0, 0.0, 0.0, 1.0);

void vertex() {
	VERTEX = cut_surface(VERTEX);
	int idxA = int(round(UV2.x));
	int idxB = int(round(UV2.y));

	// The border mesh consists of lines, so supply the same radial normals as the tiles.
	NORMAL = normalize(VERTEX);

	bool isSelected = (idxA == selected_idx) || (idxB >= 0 && idxB == selected_idx);

	if (isSelected) {
		COLOR = vec4(1.0, 1.0, 1.0, 1.0);
	} else {
		COLOR = border_color;
	}
}

void fragment() {
	ALBEDO = COLOR.rgb;
	ALPHA = COLOR.a;
}
