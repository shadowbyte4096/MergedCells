// A background's pattern round the map (chunk 28b), drawn behind the board's blocks in board units, so it moves and zooms
// with the board. Square units below are board units / square. Outside the map plus a rounded margin, unless in_gaps lets
// it run under the map too, where only the gaps between blocks show it.
shader_type canvas_item;

uniform int pattern = 0;
uniform vec4 colour : source_color = vec4(0.0);
uniform vec2 map_size = vec2(1.0);
uniform float square = 64.0;
uniform float margin = 0.4;
uniform bool in_gaps = false;

varying vec2 board;

// Integer cell coordinates hashed to [0, 1), so a cell's leaf never changes
float hash(ivec2 cell, uint salt) {
	uint h = uint(cell.x) * 1664525u ^ uint(cell.y) * 1013904223u ^ salt * 2654435761u;
	h ^= h >> 16u;
	h *= 2246822507u;
	h ^= h >> 13u;
	h *= 3266489909u;
	h ^= h >> 16u;
	return float(h & 16777215u) / 16777216.0;
}

// A leaf from its base along +x: an ellipse, in square units
float leaf(vec2 p, vec2 base, float angle) {
	vec2 q = p - base;
	vec2 along = vec2(cos(angle), sin(angle));
	vec2 local = vec2(dot(q, along), dot(q, vec2(-along.y, along.x)));
	float length_ = 0.34;
	float width = 0.13;
	vec2 e = vec2((local.x - length_ * 0.5) / (length_ * 0.5), local.y / (width * 0.5));
	return (length(e) - 1.0) * width * 0.5;
}

float leaves(vec2 p) {
	float step_ = 0.9;
	ivec2 cell = ivec2(floor(p / step_));
	float d = 1.0;
	for (int y = -1; y <= 1; y++) {
		for (int x = -1; x <= 1; x++) {
			ivec2 c = cell + ivec2(x, y);
			vec2 base = vec2(c) * step_ + vec2(hash(c, 1u), hash(c, 2u)) * 0.5;
			d = min(d, leaf(p, base, hash(c, 3u) * 6.2831853));
		}
	}
	return d;
}

float dots(vec2 p) {
	vec2 q = fract(p / 0.5) - 0.5;
	return length(q) * 0.5 - 0.06;
}

float waves(vec2 p) {
	float y = p.y - 0.08 * sin(6.2831853 * p.x);
	return abs(fract(y / 0.5 + 0.5) - 0.5) * 0.5 - 0.0225;
}

float stripes(vec2 p) {
	float s = (p.x + p.y) * 0.70710678;
	return abs(fract(s / 0.4 + 0.5) - 0.5) * 0.4 - 0.0225;
}

void vertex() {
	board = VERTEX;
}

void fragment() {
	vec2 p = board / square;
	float d = 1.0;
	if (pattern == 1) {
		d = leaves(p);
	} else if (pattern == 2) {
		d = dots(p);
	} else if (pattern == 3) {
		d = waves(p);
	} else if (pattern == 4) {
		d = stripes(p);
	}
	float pixel = max(fwidth(p.x), 1e-5);
	float shown = clamp(0.5 - d / pixel, 0.0, 1.0);
	if (!in_gaps) {
		vec2 outside = max(max(-p, p - map_size), vec2(0.0));
		shown *= clamp((length(outside) - margin) / pixel + 0.5, 0.0, 1.0);
	}
	COLOR = vec4(colour.rgb, colour.a * shown);
}
