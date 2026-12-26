shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

// Three shared biome surface families are blended in world space. This avoids
// stretched terrain UVs while keeping the shader inside the Godot Mobile renderer.
uniform vec4 base_color : source_color = vec4(0.34, 0.31, 0.25, 1.0);
uniform vec4 rock_tint : source_color = vec4(0.72, 0.70, 0.66, 1.0);
uniform vec4 cover_tint : source_color = vec4(0.52, 0.68, 0.40, 1.0);

uniform sampler2D base_albedo_texture : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2D base_orm_texture : filter_linear_mipmap, repeat_enable;
uniform sampler2D base_normal_texture : hint_normal, filter_linear_mipmap, repeat_enable;
uniform sampler2D rock_albedo_texture : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2D rock_orm_texture : filter_linear_mipmap, repeat_enable;
uniform sampler2D rock_normal_texture : hint_normal, filter_linear_mipmap, repeat_enable;
uniform sampler2D cover_albedo_texture : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2D cover_orm_texture : filter_linear_mipmap, repeat_enable;
uniform sampler2D cover_normal_texture : hint_normal, filter_linear_mipmap, repeat_enable;

uniform float world_uv_scale : hint_range(0.02, 2.0, 0.01) = 0.26;
uniform float detail_scale : hint_range(0.25, 16.0, 0.05) = 1.45;
uniform float detail_strength : hint_range(0.0, 0.5, 0.01) = 0.12;
uniform float normal_strength : hint_range(0.0, 1.0, 0.01) = 0.34;
uniform float detail_normal_strength : hint_range(0.0, 0.5, 0.01) = 0.16;
uniform float surface_metallic : hint_range(0.0, 1.0, 0.01) = 0.0;
uniform float surface_roughness : hint_range(0.05, 1.0, 0.01) = 0.78;
uniform float rock_slope_start : hint_range(0.0, 1.0, 0.01) = 0.30;
uniform float rock_slope_end : hint_range(0.0, 1.0, 0.01) = 0.76;
uniform float cover_strength : hint_range(0.0, 1.0, 0.01) = 0.34;
uniform float cover_noise_scale : hint_range(0.01, 1.0, 0.01) = 0.13;
uniform float surface_wetness : hint_range(0.0, 1.0, 0.01) = 0.08;
uniform float snow_coverage : hint_range(0.0, 1.0, 0.01) = 0.0;
uniform float weather_wetness : hint_range(0.0, 1.0, 0.01) = 0.0;
uniform float weather_snow_coverage : hint_range(0.0, 1.0, 0.01) = 0.0;
uniform float weather_ash_coverage : hint_range(0.0, 1.0, 0.01) = 0.0;
uniform vec4 emission_color : source_color = vec4(0.0, 0.0, 0.0, 1.0);
uniform float emission_energy : hint_range(0.0, 4.0, 0.05) = 0.0;

varying vec3 terrain_world_position;

float hash21(vec2 point) {
    vec3 p = fract(vec3(point.xyx) * vec3(0.1031, 0.1030, 0.0973));
    p += dot(p, p.yzx + 33.33);
    return fract((p.x + p.y) * p.z);
}

float value_noise(vec2 point) {
    vec2 cell = floor(point);
    vec2 local = fract(point);
    vec2 blend = local * local * (3.0 - 2.0 * local);
    float a = hash21(cell);
    float b = hash21(cell + vec2(1.0, 0.0));
    float c = hash21(cell + vec2(0.0, 1.0));
    float d = hash21(cell + vec2(1.0, 1.0));
    return mix(mix(a, b, blend.x), mix(c, d, blend.x), blend.y);
}

