shader_type spatial;
render_mode diffuse_lambert, specular_disabled, depth_draw_never;

uniform vec4 tint : source_color;

void vertex() {
	// Flatten the recess onto the intact planet until placement is confirmed.
	NORMAL = normalize(VERTEX);
	VERTEX = NORMAL * (1.002 + 0.10 * (length(VERTEX) - 0.90));
}

void fragment() {
	float detail = UV.x > 0.5 ? 1.0 : 0.28 + 0.60 * COLOR.b;
	ALBEDO = mix(tint.rgb, vec3(0.75), 0.12) * detail;
	EMISSION = tint.rgb * detail * 0.08;
	ALPHA = 0.35 + detail * 0.42;
}
