using UnityEngine;

namespace EchoesOfTheRift.Art
{
    /// <summary>Temporary 3D Rift enemy blockout. Replace with final original art during the art milestone.</summary>
    [DisallowMultipleComponent]
    public sealed class ProceduralRiftCreature : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float swaySpeed = 2.4f;
        [SerializeField, Min(0f)] private float swayAmount = 7f;
        [SerializeField] private Color shellColor = new Color(0.10f, 0.065f, 0.15f);
        [SerializeField] private Color glowColor = new Color(0.38f, 0.025f, 0.72f);
        [SerializeField] private bool hasWings;
        [SerializeField] private Vector3 visualScale = Vector3.one;
        private Transform leftWing;
        private Transform rightWing;
        private Transform body;
        private Transform leftArm;
        private Transform rightArm;
        private Material darkMaterial;
        private Material riftMaterial;

        private void Awake() => Build();

        public void ConfigureVariant(Color shell, Color glow, Vector3 scale, bool flying)
        {
            shellColor = shell;
            glowColor = glow;
            visualScale = new Vector3(
                Mathf.Max(0.4f, scale.x),
                Mathf.Max(0.4f, scale.y),
                Mathf.Max(0.4f, scale.z));
            hasWings = flying;
        }

        private void Build()
        {
            if (body != null) return;
            darkMaterial = CreateMaterial(shellColor, Color.black);
            riftMaterial = CreateMaterial(glowColor, glowColor);

            body = Part("Rift Creature Body", PrimitiveType.Capsule, transform,
                new Vector3(0f, 1.0f, 0f), new Vector3(0.42f, 0.48f, 0.34f), darkMaterial);
            transform.localScale = visualScale;
            Transform head = Part("Rift Creature Head", PrimitiveType.Sphere, body,
                new Vector3(0f, 0.72f, 0.04f), new Vector3(0.34f, 0.31f, 0.30f), darkMaterial);
            Part("Rift Eye Left", PrimitiveType.Sphere, head, new Vector3(-0.13f, 0.015f, 0.26f),
                Vector3.one * 0.07f, riftMaterial);
            Part("Rift Eye Right", PrimitiveType.Sphere, head, new Vector3(0.13f, 0.015f, 0.26f),
                Vector3.one * 0.07f, riftMaterial);
            Part("Left Horn", PrimitiveType.Capsule, head, new Vector3(-0.20f, 0.28f, -0.01f),
                new Vector3(0.075f, 0.24f, 0.075f), riftMaterial, Quaternion.Euler(0f, 0f, -25f));
            Part("Right Horn", PrimitiveType.Capsule, head, new Vector3(0.20f, 0.28f, -0.01f),
                new Vector3(0.075f, 0.24f, 0.075f), riftMaterial, Quaternion.Euler(0f, 0f, 25f));

            leftArm = Part("Left Arm", PrimitiveType.Capsule, body, new Vector3(-0.47f, 0.15f, 0f),
                new Vector3(0.15f, 0.36f, 0.15f), darkMaterial, Quaternion.Euler(0f, 0f, -18f));
            rightArm = Part("Right Arm", PrimitiveType.Capsule, body, new Vector3(0.47f, 0.15f, 0f),
                new Vector3(0.15f, 0.36f, 0.15f), darkMaterial, Quaternion.Euler(0f, 0f, 18f));
            Part("Left Rift Claw", PrimitiveType.Sphere, leftArm, new Vector3(0f, -0.48f, 0.02f),
                new Vector3(0.14f, 0.13f, 0.13f), riftMaterial);
            Part("Right Rift Claw", PrimitiveType.Sphere, rightArm, new Vector3(0f, -0.48f, 0.02f),
                new Vector3(0.14f, 0.13f, 0.13f), riftMaterial);
            Part("Left Leg", PrimitiveType.Capsule, body, new Vector3(-0.19f, -0.68f, 0f),
                new Vector3(0.16f, 0.35f, 0.16f), darkMaterial);
            Part("Right Leg", PrimitiveType.Capsule, body, new Vector3(0.19f, -0.68f, 0f),
                new Vector3(0.16f, 0.35f, 0.16f), darkMaterial);
            Part("Rift Core", PrimitiveType.Sphere, body, new Vector3(0f, 0.15f, 0.31f),
                new Vector3(0.18f, 0.21f, 0.07f), riftMaterial);

            if (hasWings)
            {
                leftWing = Part("Placeholder Wing Left", PrimitiveType.Cube, body,
                    new Vector3(-0.58f, 0.28f, -0.02f), new Vector3(0.72f, 0.055f, 0.26f),
                    riftMaterial, Quaternion.Euler(0f, 0f, -18f));
                rightWing = Part("Placeholder Wing Right", PrimitiveType.Cube, body,
                    new Vector3(0.58f, 0.28f, -0.02f), new Vector3(0.72f, 0.055f, 0.26f),
                    riftMaterial, Quaternion.Euler(0f, 0f, 18f));
            }
        }

        private Transform Part(string name, PrimitiveType primitive, Transform parent,
            Vector3 position, Vector3 scale, Material material, Quaternion? rotation = null)
        {
            GameObject part = GameObject.CreatePrimitive(primitive);
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            part.transform.localRotation = rotation ?? Quaternion.identity;
            Renderer renderer = part.GetComponent<Renderer>();
            if (renderer != null) renderer.sharedMaterial = material;
            Collider collider = part.GetComponent<Collider>();
            if (collider != null)
            {
                if (Application.isPlaying) Destroy(collider);
                else DestroyImmediate(collider);
            }
            return part.transform;
        }

        private static Material CreateMaterial(Color color, Color emission)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            if (shader == null) throw new System.InvalidOperationException("No compatible Lit shader was found.");
            var material = new Material(shader);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            if (emission.maxColorComponent > 0f && material.HasProperty("_EmissionColor"))
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", emission);
            }
            return material;
        }

        private void Update()
        {
            if (body == null) return;
            float sway = Mathf.Sin(Time.time * swaySpeed) * swayAmount;
            body.localRotation = Quaternion.Euler(0f, Mathf.Sin(Time.time * 0.7f) * 8f, sway * 0.2f);
            if (leftArm != null) leftArm.localRotation = Quaternion.Euler(sway, 0f, -18f);
            if (rightArm != null) rightArm.localRotation = Quaternion.Euler(-sway, 0f, 18f);
            if (leftWing != null) leftWing.localRotation =
                Quaternion.Euler(0f, 0f, -18f - Mathf.Sin(Time.time * 7f) * 24f);
            if (rightWing != null) rightWing.localRotation =
                Quaternion.Euler(0f, 0f, 18f + Mathf.Sin(Time.time * 7f) * 24f);
        }

        private void OnDestroy()
        {
            if (darkMaterial != null) Destroy(darkMaterial);
            if (riftMaterial != null) Destroy(riftMaterial);
        }
    }
}