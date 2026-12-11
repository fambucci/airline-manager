// A soft glow around the globe's rim.
shader_type spatial;
render_mode unshaded, cull_back, depth_draw_never, blend_add, shadows_disabled;

uniform vec3 glow : source_color = vec3(0.55, 0.72, 0.85);
uniform float strength = 0.4;

void fragment() {
	float f = 1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0);
	ALBEDO = glow;
	ALPHA = pow(f, 6.0) * strength;
}
