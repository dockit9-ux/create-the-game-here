shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

// Mobile terrain material template. ORM channel contract:
// R = ambient occlusion, G = roughness, B = metallic.
uniform sampler2D albedo_texture : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2D normal_texture : hint_normal, filter_linear_mipmap, repeat_enable;
uniform sampler2D detail_normal_texture : hint_normal, filter_linear_mipmap, repeat_enable;
uniform sampler2D orm_texture : filter_linear_mipmap, repeat_enable;

uniform vec2 uv_scale = vec2(0.08, 0.08);
uniform vec2 detail_uv_scale = vec2(0.32, 0.32);
uniform float triplanar_sharpness : hint_range(1.0, 12.0, 0.5) = 4.0;
uniform float normal_strength : hint_range(0.0, 2.0, 0.05) = 1.0;
uniform float detail_normal_strength : hint_range(0.0, 1.0, 0.01) = 0.2;

varying vec3 world_position;
varying vec3 world_geometric_normal;

vec3 sample_projected_normal(vec2 uv) {
    vec3 base_normal = texture(normal_texture, uv).xyz * 2.0 - 1.0;
    vec3 detail_normal = texture(
        detail_normal_texture, uv * detail_uv_scale / max(uv_scale, vec2(0.0001))
    ).xyz * 2.0 - 1.0;

    base_normal.xy += detail_normal.xy * detail_normal_strength;
    base_normal.z = max(0.05, base_normal.z + (detail_normal.z - 1.0) * detail_normal_strength);
    base_normal.xy *= normal_strength;
    return normalize(base_normal);
}

void vertex() {
    world_position = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
    world_geometric_normal = normalize(MODEL_NORMAL_MATRIX * NORMAL);
}

void fragment() {
    vec3 geometric_normal = normalize(world_geometric_normal);
    vec3 weights = pow(abs(geometric_normal), vec3(triplanar_sharpness));
    weights /= max(dot(weights, vec3(1.0)), 0.0001);

    vec2 uv_x = world_position.zy * uv_scale;
    vec2 uv_y = world_position.xz * uv_scale;
    vec2 uv_z = world_position.xy * uv_scale;

    vec3 albedo_x = texture(albedo_texture, uv_x).rgb;
    vec3 albedo_y = texture(albedo_texture, uv_y).rgb;
    vec3 albedo_z = texture(albedo_texture, uv_z).rgb;
    ALBEDO = albedo_x * weights.x + albedo_y * weights.y + albedo_z * weights.z;

    vec3 orm_x = texture(orm_texture, uv_x).rgb;
    vec3 orm_y = texture(orm_texture, uv_y).rgb;
    vec3 orm_z = texture(orm_texture, uv_z).rgb;
    vec3 orm = orm_x * weights.x + orm_y * weights.y + orm_z * weights.z;

    AO = clamp(orm.r, 0.0, 1.0);
    ROUGHNESS = clamp(orm.g, 0.04, 1.0);
    METALLIC = clamp(orm.b, 0.0, 1.0);

    vec3 tangent_x = sample_projected_normal(uv_x);
    vec3 tangent_y = sample_projected_normal(uv_y);
    vec3 tangent_z = sample_projected_normal(uv_z);

    // Reorient each projected normal into world space before blending.
    vec3 normal_x = vec3(
        tangent_x.z * sign(geometric_normal.x),
        tangent_x.y,
        tangent_x.x
    );
    vec3 normal_y = vec3(
        tangent_y.x,
        tangent_y.z * sign(geometric_normal.y),
        tangent_y.y
    );
    vec3 normal_z = vec3(
        tangent_z.x,
        tangent_z.y,
        tangent_z.z * sign(geometric_normal.z)
    );

    vec3 blended_world_normal = normalize(
        normal_x * weights.x + normal_y * weights.y + normal_z * weights.z
    );
    NORMAL = normalize((VIEW_MATRIX * vec4(blended_world_normal, 0.0)).xyz);
}
