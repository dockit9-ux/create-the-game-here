shader_type spatial;
render_mode cull_disabled, diffuse_burley, specular_schlick_ggx;

uniform vec4 cloth_color : source_color = vec4(0.025, 0.16, 0.19, 1.0);
uniform vec4 cloth_accent : source_color = vec4(0.73, 0.84, 0.72, 1.0);
uniform float cloth_roughness : hint_range(0.35, 1.0, 0.01) = 0.82;
uniform float cloth_metallic : hint_range(0.0, 0.3, 0.01) = 0.06;
uniform float wind_strength : hint_range(0.0, 0.18, 0.002) = 0.052;
uniform float wind_speed : hint_range(0.0, 3.0, 0.01) = 0.92;
uniform vec3 wind_direction = vec3(0.82, 0.0, 0.35);

varying float cloth_fold;

void vertex() {
    float free_edge = clamp(UV.y, 0.0, 1.0);
    float phase = TIME * wind_speed + UV.x * 7.2 + UV.y * 3.8;
    float gust = sin(phase) * 0.68 + sin(phase * 0.47 + 1.4) * 0.32;
    float flutter = sin(phase * 2.25 + UV.x * 13.0) * 0.22;
    float amplitude = wind_strength * free_edge * (gust + flutter);
    VERTEX.x += wind_direction.x * amplitude;
    VERTEX.y += wind_direction.z * amplitude * 0.38;
    VERTEX.z += sin(phase * 0.73) * wind_strength * free_edge * 0.14;
    cloth_fold = gust * free_edge;
}

void fragment() {
    float weave = 0.985 + 0.015 * sin(UV.x * 220.0) * sin(UV.y * 180.0);
    float edge_mask = smoothstep(0.0, 0.055, UV.x) *
        (1.0 - smoothstep(0.945, 1.0, UV.x));
    vec3 pigment = mix(cloth_accent.rgb, cloth_color.rgb, edge_mask);
    pigment *= weave * (0.985 + cloth_fold * 0.035);
    ALBEDO = pigment;
    METALLIC = cloth_metallic;
    ROUGHNESS = cloth_roughness;
    SPECULAR = 0.32;
    AO = 0.78;
    EMISSION = cloth_accent.rgb * (1.0 - edge_mask) * 0.025;
}
