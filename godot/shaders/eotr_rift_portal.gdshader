shader_type spatial;
render_mode blend_add, cull_disabled, depth_draw_never, unshaded;

uniform vec4 portal_color : source_color = vec4(0.19, 0.035, 0.62, 1.0);
uniform vec4 core_color : source_color = vec4(0.68, 0.42, 1.0, 1.0);
uniform vec4 rim_color : source_color = vec4(0.34, 0.07, 1.0, 1.0);
uniform float portal_intensity : hint_range(0.2, 5.0, 0.05) = 2.7;
uniform float vortex_speed : hint_range(0.0, 1.5, 0.01) = 0.31;
uniform float swirl_scale : hint_range(2.0, 14.0, 0.1) = 7.8;
uniform float distortion_strength : hint_range(0.0, 0.2, 0.005) = 0.075;

varying vec2 portal_uv;

float hash21(vec2 point) {
    vec2 p = fract(point * vec2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return fract(p.x * p.y);
}

float value_noise(vec2 point) {
    vec2 cell = floor(point);
    vec2 local = fract(point);
    vec2 smooth_local = local * local * (3.0 - 2.0 * local);
    float a = hash21(cell);
    float b = hash21(cell + vec2(1.0, 0.0));
    float c = hash21(cell + vec2(0.0, 1.0));
    float d = hash21(cell + vec2(1.0, 1.0));
    return mix(mix(a, b, smooth_local.x), mix(c, d, smooth_local.x), smooth_local.y);
}

void vertex() {
    portal_uv = UV;
}

void fragment() {
    vec2 centered = portal_uv * 2.0 - 1.0;
    float radius = length(centered);
    float angle = atan(centered.y, centered.x);
    float time = TIME * vortex_speed;

    float turbulence = value_noise(centered * 4.2 + vec2(time * 0.22, -time * 0.17));
    float twist = angle + (1.0 - radius) * 4.4 - time
        + (turbulence - 0.5) * distortion_strength * 12.0;

    float spiralWave = sin(twist * swirl_scale - radius * 34.0 + turbulence * 2.8);
    float spiral = pow(max(0.0, spiralWave * 0.5 + 0.5), 2.0);
    float filamentWave = sin(twist * 3.0 + turbulence * 5.0 + time * 0.55);
    float filaments = pow(abs(filamentWave), 5.0);
    float edge = 1.0 - smoothstep(0.86, 1.015, radius);
    float rim = exp(-pow((radius - 0.79) * 10.5, 2.0));
    float core = exp(-radius * 4.7);
    float radialCloud = value_noise(centered * 8.0 + vec2(-time * 0.16, time * 0.11));

    vec3 color = mix(portal_color.rgb, core_color.rgb, clamp(core * 0.78 + spiral * 0.28, 0.0, 1.0));
    color = mix(color, rim_color.rgb, clamp(rim * 0.66 + filaments * 0.26, 0.0, 0.92));

    float energy = 0.22 + spiral * 0.46 + filaments * 0.38
        + rim * 0.58 + core * 0.52 + radialCloud * 0.12;
    ALBEDO = color;
    ALPHA = edge * clamp(0.23 + energy * 0.16, 0.0, 0.78);
    EMISSION = color * energy * portal_intensity;
}
