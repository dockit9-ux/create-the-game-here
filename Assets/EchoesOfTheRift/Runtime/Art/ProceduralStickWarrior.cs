using UnityEngine;
using EchoesOfTheRift.Player;

namespace EchoesOfTheRift.Art
{
    /// <summary>Temporary articulated 3D blockout rig, not final skinned production art.</summary>
    [DisallowMultipleComponent]
    public sealed class ProceduralStickWarrior : MonoBehaviour
    {
        [SerializeField] private ThirdPersonPlayerMotor motor;
        [SerializeField, Min(0f)] private float animationSpeed = 8f;
        private Transform visualRoot, chest, leftArm, rightArm, leftForearm, rightForearm, leftLeg, rightLeg;
        private Material bodyMaterial, armorMaterial, accentMaterial, bladeMaterial;
        private float gaitPhase, movementBlend;

        private void Awake()
        {
            if (motor == null) motor = GetComponent<ThirdPersonPlayerMotor>();
            Build();
        }

        public void Build()
        {
            if (visualRoot != null) return;
            bodyMaterial = CreateMaterial(new Color(0.075f, 0.09f, 0.13f), Color.black);
            armorMaterial = CreateMaterial(new Color(0.38f, 0.44f, 0.54f), Color.black);
            accentMaterial = CreateMaterial(new Color(0.03f, 0.78f, 0.83f), new Color(0.02f, 0.42f, 0.48f));
            bladeMaterial = CreateMaterial(new Color(0.72f, 0.88f, 0.94f), new Color(0.08f, 0.32f, 0.38f));

            visualRoot = new GameObject("Procedural Warrior Blockout Rig").transform;
            visualRoot.SetParent(transform, false);
            visualRoot.gameObject.layer = gameObject.layer;
            CreatePart("Hips", PrimitiveType.Capsule, visualRoot, new Vector3(0f, 0.91f, 0f),
                new Vector3(0.24f, 0.17f, 0.16f), bodyMaterial);
            chest = CreatePart("Torso", PrimitiveType.Capsule, visualRoot, new Vector3(0f, 1.27f, 0f),
                new Vector3(0.25f, 0.30f, 0.17f), bodyMaterial);
            CreatePart("Chest Armour", PrimitiveType.Cube, chest, new Vector3(0f, 0.02f, 0.115f),
                new Vector3(0.40f, 0.28f, 0.055f), armorMaterial);
            CreatePart("Rift Chest Sigil", PrimitiveType.Sphere, chest, new Vector3(0f, 0.02f, 0.174f),
                new Vector3(0.085f, 0.085f, 0.035f), accentMaterial);
            CreatePart("Neck", PrimitiveType.Cylinder, visualRoot, new Vector3(0f, 1.63f, 0f),
                new Vector3(0.07f, 0.075f, 0.07f), armorMaterial);
            Transform head = CreatePart("Head", PrimitiveType.Sphere, visualRoot, new Vector3(0f, 1.82f, 0f),
                new Vector3(0.19f, 0.22f, 0.17f), bodyMaterial);
            CreatePart("Face Visor", PrimitiveType.Cube, head, new Vector3(0f, -0.01f, 0.145f),
                new Vector3(0.23f, 0.055f, 0.045f), accentMaterial);
            CreatePart("Left Shoulder Guard", PrimitiveType.Sphere, visualRoot,
                new Vector3(-0.29f, 1.47f, 0f), new Vector3(0.19f, 0.16f, 0.20f), armorMaterial);
            CreatePart("Right Shoulder Guard", PrimitiveType.Sphere, visualRoot,
                new Vector3(0.29f, 1.47f, 0f), new Vector3(0.19f, 0.16f, 0.20f), armorMaterial);

            leftArm = CreatePart("Left Upper Arm Pivot", PrimitiveType.Sphere, visualRoot,
                new Vector3(-0.31f, 1.43f, 0f), Vector3.one * 0.07f, bodyMaterial);
            CreatePart("Left Upper Arm", PrimitiveType.Capsule, leftArm, new Vector3(0f, -0.20f, 0f),
                new Vector3(0.095f, 0.19f, 0.095f), bodyMaterial);
            leftForearm = CreatePart("Left Forearm Pivot", PrimitiveType.Sphere, leftArm,
                new Vector3(0f, -0.40f, 0f), Vector3.one * 0.055f, bodyMaterial);
            CreatePart("Left Forearm Armour", PrimitiveType.Capsule, leftForearm,
                new Vector3(0f, -0.18f, 0f), new Vector3(0.105f, 0.18f, 0.105f), armorMaterial);
            CreatePart("Left Hand", PrimitiveType.Sphere, leftForearm, new Vector3(0f, -0.38f, 0.015f),
                new Vector3(0.08f, 0.075f, 0.075f), bodyMaterial);

            rightArm = CreatePart("Right Upper Arm Pivot", PrimitiveType.Sphere, visualRoot,
                new Vector3(0.31f, 1.43f, 0f), Vector3.one * 0.07f, bodyMaterial);
            CreatePart("Right Upper Arm", PrimitiveType.Capsule, rightArm, new Vector3(0f, -0.20f, 0f),
                new Vector3(0.095f, 0.19f, 0.095f), bodyMaterial);
            rightForearm = CreatePart("Right Forearm Pivot", PrimitiveType.Sphere, rightArm,
                new Vector3(0f, -0.40f, 0f), Vector3.one * 0.055f, bodyMaterial);
            CreatePart("Right Forearm Armour", PrimitiveType.Capsule, rightForearm,
                new Vector3(0f, -0.18f, 0f), new Vector3(0.105f, 0.18f, 0.105f), armorMaterial);
            Transform rightHand = CreatePart("Right Hand", PrimitiveType.Sphere, rightForearm,
                new Vector3(0f, -0.38f, 0.015f), new Vector3(0.08f, 0.075f, 0.075f), bodyMaterial);
            CreateSword(rightHand);

            leftLeg = CreatePart("Left Thigh Pivot", PrimitiveType.Sphere, visualRoot,
                new Vector3(-0.13f, 0.79f, 0f), Vector3.one * 0.07f, bodyMaterial);
            CreatePart("Left Thigh", PrimitiveType.Capsule, leftLeg, new Vector3(0f, -0.22f, 0f),
                new Vector3(0.12f, 0.23f, 0.12f), bodyMaterial);
            Transform leftShin = CreatePart("Left Knee", PrimitiveType.Sphere, leftLeg,
                new Vector3(0f, -0.43f, 0f), Vector3.one * 0.065f, armorMaterial);
            CreatePart("Left Shin", PrimitiveType.Capsule, leftShin, new Vector3(0f, -0.20f, 0f),
                new Vector3(0.105f, 0.21f, 0.105f), armorMaterial);
            CreatePart("Left Foot", PrimitiveType.Cube, leftShin, new Vector3(0f, -0.41f, 0.07f),
                new Vector3(0.16f, 0.09f, 0.28f), bodyMaterial);

            rightLeg = CreatePart("Right Thigh Pivot", PrimitiveType.Sphere, visualRoot,
                new Vector3(0.13f, 0.79f, 0f), Vector3.one * 0.07f, bodyMaterial);
            CreatePart("Right Thigh", PrimitiveType.Capsule, rightLeg, new Vector3(0f, -0.22f, 0f),
                new Vector3(0.12f, 0.23f, 0.12f), bodyMaterial);
            Transform rightShin = CreatePart("Right Knee", PrimitiveType.Sphere, rightLeg,
                new Vector3(0f, -0.43f, 0f), Vector3.one * 0.065f, armorMaterial);
            CreatePart("Right Shin", PrimitiveType.Capsule, rightShin, new Vector3(0f, -0.20f, 0f),
                new Vector3(0.105f, 0.21f, 0.105f), armorMaterial);
            CreatePart("Right Foot", PrimitiveType.Cube, rightShin, new Vector3(0f, -0.41f, 0.07f),
                new Vector3(0.16f, 0.09f, 0.28f), bodyMaterial);
            CreatePart("Back Rift Core", PrimitiveType.Sphere, visualRoot, new Vector3(0f, 1.32f, -0.18f),
                new Vector3(0.18f, 0.22f, 0.10f), accentMaterial);
        }

