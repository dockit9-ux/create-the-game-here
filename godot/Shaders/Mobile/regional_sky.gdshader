shader_type sky;
render_mode use_half_res_pass;

uniform vec3 day_zenith : source_color = vec3(0.16, 0.34, 0.58);
uniform vec3 day_horizon : source_color = vec3(0.66, 0.72, 0.78);
uniform vec3 night_zenith : source_color = vec3(0.012, 0.022, 0.065);
uniform vec3 night_horizon : source_color = vec3(0.055, 0.075, 0.12);
uniform vec3 cloud_tint : source_color = vec3(0.78, 0.83, 0.90);
uniform vec3 sun_color : source_color = vec3(1.0, 0.75, 0.48);
uniform vec3 sun_direction = vec3(0.0, 0.35, 0.94);

uniform float day_factor : hint_range(0.0, 1.0, 0.01) = 1.0;
uniform float sun_strength : hint_range(0.0, 2.0, 0.01) = 1.0;
uniform float cloud_coverage : hint_range(0.05, 0.95, 0.01) = 0.72;
uniform float cloud_opacity : hint_range(0.0, 1.0, 0.01) = 0.52;
uniform float cloud_scale : hint_range(0.2, 8.0, 0.1) = 2.25;
uniform vec2 wind_offset = vec2(0.0);

float hash21(vec2 p) {
    p = fract(p * vec2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return fract(p.x * p.y);
}

float noise2(vec2 p) {
    vec2 cell = floor(p);
    vec2 local = fract(p);
    vec2 smooth_local = local * local * (3.0 - 2.0 * local);

    float a = hash21(cell);
    float b = hash21(cell + vec2(1.0, 0.0));
    float c = hash21(cell + vec2(0.0, 1.0));
    float d = hash21(cell + vec2(1.0, 1.0));

    return mix(mix(a, b, smooth_local.x), mix(c, d, smooth_local.x), smooth_local.y);
}

float fbm3(vec2 p) {
    float value = 0.0;
    float amplitude = 0.52;

    for (int octave = 0; octave < 3; octave++) {
        value += noise2(p) * amplitude;
        p = p * 2.03 + vec2(17.1, 9.2);
        amplitude *= 0.48;
    }

    return value;
}

float cloud_layer(vec3 direction, float scale, vec2 offset) {
    float horizon_mask = smoothstep(0.025, 0.30, direction.y);
    vec2 projected = direction.xz / max(direction.y + 0.24, 0.16);
    projected = projected * cloud_scale * scale + offset;

    float broad = fbm3(projected);
    float detail = fbm3(projected * 2.25 + vec2(5.8, -11.4));
    float shape = mix(broad, detail, 0.22);
    float edge = min(cloud_coverage + 0.27, 0.995);
    float density = smoothstep(cloud_coverage, edge, shape);

    return density * horizon_mask * cloud_opacity;
}

vec3 generate_sky_color(vec3 direction) {
    float vertical = smoothstep(-0.12, 0.76, direction.y);
    vec3 zenith = mix(night_zenith, day_zenith, day_factor);
    vec3 horizon = mix(night_horizon, day_horizon, day_factor);
    vec3 sky_color = mix(horizon, zenith, vertical);

    float horizon_scatter = (1.0 - smoothstep(0.02, 0.56, abs(direction.y))) *
        (0.08 + 0.20 * (1.0 - day_factor));
    sky_color += horizon * horizon_scatter;

    vec3 sun_dir = normalize(sun_direction);
    float sun_dot = max(dot(direction, sun_dir), 0.0);
    float sun_disk = pow(sun_dot, 720.0);
    float sun_halo = pow(sun_dot, 22.0) * 0.075;
    sky_color += sun_color * (sun_disk + sun_halo) * sun_strength * day_factor;

    float star_band = smoothstep(0.04, 0.45, direction.y);
    vec2 star_grid = floor(
        direction.xz / max(direction.y + 0.18, 0.18) * 185.0
    );
    float stars = step(0.9975, hash21(star_grid)) * star_band * (1.0 - day_factor);
    sky_color += vec3(0.62, 0.73, 1.0) * stars * 0.72;

    return sky_color;
}

float combined_cloud_alpha(vec3 direction) {
    float low_clouds = cloud_layer(direction, 1.0, wind_offset);
    float high_clouds = cloud_layer(direction, 1.85, wind_offset * 1.37 + vec2(23.0, 8.0)) * 0.42;
    return clamp(1.0 - (1.0 - low_clouds) * (1.0 - high_clouds), 0.0, 1.0);
}

void sky() {
    vec3 direction = normalize(EYEDIR);

    if (AT_HALF_RES_PASS) {
        float cloud_alpha = combined_cloud_alpha(direction);
        vec3 shaded_cloud = cloud_tint * (0.48 + 0.42 * day_factor);
        COLOR = shaded_cloud;
        ALPHA = cloud_alpha;
    } else {
        vec3 base_sky = generate_sky_color(direction);
        COLOR = mix(base_sky, HALF_RES_COLOR.rgb, HALF_RES_COLOR.a);
    }
}
