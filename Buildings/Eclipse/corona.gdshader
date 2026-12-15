shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never;

// A local halo, so the aperture can glow without washing out the HUD or sky.
void vertex() {
	// Project the recessed core onto the halo plane to correct parallax.
	vec3 eye = inverse(MODELVIEW_MATRIX)[3].xyz;
	float depth = 0.077;
	VERTEX.xy += depth * eye.xy / max(eye.z + depth, 0.2);
}

void fragment() {
	vec2 p = (UV - 0.5) * 2.0;
	float r = length(p * vec2(1.44, 1.0));
	float halo = pow(max(1.0 - r, 0.0), 3.5);
	float streak = exp(-abs(p.y) * 67.0) * pow(1.0 - abs(p.x), 2.0);
	float facing = smoothstep(0.59, 0.95, dot(VIEW, NORMAL));
	ALBEDO = vec3(1.0, 0.055, 0.012) * halo + vec3(1.0, 0.36, 0.08) * streak;
	ALPHA = (0.85 + 0.12 * sin(TIME * 3.0)) * facing;
}