        private void CreateSword(Transform hand)
        {
            Transform grip = CreatePart("Sword Grip", PrimitiveType.Cylinder, hand,
                new Vector3(0f, -0.04f, 0.02f), new Vector3(0.025f, 0.13f, 0.025f), bodyMaterial,
                Quaternion.Euler(90f, 0f, 0f));
            CreatePart("Sword Guard", PrimitiveType.Cube, grip, new Vector3(0f, 0.10f, 0f),
                new Vector3(0.24f, 0.045f, 0.05f), accentMaterial);
            CreatePart("Sword Blade", PrimitiveType.Cube, grip, new Vector3(0f, 0.40f, 0f),
                new Vector3(0.11f, 0.58f, 0.035f), bladeMaterial);
        }

        private Transform CreatePart(string partName, PrimitiveType primitive, Transform parent,
            Vector3 localPosition, Vector3 localScale, Material material, Quaternion? localRotation = null)
        {
            GameObject part = GameObject.CreatePrimitive(primitive);
            part.name = partName;
            part.transform.SetParent(parent, false);
            part.layer = parent.gameObject.layer;
            part.transform.localPosition = localPosition;
            part.transform.localScale = localScale;
            part.transform.localRotation = localRotation ?? Quaternion.identity;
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

        private static Material CreateMaterial(Color baseColor, Color emission)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            if (shader == null) throw new System.InvalidOperationException("No compatible Lit shader was found.");
            Material material = new Material(shader);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", baseColor);
            if (material.HasProperty("_Color")) material.SetColor("_Color", baseColor);
            if (emission.maxColorComponent > 0f && material.HasProperty("_EmissionColor"))
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", emission);
            }
            return material;
        }

