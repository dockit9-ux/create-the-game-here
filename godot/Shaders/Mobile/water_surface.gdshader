shader_type spatial;
render_mode depth_draw_opaque, diffuse_burley, specular_schlick_ggx;

// The default path deliberately avoids SCREEN_TEXTURE copies and screen-space
// reflections. Use ReflectionProbe nodes for local reflections on Android Mobile.
uniform sampler2D depth_texture : hint_depth_texture, filter_nearest;

uniform vec4 shallow_color : source_color = vec4(0.12, 0.48, 0.58, 1.0);
uniform vec4 deep_color : source_color = vec4(0.012, 0.075, 0.16, 1.0);
uniform vec4 foam_color : source_color = vec4(0.72, 0.88, 0.86, 1.0);

uniform float depth_absorption : hint_range(0.001, 1.0, 0.001) = 0.16;
uniform float foam_start : hint_range(0.0, 2.0, 0.01) = 0.12;
uniform float foam_end : hint_range(0.01, 4.0, 0.01) = 0.72;
uniform float wave_scale : hint_range(0.1, 12.0, 0.1) = 2.8;
uniform float wave_speed : hint_range(0.0, 3.0, 0.01) = 0.42;
uniform float normal_strength : hint_range(0.0, 0.2, 0.001) = 0.035;
uniform float foam_motion : hint_range(0.0, 4.0, 0.01) = 0.8;

varying vec3 water_view_position;

void vertex() {
    water_view_position = (MODELVIEW_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

float get_scene_thickness(vec2 screen_uv, mat4 inverse_projection) {
    float depth_sample = texture(depth_texture, screen_uv).r;
    vec4 scene_view = inverse_projection * vec4(
        screen_uv * 2.0 - 1.0,
        depth_sample,
        1.0
    );
    scene_view.xyz /= max(abs(scene_view.w), 0.0001);

    float floor_depth = abs(scene_view.z);
    float surface_depth = abs(water_view_position.z);
    return max(0.0, floor_depth - surface_depth);
}

void fragment() {
    float thickness = get_scene_thickness(SCREEN_UV, INV_PROJECTION_MATRIX);
    float absorption = 1.0 - exp(-thickness * depth_absorption);

    float phase_a = (UV.x + UV.y * 0.63) * wave_scale + TIME * wave_speed;
    float phase_b = (UV.y - UV.x * 0.47) * wave_scale * 0.73 - TIME * wave_speed * 0.81;
    vec2 wave_normal = vec2(sin(phase_a), cos(phase_b));
    NORMAL = normalize(NORMAL + vec3(wave_normal.x, 0.0, wave_normal.y) * normal_strength);

    float shore_foam = 1.0 - smoothstep(foam_start, foam_end, thickness);
    float moving_foam = 0.5 + 0.5 * sin((UV.x + UV.y) * wave_scale * 1.9 + TIME * foam_motion);
    float foam = clamp(shore_foam * (0.58 + moving_foam * 0.42), 0.0, 1.0);

    vec3 absorbed_water = mix(shallow_color.rgb, deep_color.rgb, absorption);
    ALBEDO = mix(absorbed_water, foam_color.rgb, foam);
    ROUGHNESS = mix(0.13, 0.42, foam);
    METALLIC = 0.0;
    SPECULAR = 0.82;
}
