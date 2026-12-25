shader_type spatial;
render_mode cull_disabled, diffuse_burley, specular_schlick_ggx;

uniform vec4 deep_water_color : source_color = vec4(0.012, 0.105, 0.19, 1.0);
uniform vec4 shallow_water_color : source_color = vec4(0.035, 0.36, 0.43, 1.0);
uniform vec4 crest_color : source_color = vec4(0.42, 0.78, 0.82, 1.0);

uniform float wave_amplitude : hint_range(0.0, 0.16, 0.002) = 0.045;
uniform float wave_frequency : hint_range(0.05, 2.0, 0.01) = 0.42;
uniform float wave_speed : hint_range(0.0, 3.0, 0.01) = 0.9;
uniform float weather_disturbance : hint_range(0.0, 1.0, 0.01) = 0.0;
uniform vec2 current_direction = vec2(0.82, 0.35);

uniform float normal_strength : hint_range(0.0, 1.0, 0.01) = 0.34;
uniform float foam_strength : hint_range(0.0, 1.0, 0.01) = 0.38;
uniform float shore_foam_distance : hint_range(0.05, 5.0, 0.05) = 1.45;
uniform float water_opacity : hint_range(0.75, 1.0, 0.005) = 0.955;

// Water is a dielectric: keep metallic near zero and let environment probes
// supply the mobile specular reflection response.
uniform float water_metallic : hint_range(0.0, 0.08, 0.005) = 0.0;
uniform float water_roughness : hint_range(0.02, 0.45, 0.01) = 0.095;

// One depth sample drives absorption and shoreline foam. Screen refraction
// remains a bounded approximation; no costly ray-marching is used.
uniform sampler2D scene_depth_texture : hint_depth_texture, repeat_disable, filter_nearest;
uniform sampler2D scene_color_texture : hint_screen_texture, repeat_disable, filter_linear_mipmap;
uniform float depth_absorption_density : hint_range(0.01, 2.0, 0.01) = 0.32;
uniform float refraction_strength : hint_range(0.0, 0.35, 0.005) = 0.09;
uniform float refraction_depth_scale : hint_range(0.01, 2.0, 0.01) = 0.55;

varying vec3 world_position;
varying float vertex_wave;

void vertex() {
    world_position = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
    vec2 flow = normalize(current_direction);
    float disturbance = clamp(weather_disturbance, 0.0, 1.0);
    float phase = TIME * wave_speed * (1.0 + disturbance * 0.42);
    float along_flow = dot(world_position.xz, flow);
    float across_flow = dot(world_position.xz, vec2(-flow.y, flow.x));

    float wave_a = sin(along_flow * wave_frequency + phase);
    float wave_b = sin(across_flow * wave_frequency * 1.63 - phase * 0.72);
    float wave_c = sin((along_flow + across_flow * 0.57) * wave_frequency * 0.57 + phase * 0.48);

    vertex_wave = wave_a * 0.52 + wave_b * 0.34 + wave_c * 0.14;
    VERTEX.y += vertex_wave * wave_amplitude * (1.0 + disturbance * 0.62);
}

void fragment() {
    float disturbance = clamp(weather_disturbance, 0.0, 1.0);
    float phase = TIME * wave_speed * (1.0 + disturbance * 0.42);
    float ripple_a = sin(UV.x * 31.0 + phase * 1.8 + world_position.z * 0.28);
    float ripple_b = cos(UV.y * 27.0 - phase * 1.25 + world_position.x * 0.22);
    vec2 ripple = vec2(ripple_a, ripple_b) * normal_strength * 0.16;

    NORMAL = normalize(NORMAL + vec3(ripple.x, 0.0, ripple.y));
    float facing = clamp(dot(normalize(NORMAL), normalize(VIEW)), 0.0, 1.0);
    float fresnel = pow(1.0 - facing, 4.4);

    // Transparent water samples opaque seabed/riverbed depth behind the surface.
    float raw_scene_depth = texture(scene_depth_texture, SCREEN_UV).r;
    vec4 scene_view = INV_PROJECTION_MATRIX *
        vec4(SCREEN_UV * 2.0 - 1.0, raw_scene_depth, 1.0);
    float scene_linear_depth = -scene_view.z / max(scene_view.w, 0.0001);
    float water_linear_depth = max(-VERTEX.z, 0.0001);
    float water_thickness = max(scene_linear_depth - water_linear_depth, 0.0);

    // Shallow water is turquoise; deeper water absorbs warm wavelengths.
    float transmission = exp(-water_thickness * depth_absorption_density);
    vec3 absorption_color = mix(deep_water_color.rgb, shallow_water_color.rgb, transmission);

    vec2 refract_offset = ripple * refraction_strength *
        clamp(water_thickness / max(refraction_depth_scale, 0.001), 0.0, 1.0);
    vec2 refract_uv = clamp(
        SCREEN_UV + refract_offset * (vec2(1.0) / VIEWPORT_SIZE) * 28.0,
        vec2(0.001), vec2(0.999));
    vec3 transmitted_scene = textureLod(scene_color_texture, refract_uv, 0.0).rgb;
    float refract_mix = refraction_strength * transmission * 0.42;
    vec3 water = mix(absorption_color, transmitted_scene, refract_mix);

    float shore_mask = 1.0 - smoothstep(
        0.015, max(shore_foam_distance, 0.02), water_thickness);
    float foam_noise = sin(world_position.x * 5.2 + phase * 1.4) *
        cos(world_position.z * 4.4 - phase * 1.1);
    float crest = smoothstep(0.58, 0.98, abs(vertex_wave + ripple_b * 0.10));
    float stormFoam = foam_strength * (1.0 + disturbance * 0.38);
    float shore_foam = shore_mask * smoothstep(-0.35, 0.65, foam_noise) * stormFoam;
    float crest_foam = crest * stormFoam * (0.32 + disturbance * 0.15);
    float foam = clamp(shore_foam + crest_foam, 0.0, 0.82);

    water = mix(water, crest_color.rgb, foam);
    water = mix(water, shallow_water_color.rgb, fresnel * 0.42);

    ALBEDO = water;
    METALLIC = water_metallic;
    ROUGHNESS = clamp(water_roughness + foam * 0.34, 0.025, 0.82);
    SPECULAR = 0.88;
    EMISSION = shallow_water_color.rgb * fresnel * 0.045;
    ALPHA = mix(water_opacity, 1.0, foam);
}
