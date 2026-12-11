// The globe's base surface: a calm sea, slightly darker over the deep ocean, with a soft glow along coasts.
// Countries are drawn on top as vector shapes (GlobeView), so they stay sharp at any zoom.
// Antarctica, which has no country shape, is drawn here from the elevation map.
shader_type spatial;
render_mode unshaded, cull_back;

uniform sampler2D elev_tex : filter_linear_mipmap, repeat_enable; // R: elevation in km, G: blurred land mask
uniform vec3 sea_shallow : source_color = vec3(0.47, 0.61, 0.69);
uniform vec3 sea_deep : source_color = vec3(0.29, 0.42, 0.54);
uniform vec3 coast_glow : source_color = vec3(0.58, 0.70, 0.75);
uniform vec3 neutral_land : source_color = vec3(0.78, 0.75, 0.68);

varying vec3 obj_pos;

void vertex() {
	obj_pos = VERTEX;
}

void fragment() {
	vec3 p = normalize(obj_pos);
	float lon = atan(p.x, p.z), lat = asin(clamp(p.y, -1.0, 1.0));
	vec2 uv = vec2(lon / (2.0 * PI) + 0.5, 0.5 - lat / PI);
	// derivatives without the jump at the date line
	vec2 uv2 = vec2(fract(uv.x + 0.5), uv.y);
	vec2 dx = dFdx(uv), dy = dFdy(uv), dx2 = dFdx(uv2), dy2 = dFdy(uv2);
	if (abs(dx2.x) + abs(dy2.x) < abs(dx.x) + abs(dy.x)) { dx = dx2; dy = dy2; }
	vec2 eg = textureGrad(elev_tex, uv, dx, dy).rg;
	float e = eg.r;

	float deep = smoothstep(-0.2, -5.0, e);
	vec3 col = mix(sea_shallow, sea_deep, deep);
	col = mix(col, coast_glow, smoothstep(0.0, 1.0, eg.g) * 0.35);

	// Antarctica only
	float w = max(fwidth(e) * 0.75, 0.0005);
	float ant = smoothstep(-w, w, e) * step(lat, radians(-59.0));
	col = mix(col, neutral_land, ant);
	ALBEDO = col;
}
