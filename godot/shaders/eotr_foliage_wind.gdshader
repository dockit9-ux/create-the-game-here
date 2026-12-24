shader_type spatial;
render_mode cull_disabled, diffuse_burley, specular_schlick_ggx;

uniform vec4 base_color : source_color = vec4(0.16, 0.34, 0.11, 1.0);
uniform sampler2D albedo_texture : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2D orm_texture : hint_default_white, filter_linear_mipmap, repeat_enable;
uniform sampler2D normal_texture : hint_normal, filter_linear_mipmap, repeat_enable;
uniform bool use_albedo_texture = false;
uniform bool use_orm_texture = false;
uniform bool use_normal_texture = false;
uniform float normal_strength : hint_range(0.0, 1.0, 0.01) = 0.28;
uniform float foliage_roughness : hint_range(0.2, 1.0, 0.01) = 0.84;
uniform float foliage_metallic : hint_range(0.0, 0.25, 0.01) = 0.0;
uniform float wind_strength : hint_range(0.0, 0.24, 0.002) = 0.055;
uniform float wind_speed : hint_range(0.0, 4.0, 0.01) = 1.25;
uniform float wind_frequency : hint_range(0.0, 2.0, 0.01) = 0.62;
uniform float gust_strength : hint_range(0.0, 1.0, 0.01) = 0.34;
uniform float instance_phase = 0.0;
uniform float foliage_translucency : hint_range(0.0, 0.8, 0.01) = 0.14;

// Set by the active region's bounded weather controller at 6-8 Hz.
// The shader keeps the high-frequency motion on the GPU.
uniform vec3 wind_direction = vec3(0.82, 0.0, 0.35);
uniform vec3 player_world_position = vec3(100000.0, 0.0, 100000.0);
uniform float player_bend_radius : hint_range(0.0, 8.0, 0.1) = 2.8;
uniform float player_bend_strength : hint_range(0.0, 0.4, 0.01) = 0.12;
uniform vec3 camera_world_position = vec3(100000.0, 0.0, 100000.0);
uniform float camera_fade_radius : hint_range(0.0, 4.0, 0.05) = 1.3;
uniform float camera_fade_softness : hint_range(0.05, 4.0, 0.05) = 0.9;
uniform float camera_fade_strength : hint_range(0.0, 1.0, 0.01) = 0.0;
uniform float weather_wetness : hint_range(0.0, 1.0, 0.01) = 0.0;
uniform float weather_snow_coverage : hint_range(0.0, 1.0, 0.01) = 0.0;
uniform float weather_ash_coverage : hint_range(0.0, 1.0, 0.01) = 0.0;

varying float wind_luminance;
varying vec4 foliage_instance_data;
varying vec3 foliage_world_position;

void vertex() {
    vec3 world_position = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
    foliage_instance_data = INSTANCE_CUSTOM;
    float per_instance_phase = foliage_instance_data.x * 6.2831853 + instance_phase;
    float per_instance_bend = mix(0.76, 1.18, clamp(foliage_instance_data.y, 0.0, 1.0));
    float phase = TIME * wind_speed + world_position.x * wind_frequency
        + world_position.z * (wind_frequency * 0.73) + per_instance_phase;

    // Imported Blender leaves/canopies use UV.y as a bend mask with a local-height fallback.
    float uv_mask = clamp(UV.y, 0.0, 1.0);
    float local_mask = clamp((VERTEX.y + 0.55) * 1.15, 0.0, 1.0);
    float bend = max(uv_mask, local_mask * 0.52);

    float broad_gust = sin(phase * 0.48) * 0.5 + 0.5;
    float leaf_flutter = sin(phase * 2.35 + UV.x * 8.0) * gust_strength;
    float sway = sin(phase) * (0.62 + broad_gust * 0.38) + leaf_flutter * 0.24;

    vec3 local_x_axis = normalize(MODEL_MATRIX[0].xyz);
    vec3 local_z_axis = normalize(MODEL_MATRIX[2].xyz);
    vec3 world_wind = normalize(wind_direction);
    vec2 local_wind = vec2(dot(world_wind, local_x_axis), dot(world_wind, local_z_axis));

    vec2 to_player = world_position.xz - player_world_position.xz;
    float player_distance = length(to_player);
    float player_influence = 1.0 - smoothstep(
        0.0, max(player_bend_radius, 0.001), player_distance);
    vec2 away_world = to_player / max(player_distance, 0.001);
    vec3 away_world_3d = vec3(away_world.x, 0.0, away_world.y);
    vec2 local_away = vec2(dot(away_world_3d, local_x_axis), dot(away_world_3d, local_z_axis));
    float player_bend = player_influence * player_bend_strength * bend * per_instance_bend;

    VERTEX.x += local_wind.x * sway * wind_strength * bend * per_instance_bend + local_away.x * player_bend;
    VERTEX.z += local_wind.y * sway * wind_strength * 0.34 * bend * per_instance_bend + local_away.y * player_bend;
    foliage_world_position = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
    wind_luminance = broad_gust * gust_strength;
}

