using System.Collections.Generic;
using UnityEngine;

namespace EchoesOfTheRift.UI
{
    [DisallowMultipleComponent]
    public sealed class MainMenuBackdropController : MonoBehaviour
    {
        [SerializeField] private Vector3 portalPosition = new Vector3(2.6f, 2.25f, 5.7f);
        [SerializeField, Min(0f)] private float rotationDegreesPerSecond = 5.5f;
        [SerializeField, Min(0f)] private float pulseSpeed = 1.2f;

        private Transform portalRoot;
        private float cinematicIntensity = 1f;
        public Transform PortalRoot => portalRoot;

        public void ConfigurePortalPosition(Vector3 position)
        {
            portalPosition = position;
        }

        public void SetCinematicIntensity(float multiplier)
        {
            cinematicIntensity = Mathf.Clamp(multiplier, 0.3f, 1.8f);
        }
        private readonly List<Renderer> portalRenderers = new List<Renderer>(20);
        private readonly MaterialPropertyBlock propertyBlock = new MaterialPropertyBlock();
        private Material portalMaterial;
        private Material stoneMaterial;
        private Material groundMaterial;

        private void Start()
        {
            BuildBackdrop();
        }

        private void Update()
        {
            if (portalRoot == null) return;
            portalRoot.Rotate(Vector3.forward, rotationDegreesPerSecond * Time.deltaTime, Space.Self);
            float pulse = (0.55f + Mathf.Sin(Time.time * pulseSpeed) * 0.22f) * cinematicIntensity;
            Color emission = new Color(0.08f, 0.72f, 1f) * pulse;
            for (int index = 0; index < portalRenderers.Count; index++)
            {
                Renderer renderer = portalRenderers[index];
                if (renderer == null) continue;
                renderer.GetPropertyBlock(propertyBlock);
                propertyBlock.SetColor("_EmissionColor", emission);
                renderer.SetPropertyBlock(propertyBlock);
            }
        }

        private void BuildBackdrop()
        {
            portalMaterial = CreateMaterial(new Color(0.08f, 0.15f, 0.28f), new Color(0.04f, 0.42f, 0.8f));
            stoneMaterial = CreateMaterial(new Color(0.12f, 0.16f, 0.22f), Color.black);
            groundMaterial = CreateMaterial(new Color(0.045f, 0.065f, 0.09f), Color.black);

            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Main Menu Rift Shrine Ground";
            ground.transform.position = new Vector3(0f, -0.08f, 4f);
            ground.transform.localScale = new Vector3(5f, 1f, 5f);
            ApplyMaterialAndRemoveCollider(ground, groundMaterial);

            GameObject dais = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            dais.name = "Hero Presentation Dais";
            dais.transform.position = new Vector3(2.55f, 0.12f, 4.2f);
            dais.transform.localScale = new Vector3(1.45f, 0.16f, 1.45f);
            ApplyMaterialAndRemoveCollider(dais, stoneMaterial);

            portalRoot = new GameObject("Rotating Rift Portal").transform;
            portalRoot.position = portalPosition;

            GameObject core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            core.name = "Rift Portal Core";
            core.transform.SetParent(portalRoot, false);
            core.transform.localPosition = Vector3.zero;
            core.transform.localScale = new Vector3(2.25f, 2.75f, 0.16f);
            ApplyMaterialAndRemoveCollider(core, portalMaterial);

            const int segmentCount = 18;
            const float horizontalRadius = 1.42f;
            const float verticalRadius = 1.72f;
            for (int index = 0; index < segmentCount; index++)
            {
                float angle = index / (float)segmentCount * Mathf.PI * 2f;
                Vector3 position = new Vector3(
                    Mathf.Cos(angle) * horizontalRadius,
                    Mathf.Sin(angle) * verticalRadius,
                    0f);
                GameObject segment = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                segment.name = "Rift Ring Segment " + (index + 1);
                segment.transform.SetParent(portalRoot, false);
                segment.transform.localPosition = position;
                segment.transform.localScale = new Vector3(0.25f, 0.25f, 0.16f);
                ApplyMaterialAndRemoveCollider(segment, portalMaterial);
                Renderer renderer = segment.GetComponent<Renderer>();
                if (renderer != null) portalRenderers.Add(renderer);
            }

            CreatePillar(new Vector3(-4.4f, 1.35f, 6.1f), new Vector3(0.55f, 1.35f, 0.55f));
            CreatePillar(new Vector3(5.4f, 1.7f, 7.5f), new Vector3(0.7f, 1.7f, 0.7f));
            CreateFloatingShard(new Vector3(-2.2f, 2.2f, 4.5f), new Vector3(0.28f, 0.58f, 0.22f));
            CreateFloatingShard(new Vector3(4.8f, 3.3f, 4.3f), new Vector3(0.22f, 0.42f, 0.18f));

            GameObject portalLightObject = new GameObject("Rift Portal Light");
            portalLightObject.transform.position = portalPosition + new Vector3(0f, 0f, -0.6f);
            Light portalLight = portalLightObject.AddComponent<Light>();
            portalLight.type = LightType.Point;
            portalLight.color = new Color(0.1f, 0.5f, 1f);
            portalLight.intensity = 2.1f;
            portalLight.range = 10f;

            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(0.055f, 0.075f, 0.13f);
            RenderSettings.fogDensity = 0.012f;
            RenderSettings.ambientLight = new Color(0.16f, 0.20f, 0.31f);
        }

        private void CreatePillar(Vector3 position, Vector3 scale)
        {
            GameObject pillar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pillar.name = "Ancient Rift Shrine Pillar";
            pillar.transform.position = position;
            pillar.transform.localScale = scale;
            ApplyMaterialAndRemoveCollider(pillar, stoneMaterial);
        }

        private void CreateFloatingShard(Vector3 position, Vector3 scale)
        {
            GameObject shard = GameObject.CreatePrimitive(PrimitiveType.Cube);
            shard.name = "Floating Rift Shard";
            shard.transform.position = position;
            shard.transform.localScale = scale;
            shard.transform.rotation = Quaternion.Euler(22f, 38f, 17f);
            ApplyMaterialAndRemoveCollider(shard, portalMaterial);
        }

        private static void ApplyMaterialAndRemoveCollider(GameObject target, Material material)
        {
            Renderer renderer = target.GetComponent<Renderer>();
            if (renderer != null) renderer.sharedMaterial = material;
            Collider collider = target.GetComponent<Collider>();
            if (collider != null) Destroy(collider);
        }

        private static Material CreateMaterial(Color baseColor, Color emission)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            if (shader == null) throw new System.InvalidOperationException("No compatible menu shader is available.");
            var material = new Material(shader);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", baseColor);
            if (material.HasProperty("_Color")) material.SetColor("_Color", baseColor);
            if (emission.maxColorComponent > 0f && material.HasProperty("_EmissionColor"))
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", emission);
            }
            return material;
        }

        private void OnDestroy()
        {
            if (portalMaterial != null) Destroy(portalMaterial);
            if (stoneMaterial != null) Destroy(stoneMaterial);
            if (groundMaterial != null) Destroy(groundMaterial);
        }
    }
}