shader_type spatial;
render_mode cull_disabled, depth_draw_opaque, diffuse_burley, specular_schlick_ggx;

uniform sampler2D albedo_texture : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2D normal_texture : hint_normal, filter_linear_mipmap, repeat_enable;
uniform sampler2D detail_normal_texture : hint_normal, filter_linear_mipmap, repeat_enable;
uniform sampler2D orm_texture : filter_linear_mipmap, repeat_enable;
uniform float normal_strength : hint_range(0.0, 2.0, 0.05) = 0.85;
uniform float detail_normal_strength : hint_range(0.0, 1.0, 0.01) = 0.16;
uniform vec3 wind_direction = vec3(0.82, 0.0, 0.42);
uniform float wind_speed : hint_range(0.0, 5.0, 0.01) = 1.15;
uniform float wind_strength : hint_range(0.0, 0.5, 0.005) = 0.075;
uniform float blade_height : hint_range(0.1, 5.0, 0.05) = 1.4;

uniform vec3 player_world_position = vec3(0.0);
uniform float player_bend_radius : hint_range(0.1, 8.0, 0.1) = 2.2;
uniform float player_bend_strength : hint_range(0.0, 1.5, 0.01) = 0.34;
uniform float player_bend_enabled = 0.0;

void vertex() {
    vec3 world_position = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
    float height_mask = smoothstep(0.0, max(blade_height, 0.001), max(VERTEX.y, 0.0));

    vec2 wind_axis = normalize(wind_direction.xz + vec2(0.0001));
    float wind_phase = dot(world_position.xz, wind_axis) * 0.19 + TIME * wind_speed;
    vec2 wind_offset = wind_axis * sin(wind_phase) * wind_strength * height_mask;

    vec2 player_offset = vec2(0.0);
    if (player_bend_enabled > 0.5) {
        vec2 away_from_player = world_position.xz - player_world_position.xz;
        float distance_to_player = length(away_from_player);
        float influence = 1.0 - smoothstep(
            0.0,
            max(player_bend_radius, 0.001),
            distance_to_player
        );
        vec2 away_direction = normalize(away_from_player + vec2(0.0001));
        player_offset = away_direction * influence * player_bend_strength * height_mask;
    }

    vec3 world_displacement = vec3(wind_offset.x + player_offset.x, 0.0,
        wind_offset.y + player_offset.y);
    VERTEX += (inverse(MODEL_MATRIX) * vec4(world_displacement, 0.0)).xyz;
}

void fragment() {
    vec4 surface = texture(albedo_texture, UV) * COLOR;
    ALBEDO = surface.rgb;
    ALPHA = surface.a;
    ALPHA_SCISSOR_THRESHOLD = 0.42;

    vec3 base_normal = texture(normal_texture, UV).xyz * 2.0 - 1.0;
    vec3 detail_normal = texture(detail_normal_texture, UV * 2.4).xyz * 2.0 - 1.0;
    base_normal.xy += detail_normal.xy * detail_normal_strength;
    base_normal.xy *= normal_strength;
    NORMAL_MAP = normalize(base_normal) * 0.5 + 0.5;

    vec3 orm = texture(orm_texture, UV).rgb;
    AO = clamp(orm.r, 0.0, 1.0);
    ROUGHNESS = clamp(orm.g, 0.48, 1.0);
    METALLIC = clamp(orm.b, 0.0, 0.12);
}
