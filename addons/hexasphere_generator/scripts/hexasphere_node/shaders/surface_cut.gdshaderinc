// Local unit vectors and angular limits for a great-circle cut and its hub.
uniform vec4 trench_plane = vec4(0.0);
uniform vec4 trench_hub = vec4(0.0);

vec3 cut_surface(vec3 point) {
	if (trench_plane.w > 0.0) {
		vec3 dir = normalize(point);
		if (abs(dot(dir, trench_plane.xyz)) < trench_plane.w || dot(dir, trench_hub.xyz) > trench_hub.w) {
			return point * 0.88;
		}
	}
	return point;
}