        private void Update()
        {
            if (visualRoot == null || !visualRoot.gameObject.activeInHierarchy) return;
            Vector3 movement = motor != null ? motor.DesiredMoveDirection : Vector3.zero;
            movementBlend = Mathf.MoveTowards(movementBlend, movement.sqrMagnitude > 0.02f ? 1f : 0f,
                Time.deltaTime * 5f);
            if (movementBlend > 0.01f) gaitPhase += Time.deltaTime * animationSpeed;

            float swing = Mathf.Sin(gaitPhase) * 28f * movementBlend;
            float reverse = Mathf.Sin(gaitPhase + Mathf.PI) * 28f * movementBlend;
            if (leftLeg != null) leftLeg.localRotation = Quaternion.Euler(swing, 0f, 0f);
            if (rightLeg != null) rightLeg.localRotation = Quaternion.Euler(reverse, 0f, 0f);
            if (leftArm != null) leftArm.localRotation = Quaternion.Euler(reverse * 0.8f - 6f, 0f, 0f);
            if (rightArm != null) rightArm.localRotation = Quaternion.Euler(swing * 0.8f - 6f, 0f, 0f);
            if (leftForearm != null) leftForearm.localRotation = Quaternion.Euler(-12f - movementBlend * 12f, 0f, 0f);
            if (rightForearm != null) rightForearm.localRotation = Quaternion.Euler(-12f - movementBlend * 12f, 0f, 0f);
            if (chest != null)
            {
                Vector3 scale = chest.localScale;
                scale.y = 0.30f + Mathf.Sin(Time.time * 2.2f) * 0.006f;
                chest.localScale = scale;
            }
        }

        private void OnDestroy()
        {
            if (bodyMaterial != null) Destroy(bodyMaterial);
            if (armorMaterial != null) Destroy(armorMaterial);
            if (accentMaterial != null) Destroy(accentMaterial);
            if (bladeMaterial != null) Destroy(bladeMaterial);
        }
    }
}