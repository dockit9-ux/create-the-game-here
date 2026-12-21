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

void fragment() {
    vec2 material_uv = UV * uv_scale;
    vec3 albedo_sample = texture(albedo_texture, material_uv).rgb;
    vec3 normal_sample = texture(normal_texture, material_uv).rgb;
    vec3 orm = texture(orm_texture, material_uv).rgb;

    ALBEDO = albedo_sample * base_tint.rgb;
    AO = clamp(orm.r, 0.45, 1.0);
    ROUGHNESS = clamp(orm.g, 0.18, 1.0);
    METALLIC = clamp(orm.b, 0.0, 0.65);
    NORMAL_MAP = normal_sample;
    NORMAL_MAP_DEPTH = normal_strength;

    if (emission_strength > 0.0) {
        EMISSION = emission_color * emission_strength;
    }
}