void vertex() {
    terrain_world_position = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
    vec3 world_normal = normalize(mat3(INV_VIEW_MATRIX) * NORMAL);
    float slope = 1.0 - clamp(abs(world_normal.y), 0.0, 1.0);

    float macro_noise = value_noise(
        terrain_world_position.xz * cover_noise_scale);
    float micro_noise = value_noise(
        terrain_world_position.xz * (cover_noise_scale * 3.7) + vec2(17.3, 8.1));
    float breakup = mix(macro_noise, micro_noise, 0.34);

    float rock_weight = smoothstep(
        rock_slope_start, max(rock_slope_end, rock_slope_start + 0.02), slope);
    rock_weight = clamp(rock_weight + (macro_noise - 0.5) * 0.16, 0.0, 1.0);

    float cover_weight = (1.0 - rock_weight) *
        clamp((breakup - 0.38) * 2.1, 0.0, 1.0) * cover_strength;
    float snowAmount = max(snow_coverage, weather_snow_coverage);
    float snow_mask = clamp(snowAmount, 0.0, 1.0) * (1.0 - rock_weight) *
        smoothstep(0.24, 0.72, breakup);
    cover_weight = max(cover_weight, snow_mask);

    float base_weight = max(0.0, 1.0 - rock_weight - cover_weight);
    float weight_sum = max(base_weight + rock_weight + cover_weight, 0.001);
    base_weight /= weight_sum;
    rock_weight /= weight_sum;
    cover_weight /= weight_sum;

    vec2 base_uv = terrain_world_position.xz * world_uv_scale;
    vec2 rock_uv = terrain_world_position.xz * (world_uv_scale * 1.31) +
        vec2(4.7, 11.9);
    vec2 cover_uv = terrain_world_position.xz * (world_uv_scale * 0.83) +
        vec2(19.1, 3.7);

    vec3 base_albedo = texture(base_albedo_texture, base_uv).rgb;
    vec3 rock_albedo = texture(rock_albedo_texture, rock_uv).rgb;
    vec3 cover_albedo = texture(cover_albedo_texture, cover_uv).rgb;
    vec3 blended_albedo =
        base_albedo * base_color.rgb * base_weight +
        rock_albedo * rock_tint.rgb * rock_weight +
        cover_albedo * cover_tint.rgb * cover_weight;

    vec3 base_orm = texture(base_orm_texture, base_uv).rgb;
    vec3 rock_orm = texture(rock_orm_texture, rock_uv).rgb;
    vec3 cover_orm = texture(cover_orm_texture, cover_uv).rgb;
    vec3 blended_orm =
        base_orm * base_weight +
        rock_orm * rock_weight +
        cover_orm * cover_weight;

    // The imported tangent-space normal maps share the authored terrain UV basis.
    // World-space albedo/ORM mapping remains independent of the source UV density.
    vec3 base_normal = normalize(
        texture(base_normal_texture, UV * detail_scale).rgb * 2.0 - 1.0);
    vec3 rock_normal = normalize(
        texture(rock_normal_texture, UV * detail_scale * 1.17).rgb * 2.0 - 1.0);
    vec3 cover_normal = normalize(
        texture(cover_normal_texture, UV * detail_scale * 0.91).rgb * 2.0 - 1.0);
    vec3 blended_normal = normalize(
        base_normal * base_weight +
        rock_normal * rock_weight +
        cover_normal * cover_weight);

    float wetness = clamp(max(surface_wetness, weather_wetness), 0.0, 1.0) *
        (0.72 + 0.28 * micro_noise);
    float ash_mask = clamp(weather_ash_coverage, 0.0, 1.0) *
        (0.76 + macro_noise * 0.24);
    vec3 weatheredAlbedo = blended_albedo *
        (1.0 - wetness * 0.13) *
        (0.94 + (macro_noise - 0.5) * detail_strength);
    weatheredAlbedo = mix(weatheredAlbedo, vec3(.72, .79, .88), snow_mask * .84);
    weatheredAlbedo = mix(weatheredAlbedo, vec3(.22, .205, .19), ash_mask * .82);
    ALBEDO = weatheredAlbedo;
    METALLIC = clamp(mix(surface_metallic, blended_orm.b, 0.82), 0.0, 1.0);
    float material_roughness = mix(surface_roughness, blended_orm.g, 0.82);
    float weatherRoughness = mix(material_roughness, min(material_roughness, 0.20), wetness);
    weatherRoughness = mix(weatherRoughness, 0.91, snow_mask * .78);
    weatherRoughness = mix(weatherRoughness, 0.95, ash_mask * .46);
    ROUGHNESS = clamp(weatherRoughness, 0.055, 1.0);
    AO = clamp(blended_orm.r * (0.96 - (1.0 - macro_noise) * 0.08), 0.5, 1.0);
    AO_LIGHT_AFFECT = 0.62;
    NORMAL_MAP = blended_normal * 0.5 + 0.5;
    NORMAL_MAP_DEPTH = clamp(normal_strength + detail_normal_strength * (macro_noise - 0.5), 0.0, 1.0);
    EMISSION = emission_color.rgb * emission_energy;
}
