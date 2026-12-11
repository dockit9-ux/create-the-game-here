using System;
using UnityEngine;

namespace EchoesOfTheRift.World
{
    [Serializable]
    public sealed class WeatherParticleBinding
    {
        public WorldWeather weather;
        public ParticleSystem particles;
    }

    [DisallowMultipleComponent]
    public sealed class WorldAtmosphereController : MonoBehaviour
    {
        [Header("Day and night")]
        [SerializeField] private Light sun;
        [SerializeField, Range(0f, 1f)] private float timeOfDay = 0.32f;
        [SerializeField, Min(60f)] private float fullDayDurationSeconds = 1200f;
        [SerializeField] private Gradient ambientGradient;
        [SerializeField] private AnimationCurve daylightIntensity = AnimationCurve.EaseInOut(0f, 0.05f, 1f, 1f);

        [Header("Weather")]
        [SerializeField] private WorldWeather currentWeather;
        [SerializeField] private WeatherParticleBinding[] weatherParticles;
        [SerializeField] private Color regionFogColor = new Color(0.24f, 0.31f, 0.32f);
        [SerializeField] private Color regionAmbientColor = new Color(0.24f, 0.30f, 0.28f);
        [SerializeField, Min(0f)] private float regionFogDensity = 0.006f;
        [SerializeField] private float sunYaw = -25f;

        public float TimeOfDay => timeOfDay;
        public WorldWeather CurrentWeather => currentWeather;

        private void Start()
        {
            ApplyWeather(currentWeather);
            UpdateLighting();
        }

        private void Update()
        {
            if (fullDayDurationSeconds > 0f)
                timeOfDay = Mathf.Repeat(timeOfDay + Time.deltaTime / fullDayDurationSeconds, 1f);
            UpdateLighting();
        }

        public void Configure(Light directionalLight, WorldRegionDefinition region, float dayDuration = 1200f)
        {
            sun = directionalLight;
            fullDayDurationSeconds = Mathf.Max(60f, dayDuration);
            ApplyRegion(region);
        }

        public void ApplyRegion(WorldRegionDefinition region)
        {
            if (region == null) return;
            regionFogColor = region.FogColor;
            regionAmbientColor = region.AmbientColor;
            regionFogDensity = region.FogDensity;
            SetWeather(region.DefaultWeather);
            UpdateLighting();
        }

        public void SetTimeOfDay(float normalizedTime)
        {
            timeOfDay = Mathf.Repeat(normalizedTime, 1f);
            UpdateLighting();
        }

        public void ConfigureWeatherParticles(WeatherParticleBinding[] bindings)
        {
            weatherParticles = bindings;
            if (Application.isPlaying) ApplyWeather(currentWeather);
        }

        public void SetWeather(WorldWeather weather)
        {
            currentWeather = weather;
            ApplyWeather(weather);
        }

        private void UpdateLighting()
        {
            float daylight = EvaluateDaylight(timeOfDay);
            if (sun != null)
            {
                float angle = timeOfDay * 360f - 90f;
                sun.transform.rotation = Quaternion.Euler(angle, sunYaw, 0f);
                sun.intensity = Mathf.Lerp(0.04f, 1.25f, Mathf.Clamp01(daylightIntensity.Evaluate(daylight)));
            }

            RenderSettings.ambientLight = ambientGradient != null
                ? Color.Lerp(regionAmbientColor * 0.25f, ambientGradient.Evaluate(timeOfDay), daylight)
                : Color.Lerp(regionAmbientColor * 0.25f, regionAmbientColor, daylight);
        }

        private static float EvaluateDaylight(float normalizedTime)
        {
            // The sun is below the horizon from midnight to dawn and dusk to midnight.
            // At 0.25 the sun is on the horizon, at 0.5 it reaches noon, and at 0.75 it sets.
            float cycleAngle = (Mathf.Repeat(normalizedTime, 1f) - 0.25f) * (2f * Mathf.PI);
            return Mathf.Clamp01(Mathf.Sin(cycleAngle));
        }

        private void ApplyWeather(WorldWeather weather)
        {
            bool fog = weather == WorldWeather.Fog || weather == WorldWeather.Rain ||
                weather == WorldWeather.Storm || weather == WorldWeather.Snow ||
                weather == WorldWeather.Blizzard || weather == WorldWeather.VolcanicAsh ||
                weather == WorldWeather.RiftStorm;

            RenderSettings.fog = fog;
            RenderSettings.fogColor = regionFogColor;
            float factor = weather == WorldWeather.Fog ? 2.4f :
                weather == WorldWeather.Blizzard ? 3.1f :
                weather == WorldWeather.RiftStorm ? 3f :
                weather == WorldWeather.VolcanicAsh ? 2.2f :
                weather == WorldWeather.Storm ? 1.8f : 1f;
            RenderSettings.fogDensity = regionFogDensity * factor;

            if (weatherParticles == null) return;
            for (int index = 0; index < weatherParticles.Length; index++)
            {
                WeatherParticleBinding binding = weatherParticles[index];
                if (binding == null || binding.particles == null) continue;
                bool active = binding.weather == weather &&
                    weather != WorldWeather.Clear && weather != WorldWeather.Fog;
                if (active && !binding.particles.isPlaying) binding.particles.Play();
                else if (!active && binding.particles.isPlaying) binding.particles.Stop();
            }
        }
    }
}