// The globe surface: soft flat country colours with light relief shading, a calm two-tone sea, and a soft
// glow along coasts. Stylised on purpose: no satellite imagery.
shader_type spatial;
render_mode unshaded, cull_back;

uniform sampler2D elev_tex : filter_linear_mipmap, repeat_enable; // R: elevation in km, G: blurred land mask
uniform sampler2D id_tex : filter_nearest, repeat_enable;          // country slot per pixel (0 none, 255 lake)
uniform sampler2D pal_tex : source_color, filter_nearest;                        // slot -> colour (256 x 1)
uniform vec2 tex_size = vec2(4096.0, 2048.0);

uniform vec3 sea_shallow : source_color = vec3(0.47, 0.61, 0.69);
uniform vec3 sea_deep : source_color = vec3(0.29, 0.42, 0.54);
uniform vec3 coast_glow : source_color = vec3(0.58, 0.70, 0.75);
uniform vec3 lake_col : source_color = vec3(0.50, 0.64, 0.73);
uniform float relief = 0.35;      // strength of the hill shading
uniform float exaggeration = 18.0;

varying vec3 obj_pos;

void vertex() {
	obj_pos = VERTEX;
}


vec3 pal(ivec2 t) {
	int id = int(round(texelFetch(id_tex, t, 0).r * 255.0));
	return texelFetch(pal_tex, ivec2(id, 0), 0).rgb;
}
float is_lake(ivec2 t) {
	return texelFetch(id_tex, t, 0).r > 0.999 ? 1.0 : 0.0;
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

	// relief: slope from neighbouring samples at the current level of detail
	float rho = max(length(dx * tex_size), length(dy * tex_size));
	float stp = max(1.0, rho);
	vec2 o = stp / tex_size;
	float eE = textureGrad(elev_tex, uv + vec2(o.x, 0.0), dx, dy).r, eW = textureGrad(elev_tex, uv - vec2(o.x, 0.0), dx, dy).r;
	float eN = textureGrad(elev_tex, uv - vec2(0.0, o.y), dx, dy).r, eS = textureGrad(elev_tex, uv + vec2(0.0, o.y), dx, dy).r;
	float kmx = 2.0 * PI * 6371.0 / tex_size.x * max(cos(lat), 0.05) * stp, kmy = PI * 6371.0 / tex_size.y * stp;
	vec3 n = normalize(vec3(-(eE - eW) / (2.0 * kmx) * exaggeration, -(eN - eS) / (2.0 * kmy) * exaggeration, 1.0));
	vec3 L = normalize(vec3(-1.0, 1.0, 1.4));
	float hs = dot(n, L) / L.z;
	float shade = clamp(mix(1.0, hs, relief), 0.74, 1.0);

	// country colour, blended between the four nearest map pixels so edges are soft
	vec2 t = uv * tex_size - 0.5;
	ivec2 i0 = ivec2(floor(t));
	vec2 f = fract(t);
	ivec2 sz = ivec2(tex_size);
	ivec2 a = ivec2((i0.x % sz.x + sz.x) % sz.x, clamp(i0.y, 0, sz.y - 1));
	ivec2 b = ivec2(((i0.x + 1) % sz.x + sz.x) % sz.x, clamp(i0.y + 1, 0, sz.y - 1));
	vec3 land = mix(mix(pal(a), pal(ivec2(b.x, a.y)), f.x), mix(pal(ivec2(a.x, b.y)), pal(b), f.x), f.y);
	float lake = mix(mix(is_lake(a), is_lake(ivec2(b.x, a.y)), f.x), mix(is_lake(ivec2(a.x, b.y)), is_lake(b), f.x), f.y);
	land *= shade;

	// sea: shallow to deep, with a soft glow near land
	float deep = smoothstep(-0.2, -5.0, e);
	vec3 sea = mix(sea_shallow, sea_deep, deep);
	sea = mix(sea, coast_glow, smoothstep(0.0, 1.0, eg.g) * 0.35);

	float w = max(fwidth(e) * 0.75, 0.0005);
	float isLand = smoothstep(-w, w, e);
	vec3 col = mix(sea, land, isLand);
	col = mix(col, lake_col, lake * isLand);
	ALBEDO = col;
}
