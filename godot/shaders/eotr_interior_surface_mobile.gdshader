shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx, cull_back;

uniform sampler2D albedo_texture : source_color, repeat_enable, filter_linear_mipmap;
uniform sampler2D normal_texture : hint_normal, repeat_enable, filter_linear_mipmap;
uniform sampler2D orm_texture : repeat_enable, filter_linear_mipmap;
uniform vec4 base_tint : source_color = vec4(1.0, 1.0, 1.0, 1.0);
uniform float uv_scale : hint_range(0.1, 12.0, 0.1) = 2.5;
uniform float normal_strength : hint_range(0.0, 2.0, 0.05) = 0.75;
uniform float emission_strength : hint_range(0.0, 1.0, 0.01) = 0.0;
uniform vec3 emission_color : source_color = vec3(0.0);
uniform sampler2D baked_lightmap_texture : source_color, filter_linear_mipmap, repeat_disable;
uniform vec3 baked_interior_world_origin = vec3(0.0);
uniform vec4 baked_light_bounds = vec4(-7.0, -6.0, 1.0 / 14.0, 1.0 / 12.0);
uniform float baked_light_strength : hint_range(0.0, 1.0, 0.01) = 0.0;
uniform bool use_baked_lightmap = false;

varying vec3 interior_world_position;

void vertex() {
    interior_world_position = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
    vec2 material_uv = UV * uv_scale;
    vec3 albedo_sample = texture(albedo_texture, material_uv).rgb;
    vec3 normal_sample = texture(normal_texture, material_uv).rgb;
    vec3 orm = texture(orm_texture, material_uv).rgb;

    ALBEDO = albedo_sample * base_tint.rgb;
    if (use_baked_lightmap) {
        // The static room bake is sampled in interior-local world coordinates;
        // this works for floor, ceiling, wall and corridor BoxMesh surfaces.
        vec3 interior_local = interior_world_position - baked_interior_world_origin;
        vec2 baked_uv = (interior_local.xz - baked_light_bounds.xy) *
            baked_light_bounds.zw;
        vec3 baked_light = texture(
            baked_lightmap_texture,
            clamp(baked_uv, vec2(0.002), vec2(0.998))).rgb;
        float vertical_falloff = mix(
            0.86, 1.0, smoothstep(-0.25, 5.9, interior_local.y));
        ALBEDO *= mix(
            vec3(1.0),
            baked_light * vertical_falloff,
            clamp(baked_light_strength, 0.0, 1.0));
    }
    AO = clamp(orm.r, 0.45, 1.0);
    ROUGHNESS = clamp(orm.g, 0.18, 1.0);
    METALLIC = clamp(orm.b, 0.0, 0.65);
    NORMAL_MAP = normal_sample;
    NORMAL_MAP_DEPTH = normal_strength;

    if (emission_strength > 0.0) {
        EMISSION = emission_color * emission_strength;
    }
}
