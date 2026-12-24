shader_type spatial;
// Brick sides with a concrete cap, for upright boxes of any size.
// The pattern follows world position, so it runs on from one block to the next.

uniform sampler2D brick_texture : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D cap_texture : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform vec3 brick_tint : source_color = vec3(1.0);
uniform vec3 cap_tint : source_color = vec3(1.0);
/** Meters covered by one brick image. It has 24 courses, so 2 m gives bricks of about real size. */
uniform float brick_size = 2.0;
/** Meters covered by the width of the concrete image. */
uniform float cap_size = 4.0;
/** Height in meters of the concrete band at the top of the sides. */
uniform float cap_height = 0.2;
/** Part of the concrete image to use, from top to bottom. The rest has dark stains. */
uniform vec2 cap_rows = vec2(0.08, 0.72);
/** How much to even out the large light and dark patches, which would show the repeats on a long wall. */
uniform float evenness : hint_range(0.0, 1.0) = 1.0;

varying vec3 world_position;
varying vec3 world_normal;
varying float above_base;
varying float below_top;

void vertex() {
	world_position = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	world_normal = mat3(MODEL_MATRIX) * NORMAL;
	// Every corner of the box is at plus or minus half the height, so these measure from its ends.
	above_base = abs(VERTEX.y) + VERTEX.y;
	below_top = abs(VERTEX.y) - VERTEX.y;
}

// Divides out the patches found in a small mipmap and leaves the bricks and grain.
// Far away it uses the mipmap that covers a whole pixel, because a finer one would flicker.
vec3 even_out(sampler2D image, vec2 uv, float patch_mipmap) {
	vec2 texels = uv * vec2(textureSize(image, 0));
	float pixel_mipmap = log2(max(length(dFdx(texels)), length(dFdy(texels))));
	vec3 patches = textureLod(image, uv, max(patch_mipmap, pixel_mipmap)).rgb;
	vec3 average = textureLod(image, uv, 10.0).rgb;
	return texture(image, uv).rgb * mix(vec3(1.0), average / max(patches, vec3(0.01)), evenness);
}

// The part of the concrete image in use does not repeat cleanly from top to bottom, so every second copy is mirrored.
vec3 concrete(vec2 meters) {
	float rows = cap_rows.y - cap_rows.x;
	vec2 image = vec2(textureSize(cap_texture, 0));
	vec2 copies = meters / cap_size * vec2(1.0, image.x / (image.y * rows));
	float mirrored = abs(mod(copies.y, 2.0) - 1.0);
	return even_out(cap_texture, vec2(copies.x, cap_rows.x + mirrored * rows), 3.0) * cap_tint;
}

void fragment() {
	vec3 normal = normalize(world_normal);
	float along = dot(world_position.xz, vec2(normal.z, -normal.x));
	bool top = normal.y > 0.5;
	// Both are read for every pixel, because reading inside a branch would pick the wrong mipmap at its edge.
	vec3 cap = concrete(top ? world_position.xz : vec2(along, below_top));
	vec3 brick = even_out(brick_texture, vec2(along, -above_base) / brick_size, 4.0) * brick_tint;
	ALBEDO = top || below_top < cap_height ? cap : brick;
	ROUGHNESS = 1.0;
	SPECULAR = 0.2;
}
