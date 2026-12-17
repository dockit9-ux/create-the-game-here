shader_type sky;
render_mode use_debanding;

uniform vec4 day_zenith_color : source_color = vec4(0.10, 0.29, 0.55, 1.0);
uniform vec4 day_horizon_color : source_color = vec4(0.63, 0.76, 0.83, 1.0);
uniform vec4 night_zenith_color : source_color = vec4(0.004, 0.009, 0.031, 1.0);
uniform vec4 night_horizon_color : source_color = vec4(0.025, 0.055, 0.105, 1.0);
uniform vec4 twilight_color : source_color = vec4(0.88, 0.30, 0.17, 1.0);
uniform vec4 cloud_color : source_color = vec4(0.78, 0.86, 0.93, 1.0);
uniform vec4 night_cloud_color : source_color = vec4(0.055, 0.085, 0.14, 1.0);

uniform vec3 sun_direction = vec3(0.15, 0.76, 0.63);
uniform float daylight : hint_range(0.0, 1.0, 0.01) = 0.8;
uniform float twilight : hint_range(0.0, 1.0, 0.01) = 0.0;
uniform float cloud_coverage : hint_range(0.0, 1.0, 0.01) = 0.36;
uniform float cloud_opacity : hint_range(0.0, 1.0, 0.01) = 0.54;
uniform float star_intensity : hint_range(0.0, 1.0, 0.01) = 0.0;
uniform float atmosphere_haze : hint_range(0.0, 1.0, 0.01) = 0.42;
uniform float sky_time_phase = 0.0;

float hash21(vec2 point) {
    vec3 p = fract(vec3(point.xyx) * vec3(0.1031, 0.1030, 0.0973));
    p += dot(p, p.yzx + 33.33);
    return fract((p.x + p.y) * p.z);
}

float noise2d(vec2 point) {
    vec2 cell = floor(point);
    vec2 local = fract(point);
    vec2 blend = local * local * (3.0 - 2.0 * local);

    float a = hash21(cell);
    float b = hash21(cell + vec2(1.0, 0.0));
    float c = hash21(cell + vec2(0.0, 1.0));
    float d = hash21(cell + vec2(1.0, 1.0));

    return mix(mix(a, b, blend.x), mix(c, d, blend.x), blend.y);
}

float fbm(vec2 point) {
    float value = 0.0;
    float amplitude = 0.5;
    mat2 rotation = mat2(vec2(0.80, -0.60), vec2(0.60, 0.80));
    for (int octave = 0; octave < 4; octave++) {
        value += noise2d(point) * amplitude;
        point = rotation * point * 2.03 + vec2(17.2, 9.4);
        amplitude *= 0.5;
    }
    return value;
}

void sky() {
    vec3 view_direction = normalize(EYEDIR);
    float elevation = clamp(view_direction.y * 0.5 + 0.5, 0.0, 1.0);
    float horizon_blend = pow(1.0 - abs(view_direction.y), 2.2);
    float upper_blend = pow(max(view_direction.y, 0.0), 0.72);

    vec3 base_zenith = mix(
        night_zenith_color.rgb,
        day_zenith_color.rgb,
        daylight);
    vec3 base_horizon = mix(
        night_horizon_color.rgb,
        day_horizon_color.rgb,
        daylight);
    base_horizon = mix(base_horizon, twilight_color.rgb, twilight * 0.74);

    vec3 sky_color = mix(base_horizon, base_zenith, upper_blend);
    sky_color = mix(sky_color, base_horizon, horizon_blend * atmosphere_haze * 0.22);

    vec3 sun_dir = normalize(sun_direction);
    float sun_alignment = max(dot(view_direction, sun_dir), 0.0);
    float sun_disc = pow(sun_alignment, 1050.0);
    float sun_glow = pow(sun_alignment, 22.0) * (0.25 + daylight * 0.55);
    float horizon_glow = exp(-abs(view_direction.y - sun_dir.y) * 7.5) *
        smoothstep(-0.12, 0.18, sun_dir.y) * twilight;

    sky_color += vec3(1.0, 0.78, 0.55) * (sun_disc * 7.0 + sun_glow * 0.34);
    sky_color += twilight_color.rgb * horizon_glow * 0.40;

    // A scrolling, multi-octave cloud field stays on the sky dome and is cheap
    // enough for the Mobile renderer. Coverage is supplied by regional weather.
    vec2 cloud_uv = view_direction.xz /
        max(0.19, view_direction.y + 0.34);
    cloud_uv = cloud_uv * 1.75 + vec2(TIME * 0.008 + sky_time_phase, TIME * 0.003);
    float cloud_noise = fbm(cloud_uv);
    float cloud_mask = smoothstep(
        0.72 - cloud_coverage * 0.48,
        0.97 - cloud_coverage * 0.20,
        cloud_noise);
    float cloud_horizon_mask = smoothstep(-0.12, 0.04, view_direction.y) *
        (1.0 - smoothstep(0.42, 0.76, view_direction.y));
    float clouds = cloud_mask * cloud_horizon_mask * cloud_opacity;
    vec3 weather_cloud = mix(night_cloud_color.rgb, cloud_color.rgb, daylight);
    sky_color = mix(sky_color, weather_cloud, clouds);

    // Sparse high-altitude stars fade naturally during daylight and twilight.
    vec2 star_uv = vec2(
        atan(view_direction.x, view_direction.z) / 6.2831853 + 0.5,
        asin(clamp(view_direction.y, -1.0, 1.0)) / 3.14159265 + 0.5);
    vec2 star_cell = floor(star_uv * vec2(760.0, 380.0));
    float star_seed = hash21(star_cell);
    float star_core = smoothstep(0.9975, 0.9997, star_seed);
    float star_twinkle = 0.78 + 0.22 * sin(TIME * (1.4 + star_seed * 2.2) + star_seed * 80.0);
    float stars = star_core * star_twinkle * star_intensity *
        smoothstep(-0.03, 0.28, view_direction.y);
    sky_color += vec3(0.64, 0.78, 1.0) * stars * 1.25;

    COLOR = sky_color;
}
