shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

uniform vec4 base_color : source_color = vec4(0.24, 0.29, 0.34, 1.0);
uniform float surface_metallic : hint_range(0.0, 1.0, 0.01) = 0.0;
uniform float surface_roughness : hint_range(0.05, 1.0, 0.01) = 0.48;
uniform float detail_scale : hint_range(0.05, 24.0, 0.05) = 5.0;
uniform float detail_strength : hint_range(0.0, 0.5, 0.01) = 0.08;
uniform float normal_strength : hint_range(0.0, 1.0, 0.01) = 0.28;
uniform vec4 backlight_color : source_color = vec4(0.82, 0.36, 0.25, 1.0);
uniform float backlight_strength : hint_range(0.0, 1.0, 0.01) = 0.0;
uniform float rim_strength : hint_range(0.0, 1.0, 0.01) = 0.12;
uniform float rim_tint : hint_range(0.0, 1.0, 0.01) = 0.78;
uniform vec4 form_tint : source_color = vec4(1.0, 1.0, 1.0, 1.0);
uniform float form_tint_strength : hint_range(0.0, 0.2, 0.005) = 0.0;
uniform vec4 form_accent_color : source_color = vec4(0.0, 0.8, 0.9, 1.0);
uniform float form_accent_strength : hint_range(0.0, 0.7, 0.01) = 0.0;
uniform float form_accent_emission : hint_range(0.0, 0.5, 0.01) = 0.0;
uniform vec4 emission_color : source_color = vec4(0.0, 0.0, 0.0, 1.0);
uniform float emission_strength : hint_range(0.0, 10.0, 0.05) = 0.0;
uniform float emission_pulse : hint_range(0.0, 1.0, 0.01) = 0.0;
uniform float pulse_speed : hint_range(0.1, 8.0, 0.05) = 1.7;
uniform float instance_phase = 0.0;
// Optional per-vertex colour channels are reserved for added articulated armour
// detail meshes. Existing imported FBX surfaces keep their original appearance.
uniform float vertex_tint_strength : hint_range(0.0, 1.0, 0.01) = 0.0;
uniform float vertex_emission_strength : hint_range(0.0, 1.0, 0.01) = 0.0;

uniform sampler2D albedo_texture : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2D orm_texture : hint_default_white, filter_linear_mipmap, repeat_enable;
uniform sampler2D normal_texture : hint_normal, filter_linear_mipmap, repeat_enable;
uniform bool use_albedo_texture = false;
uniform bool use_orm_texture = false;
uniform bool use_normal_texture = false;

varying vec3 local_position;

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

void vertex() {
    local_position = VERTEX;
}

void fragment() {
    vec4 albedo_texel = use_albedo_texture ? texture(albedo_texture, UV) : vec4(1.0);
    vec4 orm = use_orm_texture ? texture(orm_texture, UV) : vec4(1.0, surface_roughness, surface_metallic, 1.0);

    float micro = value_noise(local_position.xy * detail_scale + UV * 7.0);
    float grain = (micro - 0.5) * detail_strength;
    vec3 authored_tint = mix(
        vec3(1.0), form_tint.rgb, clamp(form_tint_strength, 0.0, 0.2));
    vec3 vertex_tint = mix(
        vec3(1.0), COLOR.rgb, clamp(vertex_tint_strength, 0.0, 1.0));
    ALBEDO = base_color.rgb * authored_tint * albedo_texel.rgb *
        (0.96 + grain) * vertex_tint;

    METALLIC = clamp(orm.b, 0.0, 1.0);
    ROUGHNESS = clamp(orm.g + grain * 0.16, 0.05, 1.0);
    AO = clamp(orm.r, 0.55, 1.0);
    AO_LIGHT_AFFECT = 0.52;
    SPECULAR = 0.58;

    if (use_normal_texture) {
        NORMAL_MAP = texture(normal_texture, UV).rgb;
        NORMAL_MAP_DEPTH = normal_strength;
    }

    // BACKLIGHT is the Mobile-safe approximation for skin translucency.
    // True SSS is unavailable in the Godot Mobile renderer.
    BACKLIGHT = backlight_color.rgb * backlight_strength;
    RIM = rim_strength;
    RIM_TINT = rim_tint;

    float pulse = 1.0 + sin(TIME * pulse_speed + instance_phase) * emission_pulse;
    float facing = clamp(dot(normalize(NORMAL), normalize(VIEW)), 0.0, 1.0);
    float energy_edge = pow(1.0 - facing, 3.0);
    float form_edge = pow(1.0 - facing, 2.25);
    float accent_mask = clamp(form_edge * form_accent_strength, 0.0, 0.42);
    ALBEDO = mix(ALBEDO, form_accent_color.rgb, accent_mask * 0.24);
    EMISSION = emission_color.rgb *
        (emission_strength * pulse + energy_edge * emission_pulse * 0.16) +
        form_accent_color.rgb * (energy_edge * form_accent_emission) +
        COLOR.rgb * (clamp(COLOR.a, 0.0, 1.0) * vertex_emission_strength);
}
