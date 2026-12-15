shader_type spatial;
render_mode diffuse_lambert, specular_disabled;
#include "res://addons/hexasphere_generator/scripts/hexasphere_node/shaders/surface_cut.gdshaderinc"
#include "res://addons/hexasphere_generator/scripts/hexasphere_node/shaders/tile_uv.gdshaderinc"
uniform sampler2D tile_colors : source_color, filter_nearest, repeat_disable;
uniform int tile_count;
uniform int tex_width;

uniform int selected_idx = -1;
uniform vec4 selected_color = vec4(1.0, 0.8, 0.0, 1.0);
uniform int hover_idx = -1;
uniform vec4 hover_color = vec4(1.0, 0.0, 0.0, 1.0);

uniform vec4 horizon_tint : source_color = vec4(0.44, 0.77, 1.0, 0.62);
uniform bool is_emissive = false;

void vertex() {
	VERTEX = cut_surface(VERTEX);
	int idx = int(round(UV2.x));

	vec2 uv = tile_uv(idx, tex_width, tile_count);
	COLOR = texture(tile_colors, uv);

	if (idx == hover_idx) {
		COLOR = hover_color;
	} else if (idx == selected_idx) {
		COLOR = selected_color;
	}
}

void fragment() {
	// Keep the atmospheric tint in the diffuse pass so the night horizon stays dim.
	float rim = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.5);
	ALBEDO = mix(COLOR.rgb, horizon_tint.rgb, rim * horizon_tint.a);

	if (is_emissive) {
		EMISSION = COLOR.rgb;
	}
}
