shader_type spatial;
render_mode unshaded;

uniform sampler2D tile_colors;
uniform int tile_count;
uniform int tex_width;

uniform float roughness : hint_range(0.0, 1.0) = 0.6;

uniform int selected_idx = -1;
// 0.0 = no darkening
// 1.0 = fully black
uniform float selected_darken_strength : hint_range(0.0, 1.0) = 0.35;

void vertex() {
    int idx = int(round(UV2.x));

    float u = (float(idx % tex_width) + 0.5) / float(tex_width);
    float v = (float(idx / tex_width) + 0.5) / float((tile_count + tex_width - 1) / tex_width);

    vec4 tile_color = texture(tile_colors, vec2(u, v));
	
    COLOR = tile_color;

    if (idx == selected_idx) {
        COLOR.rgb = mix(tile_color.rgb, vec3(0.0), selected_darken_strength);
        COLOR.a = tile_color.a;
    }
}

void fragment() {
    ALBEDO = COLOR.rgb;
    ROUGHNESS = roughness;
}
