shader_type spatial;
render_mode unshaded, cull_back, depth_draw_never, shadows_disabled;
// A see-through bubble: nearly clear in the middle, so the tank inside stays easy to see, and brighter at its edge.

uniform vec4 color : source_color = vec4(0.25, 0.6, 1.0, 1.0);
uniform float middle_alpha : hint_range(0.0, 1.0) = 0.08;
uniform float edge_alpha : hint_range(0.0, 1.0) = 0.7;
/** Higher makes the bright edge thinner. */
uniform float edge_power = 3.0;
/** How much larger the bubble is at the start of a flash. */
uniform float flash_growth = 0.08;

/** How visible the bubble is. */
instance uniform float strength : hint_range(0.0, 1.0) = 1.0;
/** Lights up the bubble for a moment when it stops a shell. */
instance uniform float flash : hint_range(0.0, 1.0) = 0.0;

void vertex() {
	VERTEX *= 1.0 + flash_growth * flash;
}

void fragment() {
	float edge = pow(1.0 - clamp(dot(normalize(NORMAL), normalize(VIEW)), 0.0, 1.0), edge_power);
	ALBEDO = mix(color.rgb, vec3(1.0), flash * 0.5);
	ALPHA = clamp(mix(middle_alpha, edge_alpha, edge) + flash * 0.25, 0.0, 1.0) * strength;
}
