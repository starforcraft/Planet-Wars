shader_type spatial;
render_mode unshaded, cull_disabled, blend_mix;

uniform sampler2D tile_colors;
uniform int tile_count;
uniform int tex_width;

uniform int selected_idx = -1;
uniform vec4 selected_color = vec4(1.0, 0.68, 0.0, 1.0);

uniform vec4 border_color = vec4(0.0, 0.0, 0.0, 1.0);
uniform float border_alpha = 1.0;

uniform int hover_idx = -1;
uniform vec4 hover_color = vec4(1.0, 1.0, 1.0, 1.0);

void vertex() {
	int idx_a = int(round(UV2.x));
	int idx_b = int(round(UV2.y));

	bool is_hovered = idx_a == hover_idx || idx_b == hover_idx;
	bool is_selected = idx_a == selected_idx || idx_b == selected_idx;

    if (is_selected) {
        COLOR = selected_color;
    } else if (is_hovered) {
        COLOR = hover_color;
    } else {
        COLOR = vec4(border_color.rgb, border_color.a * border_alpha);
    }
}

void fragment() {
    ALBEDO = COLOR.rgb;
    ALPHA = COLOR.a;
}