void fragment() {
    vec4 texel = use_albedo_texture ? texture(albedo_texture, UV) : vec4(1.0);
    float instance_tint = mix(0.82, 1.18, clamp(COLOR.r, 0.0, 1.0));
    float instance_saturation = mix(0.94, 1.06, clamp(COLOR.g, 0.0, 1.0));
    vec4 orm = use_orm_texture
        ? texture(orm_texture, UV)
        : vec4(1.0, foliage_roughness, foliage_metallic, 1.0);
    float instance_wetness = clamp(foliage_instance_data.z, 0.0, 1.0);
    float wetness = max(instance_wetness, clamp(weather_wetness, 0.0, 1.0));
    vec3 foliage_color = base_color.rgb * instance_tint;
    foliage_color = mix(vec3(dot(foliage_color, vec3(0.299, 0.587, 0.114))), foliage_color, instance_saturation);
    vec3 world_normal = normalize(mat3(INV_VIEW_MATRIX) * NORMAL);
    float top_surface = smoothstep(-0.12, 0.72, world_normal.y);
    float snow_mask = clamp(weather_snow_coverage, 0.0, 1.0) * top_surface * .82;
    float ash_mask = clamp(weather_ash_coverage, 0.0, 1.0) * .68;
    vec3 weatheredFoliage = foliage_color * texel.rgb * (1.0 - wetness * .085);
    weatheredFoliage = mix(weatheredFoliage, vec3(.76, .84, .93), snow_mask);
    weatheredFoliage = mix(weatheredFoliage, vec3(.24, .225, .20), ash_mask);
    ALBEDO = weatheredFoliage;

    // Fade camera-adjacent foliage when the SpringArm compresses near trees or
    // bushes. The radius/strength are updated by the active region at low Hz.
    float camera_distance = distance(foliage_world_position, camera_world_position);
    float safe_fade_radius = max(camera_fade_radius, 0.0);
    float safe_fade_softness = max(camera_fade_softness, 0.05);
    float camera_fade = smoothstep(
        safe_fade_radius,
        safe_fade_radius + safe_fade_softness,
        camera_distance);
    ALPHA = base_color.a * texel.a *
        mix(1.0, camera_fade, clamp(camera_fade_strength, 0.0, 1.0));
    METALLIC = clamp(orm.b, 0.0, 0.12);
    float weatherRoughness = mix(orm.g, max(0.20, orm.g * 0.46), wetness);
    weatherRoughness = mix(weatherRoughness, .92, snow_mask * .75);
    weatherRoughness = mix(weatherRoughness, .94, ash_mask * .5);
    ROUGHNESS = clamp(weatherRoughness, .30, 1.0);
    AO = clamp(orm.r, 0.55, 1.0);
    AO_LIGHT_AFFECT = 0.42;
    if (use_normal_texture) {
        NORMAL_MAP = texture(normal_texture, UV).rgb;
        NORMAL_MAP_DEPTH = normal_strength;
    }
    SPECULAR = 0.26;
    BACKLIGHT = foliage_color * foliage_translucency;
    EMISSION = foliage_color * wind_luminance * 0.012;
}
