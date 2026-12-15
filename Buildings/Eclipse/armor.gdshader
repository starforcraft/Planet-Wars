shader_type spatial;
render_mode diffuse_lambert;

varying vec3 local_position;

void vertex() {
	local_position = VERTEX;
}

void fragment() {
	vec3 dir = normalize(local_position);
	vec3 paint = OUTPUT_IS_SRGB ? COLOR.rgb : pow(COLOR.rgb, vec3(2.2));
	ALBEDO = paint;
	METALLIC = 0.26;
	ROUGHNESS = 0.47;

	// UV.x tags armor, illuminated strips and the core. UV.y separates
	// the great circle from the concentric rings of the aperture.
	float r = length(dir.xz);
	float phase = UV.y > 0.5 ? r * 75.0 : abs(atan(dir.x, dir.y)) * 24.0;
	float wave = pow(0.5 + 0.5 * cos(phase + 4.0 * TIME), 5.0);
	float heat = UV.y > 0.5 ? exp(-18.0 * r) : exp(-85.0 * abs(dir.z));
	vec3 lava = vec3(1.0, 0.045, 0.008);
	EMISSION = heat * lava * (0.32 + 0.42 * wave);

	if (UV.x > 1.5) {
		// Twisting white-hot center with a moving red penumbra.
		float angle = atan(dir.z, dir.x);
		float swirl = 0.5 + 0.5 * sin(angle * 5.0 + r * 380.0 - TIME * 3.0);
		float edge = r * 23.3 + 0.13 * swirl + 0.05 * sin(TIME * 3.0);
		EMISSION = mix(vec3(2.0, 1.65, 1.1), lava, smoothstep(0.33, 1.0, edge));
	} else if (UV.x > 0.5) {
		EMISSION = paint * (1.25 + 2.0 * wave);
		if (UV.y < 0.5 && abs(dir.z) < 0.012 && paint.r > 0.9) {
			float line = exp(-270.0 * abs(dir.z));
			EMISSION = vec3(1.0, 0.014, 0.008) + vec3(1.0, 0.35, 0.09) * line;
			EMISSION += vec3(1.0, 0.50, 0.15) * wave * (line + 0.3);
		}
	} else {
		// The cold metal picks up dim spill from the channel at night.
		EMISSION += paint * vec3(0.05, 0.08, 0.14);
	}
}
