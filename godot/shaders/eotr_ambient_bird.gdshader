shader_type spatial;
render_mode cull_back, diffuse_burley, specular_schlick_ggx;

uniform vec4 bird_color : source_color = vec4(0.34, 0.66, 0.43, 1.0);
uniform float wing_flap_strength : hint_range(0.02, 0.35, 0.005) = 0.17;
uniform float wing_flap_speed : hint_range(1.0, 9.0, 0.1) = 4.8;
uniform float body_roughness : hint_range(0.35, 1.0, 0.01) = 0.82;
uniform float body_metallic : hint_range(0.0, 0.1, 0.005) = 0.0;

void vertex() {
    float wing_weight = clamp(UV2.x, 0.0, 1.0);
    float side = sign(UV2.y);
    float phase = TIME * wing_flap_speed + INSTANCE_CUSTOM.x * 6.2831853;
    float flap = sin(phase) * wing_flap_strength;
    float recovery = cos(phase) * wing_flap_strength * 0.28;
    VERTEX.y += wing_weight * flap;
    VERTEX.z += wing_weight * recovery;
    VERTEX.x += wing_weight * side * abs(flap) * 0.035;
}

void fragment() {
    ALBEDO = bird_color.rgb * COLOR.rgb;
    ROUGHNESS = body_roughness;
    METALLIC = body_metallic;
    SPECULAR = 0.28;
}
