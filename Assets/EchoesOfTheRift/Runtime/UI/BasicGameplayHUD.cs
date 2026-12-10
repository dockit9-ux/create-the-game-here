using UnityEngine;
using EchoesOfTheRift.Combat;
using EchoesOfTheRift.Transformations;

namespace EchoesOfTheRift.UI
{
    /// <summary>Temporary HUD for the graybox validation scene; not the final localized production Canvas.</summary>
    [DisallowMultipleComponent]
    public sealed class BasicGameplayHUD : MonoBehaviour
    {
        [SerializeField] private CombatHealth playerHealth;
        [SerializeField] private EnergyResource playerEnergy;
        [SerializeField] private TransformationController transformations;
        [SerializeField] private bool showDebugStatus;
        private GUIStyle labelStyle;
        private GUIStyle smallStyle;

        public void Configure(CombatHealth health, EnergyResource energy,
            TransformationController transformationController)
        {
            playerHealth = health;
            playerEnergy = energy;
            transformations = transformationController;
        }

        private void OnGUI()
        {
            EnsureStyles();
            float width = Screen.width;
            float height = Screen.height;

            GUI.Box(new Rect(16f, 14f, 242f, 96f), GUIContent.none);
            float healthFraction = playerHealth != null && playerHealth.MaximumHealth > 0f
                ? playerHealth.CurrentHealth / playerHealth.MaximumHealth : 1f;
            float energyFraction = playerEnergy != null && playerEnergy.Maximum > 0f
                ? playerEnergy.Current / playerEnergy.Maximum : 0f;
            GUI.Label(new Rect(28f, 20f, 210f, 24f),
                "الصحة  " + Mathf.RoundToInt(healthFraction * 100f) + "%", labelStyle);
            DrawBar(new Rect(28f, 47f, 215f, 10f), healthFraction, new Color(0.72f, 0.16f, 0.18f));
            GUI.Label(new Rect(28f, 63f, 210f, 24f),
                "الطاقة  " + Mathf.RoundToInt(energyFraction * 100f) + "%", labelStyle);
            DrawBar(new Rect(28f, 90f, 215f, 8f), energyFraction, new Color(0.08f, 0.72f, 0.85f));

            GUI.Box(new Rect(width * 0.40f, 14f, width * 0.58f, 38f), GUIContent.none);
            GUI.Label(new Rect(width * 0.41f, 18f, width * 0.56f, 28f),
                transformations != null && transformations.IsActive
                    ? "أصداء الصدع  •  " + transformations.CurrentForm.DisplayNameArabic
                    : "أصداء الصدع  •  ساحة الاختبار", labelStyle);

            DrawControl(new Rect(18f, 118f, 126f, 54f), "ركض");
            DrawControl(new Rect(18f, height - 154f, 142f, 136f), "حركة");
            DrawControl(new Rect(width - 318f, height - 124f, 300f, 106f),
                "ضربة خفيفة   ضربة ثقيلة\nمراوغة   قفز   صد   تحوّل");
            GUI.Label(new Rect(width - 310f, height - 158f, 290f, 26f),
                "اسحب في أعلى اليمين لتدوير الكاميرا", smallStyle);

            if (showDebugStatus)
                GUI.Label(new Rect(18f, height - 18f, 520f, 18f),
                    "GRAYBOX VALIDATION • NOT FINAL UI OR ART", smallStyle);
        }

        private void EnsureStyles()
        {
            if (labelStyle != null) return;
            labelStyle = new GUIStyle(GUI.skin.label);
            labelStyle.fontSize = Mathf.Clamp(Screen.height / 38, 14, 24);
            labelStyle.normal.textColor = Color.white;
            labelStyle.alignment = TextAnchor.MiddleLeft;
            labelStyle.wordWrap = true;
            smallStyle = new GUIStyle(labelStyle);
            smallStyle.fontSize = Mathf.Clamp(Screen.height / 52, 11, 18);
        }

        private static void DrawControl(Rect rect, string label)
        {
            GUI.Box(rect, GUIContent.none);
            GUI.Label(new Rect(rect.x + 9f, rect.y + 8f, rect.width - 18f, rect.height - 16f),
                label, GUI.skin.label);
        }

        private static void DrawBar(Rect rect, float fraction, Color fillColor)
        {
            GUI.color = new Color(0f, 0f, 0f, 0.65f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = fillColor;
            GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width * Mathf.Clamp01(fraction), rect.height),
                Texture2D.whiteTexture);
            GUI.color = Color.white;
        }
    }
}