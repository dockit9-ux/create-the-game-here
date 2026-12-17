shader_type spatial;
render_mode cull_disabled, diffuse_burley, specular_schlick_ggx;

uniform vec4 deep_water_color : source_color = vec4(0.012, 0.105, 0.19, 1.0);
uniform vec4 shallow_water_color : source_color = vec4(0.035, 0.36, 0.43, 1.0);
uniform vec4 crest_color : source_color = vec4(0.42, 0.78, 0.82, 1.0);
uniform float wave_amplitude : hint_range(0.0, 0.16, 0.002) = 0.045;
uniform float wave_frequency : hint_range(0.05, 2.0, 0.01) = 0.42;
uniform float wave_speed : hint_range(0.0, 3.0, 0.01) = 0.9;
uniform float normal_strength : hint_range(0.0, 1.0, 0.01) = 0.34;
uniform float foam_strength : hint_range(0.0, 1.0, 0.01) = 0.28;
uniform float water_metallic : hint_range(0.0, 1.0, 0.01) = 0.52;
uniform float water_roughness : hint_range(0.02, 0.45, 0.01) = 0.16;

varying vec3 world_position;
varying float vertex_wave;

void vertex() {
    world_position = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;

    float phase = TIME * wave_speed;
    float wave_a = sin(world_position.x * wave_frequency + phase);
    float wave_b = sin(world_position.z * wave_frequency * 1.63 - phase * 0.72);
    float wave_c = sin((world_position.x + world_position.z) * wave_frequency * 0.57 + phase * 0.48);

    vertex_wave = wave_a * 0.52 + wave_b * 0.34 + wave_c * 0.14;
    VERTEX.y += vertex_wave * wave_amplitude;
}

void fragment() {
    float phase = TIME * wave_speed;
    float ripple_a = sin(UV.x * 31.0 + phase * 1.8 + world_position.z * 0.28);
    float ripple_b = cos(UV.y * 27.0 - phase * 1.25 + world_position.x * 0.22);
    vec2 ripple = vec2(ripple_a, ripple_b) * normal_strength * 0.16;

    vec3 animated_normal = normalize(NORMAL + vec3(ripple.x, 0.0, ripple.y));
    NORMAL = animated_normal;

    float facing = clamp(dot(normalize(NORMAL), normalize(VIEW)), 0.0, 1.0);
    float fresnel = pow(1.0 - facing, 4.4);
    float wave_tint = clamp(vertex_wave * 0.22 + ripple_a * 0.045 + 0.48, 0.0, 1.0);
    float crest = smoothstep(0.58, 0.98, abs(vertex_wave + ripple_b * 0.10)) * foam_strength;

    vec3 water = mix(deep_water_color.rgb, shallow_water_color.rgb, wave_tint);
    water = mix(water, shallow_water_color.rgb, fresnel * 0.58);
    water = mix(water, crest_color.rgb, crest * 0.32);

    ALBEDO = water;
    METALLIC = water_metallic;
    ROUGHNESS = water_roughness + (1.0 - foam_strength) * 0.035;
    SPECULAR = 0.82;
    EMISSION = shallow_water_color.rgb * fresnel * 0.075;
}
