shader_type spatial;
render_mode cull_disabled, diffuse_burley, specular_schlick_ggx;

uniform vec4 base_color : source_color = vec4(0.16, 0.34, 0.11, 1.0);
uniform sampler2D albedo_texture : source_color, filter_linear_mipmap, repeat_enable;
uniform bool use_albedo_texture = false;
uniform float foliage_roughness : hint_range(0.2, 1.0, 0.01) = 0.84;
uniform float foliage_metallic : hint_range(0.0, 0.25, 0.01) = 0.0;
uniform float wind_strength : hint_range(0.0, 0.24, 0.002) = 0.055;
uniform float wind_speed : hint_range(0.0, 4.0, 0.01) = 1.25;
uniform float wind_frequency : hint_range(0.0, 2.0, 0.01) = 0.62;
uniform float gust_strength : hint_range(0.0, 1.0, 0.01) = 0.34;
uniform float instance_phase = 0.0;

varying float wind_luminance;

void vertex() {
    vec3 world_position = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
    float phase = TIME * wind_speed + world_position.x * wind_frequency
        + world_position.z * (wind_frequency * 0.73) + instance_phase;

    // Imported Blender leaves/canopies are separate mesh islands. UV.y is used
    // as a soft bend mask where present, with a local-height fallback for unwrapped meshes.
    float uv_mask = clamp(UV.y, 0.0, 1.0);
    float local_mask = clamp((VERTEX.y + 0.55) * 1.15, 0.0, 1.0);
    float bend = max(uv_mask, local_mask * 0.52);

    float broad_gust = sin(phase * 0.48) * 0.5 + 0.5;
    float leaf_flutter = sin(phase * 2.35 + UV.x * 8.0) * gust_strength;
    float sway = sin(phase) * (0.62 + broad_gust * 0.38) + leaf_flutter * 0.24;

    VERTEX.x += sway * wind_strength * bend;
    VERTEX.z += cos(phase * 0.83 + UV.x * 2.4) * wind_strength * 0.34 * bend;
    wind_luminance = broad_gust * gust_strength;
}

void fragment() {
    vec4 texel = use_albedo_texture ? texture(albedo_texture, UV) : vec4(1.0);
    ALBEDO = base_color.rgb * texel.rgb;
    ALPHA = base_color.a * texel.a;
    METALLIC = foliage_metallic;
    ROUGHNESS = foliage_roughness;
    SPECULAR = 0.26;
    EMISSION = base_color.rgb * wind_luminance * 0.012;
}
