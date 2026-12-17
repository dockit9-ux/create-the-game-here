shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

uniform vec4 base_color : source_color = vec4(0.24, 0.28, 0.30, 1.0);
uniform float surface_metallic : hint_range(0.0, 1.0, 0.01) = 0.0;
uniform float surface_roughness : hint_range(0.05, 1.0, 0.01) = 0.78;
uniform float detail_scale : hint_range(0.05, 16.0, 0.05) = 2.8;
uniform float detail_strength : hint_range(0.0, 0.5, 0.01) = 0.12;
uniform float normal_strength : hint_range(0.0, 1.0, 0.01) = 0.28;
uniform float ao_strength : hint_range(0.0, 1.0, 0.01) = 0.22;
uniform vec4 emission_color : source_color = vec4(0.0, 0.0, 0.0, 1.0);
uniform float emission_energy : hint_range(0.0, 8.0, 0.05) = 0.0;

uniform sampler2D albedo_texture : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2D orm_texture : hint_default_white, filter_linear_mipmap, repeat_enable;
uniform sampler2D normal_texture : hint_normal, filter_linear_mipmap, repeat_enable;
uniform bool use_albedo_texture = false;
uniform bool use_orm_texture = false;
uniform bool use_normal_texture = false;

varying vec3 world_position;

float hash22(vec2 point) {
    vec3 p = fract(vec3(point.xyx) * vec3(0.1031, 0.1030, 0.0973));
    p += dot(p, p.yzx + 33.33);
    return fract((p.x + p.y) * p.z);
}

float value_noise(vec2 point) {
    vec2 cell = floor(point);
    vec2 local = fract(point);
    vec2 smooth_local = local * local * (3.0 - 2.0 * local);
    float a = hash22(cell);
    float b = hash22(cell + vec2(1.0, 0.0));
    float c = hash22(cell + vec2(0.0, 1.0));
    float d = hash22(cell + vec2(1.0, 1.0));
    return mix(mix(a, b, smooth_local.x), mix(c, d, smooth_local.x), smooth_local.y);
}

float triplanar_noise(vec3 position, vec3 normal) {
    vec3 weights = pow(abs(normalize(normal)), vec3(4.0));
    weights /= max(weights.x + weights.y + weights.z, 0.0001);
    float x_projection = value_noise(position.yz * detail_scale);
    float y_projection = value_noise(position.xz * detail_scale);
    float z_projection = value_noise(position.xy * detail_scale);
    return x_projection * weights.x +
        y_projection * weights.y +
        z_projection * weights.z;
}

void vertex() {
    world_position = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
    vec3 geometric_normal = normalize(NORMAL);
    float broad_detail = triplanar_noise(world_position, geometric_normal);
    float fine_detail = triplanar_noise(world_position * 3.7 + vec3(13.1, 4.7, 8.3), geometric_normal);

    vec4 sampled_albedo = use_albedo_texture ? texture(albedo_texture, UV) : vec4(1.0);
    vec4 sampled_orm = use_orm_texture ? texture(orm_texture, UV) : vec4(1.0, surface_roughness, surface_metallic, 1.0);

    float procedural_albedo = 0.91 + broad_detail * detail_strength +
        (fine_detail - 0.5) * detail_strength * 0.34;
    ALBEDO = base_color.rgb * sampled_albedo.rgb * procedural_albedo;

    float map_ao = use_orm_texture ? sampled_orm.r : 1.0;
    float map_roughness = use_orm_texture ? sampled_orm.g : surface_roughness;
    float map_metallic = use_orm_texture ? sampled_orm.b : surface_metallic;

    METALLIC = clamp(map_metallic, 0.0, 1.0);
    ROUGHNESS = clamp(map_roughness + (fine_detail - 0.5) * detail_strength * 0.28, 0.05, 1.0);
    AO = clamp(map_ao * (1.0 - (1.0 - broad_detail) * ao_strength * 0.22), 0.55, 1.0);
    AO_LIGHT_AFFECT = 0.58;

    if (use_normal_texture) {
        NORMAL_MAP = texture(normal_texture, UV).rgb;
        NORMAL_MAP_DEPTH = normal_strength;
    } else {
        vec2 gradient = vec2(dFdx(fine_detail), dFdy(fine_detail));
        NORMAL = normalize(NORMAL + vec3(-gradient.x, -gradient.y, 0.0) * normal_strength * 2.8);
    }

    EMISSION = emission_color.rgb * emission_energy;
}
