shader_type spatial;
render_mode cull_disabled, diffuse_burley, specular_schlick_ggx;

uniform vec4 cloth_color : source_color = vec4(0.025, 0.16, 0.19, 1.0);
uniform vec4 cloth_accent : source_color = vec4(0.73, 0.84, 0.72, 1.0);
uniform float cloth_roughness : hint_range(0.35, 1.0, 0.01) = 0.88;
uniform float cloth_metallic : hint_range(0.0, 0.3, 0.01) = 0.015;
uniform float wind_strength : hint_range(0.0, 0.18, 0.002) = 0.058;
uniform float wind_speed : hint_range(0.0, 3.0, 0.01) = 0.94;
uniform float wind_frequency : hint_range(0.0, 2.0, 0.01) = 0.54;
uniform float gust_strength : hint_range(0.0, 1.0, 0.01) = 0.38;
uniform vec3 wind_direction = vec3(0.82, 0.0, 0.35);

varying float cloth_fold;
varying float cloth_free_edge;

void vertex() {
    float free_edge = clamp(UV.y, 0.0, 1.0);
    vec3 world_position = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
    vec3 world_wind = normalize(wind_direction);
    vec3 local_x_axis = normalize(MODEL_MATRIX[0].xyz);
    vec3 local_z_axis = normalize(MODEL_MATRIX[2].xyz);
    vec2 local_wind = vec2(
        dot(world_wind, local_x_axis),
        dot(world_wind, local_z_axis));

    float phase = TIME * wind_speed +
        world_position.x * wind_frequency +
        world_position.z * (wind_frequency * 0.73) +
        UV.x * 5.3;
    float broad_gust = sin(phase * 0.48) * 0.5 + 0.5;
    float flutter = sin(phase * 2.25 + UV.x * 13.0) * gust_strength;
    float sway = sin(phase) * (0.62 + broad_gust * 0.38) + flutter * 0.22;

    VERTEX.x += local_wind.x * sway * wind_strength * free_edge;
    VERTEX.z += local_wind.y * sway * wind_strength * 0.36 * free_edge;
    VERTEX.y += sin(phase * 0.73 + UV.x * 4.0) *
        wind_strength * free_edge * (0.12 + gust_strength * 0.12);

    cloth_fold = broad_gust * free_edge;
    cloth_free_edge = free_edge;
}

void fragment() {
    float weave = 0.985 + 0.015 * sin(UV.x * 220.0) * sin(UV.y * 180.0);
    float edge_mask = smoothstep(0.0, 0.055, UV.x) *
        (1.0 - smoothstep(0.945, 1.0, UV.x));
    float panel_seam = 0.97 + 0.03 * sin(UV.x * 48.0 + UV.y * 9.0);
    vec3 pigment = mix(cloth_accent.rgb, cloth_color.rgb, edge_mask);
    pigment *= weave * panel_seam * (0.985 + cloth_fold * 0.035);
    ALBEDO = pigment;
    METALLIC = cloth_metallic;
    ROUGHNESS = clamp(cloth_roughness - cloth_fold * cloth_free_edge * 0.025, 0.35, 1.0);
    SPECULAR = 0.28;
    AO = 0.82;
    EMISSION = cloth_accent.rgb * (1.0 - edge_mask) * 0.018;
}
