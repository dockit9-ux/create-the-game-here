shader_type spatial;
render_mode unshaded, cull_disabled, blend_add, depth_draw_never;

uniform vec4 portal_color : source_color = vec4(0.15, 0.72, 1.0, 0.88);
uniform float flow_speed : hint_range(0.1, 4.0, 0.05) = 1.35;
uniform float glow_strength : hint_range(0.2, 4.0, 0.05) = 1.8;

void fragment() {
    vec2 centered = UV * 2.0 - vec2(1.0);
    centered.x *= 0.76;

    float radius = length(centered);
    float angle = atan(centered.y, centered.x);
    float spiral = sin(angle * 5.0 - TIME * flow_speed + radius * 23.0);
    float secondary = sin(angle * 9.0 + TIME * flow_speed * 0.72 - radius * 35.0);
    float radial = sin(radius * 48.0 - TIME * flow_speed * 2.25 + spiral * 1.3);
    float edge = 1.0 - smoothstep(0.82, 1.02, radius);
    float core = 1.0 - smoothstep(0.0, 0.76, radius);
    float filaments = 0.5 + 0.28 * spiral + 0.16 * secondary + 0.10 * radial;
    float brightness = clamp(0.24 + core * 0.34 + filaments * 0.55, 0.08, 1.25);

    vec3 deep = portal_color.rgb * 0.38;
    vec3 bright = mix(portal_color.rgb, vec3(0.82, 0.96, 1.0), clamp(filaments, 0.0, 1.0) * 0.42);
    vec3 energy = mix(deep, bright, clamp(0.28 + filaments * 0.7, 0.0, 1.0));

    ALBEDO = energy * brightness;
    EMISSION = energy * (glow_strength * (0.36 + core * 0.42 + abs(spiral) * 0.18));
    ALPHA = edge * portal_color.a * clamp(0.54 + filaments * 0.34, 0.0, 0.92);
}
