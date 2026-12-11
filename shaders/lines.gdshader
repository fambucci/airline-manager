// Lines on the globe (borders, rivers, routes) drawn as thin quads with a constant width in screen pixels.
// Each vertex carries its own point (VERTEX), the other end of its segment (CUSTOM0.xyz), the line width
// in pixels (CUSTOM0.w) and which side of the line it is on (UV.x = -1 or +1).
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, blend_mix, shadows_disabled;

uniform float width_scale = 1.0;
uniform float opacity = 1.0;

varying vec4 col;
varying float side;

void vertex() {
	vec4 c0 = PROJECTION_MATRIX * (MODELVIEW_MATRIX * vec4(VERTEX, 1.0));
	vec4 c1 = PROJECTION_MATRIX * (MODELVIEW_MATRIX * vec4(CUSTOM0.xyz, 1.0));
	vec2 half_vp = VIEWPORT_SIZE * 0.5;
	vec2 s0 = c0.xy / c0.w * half_vp, s1 = c1.xy / c1.w * half_vp;
	vec2 d = s1 - s0;
	d = length(d) > 1e-6 ? normalize(d) : vec2(1.0, 0.0);
	vec2 nrm = vec2(-d.y, d.x);
	float w = CUSTOM0.w * width_scale + 1.0; // one extra pixel for the soft edge
	c0.xy += nrm * UV.x * w * 0.5 / half_vp * c0.w;
	POSITION = c0;
	col = COLOR;
	side = UV.x;
}

void fragment() {
	// soften the edge across the line
	float edge = 1.0 - smoothstep(0.55, 1.0, abs(side));
	ALBEDO = col.rgb;
	ALPHA = col.a * opacity * edge;
}
