using UnityEngine;
using EchoesOfTheRift.Localization;
using EchoesOfTheRift.Combat;
using EchoesOfTheRift.Abilities;
using EchoesOfTheRift.Quests;
using EchoesOfTheRift.Transformations;
using EchoesOfTheRift.World;
using EchoesOfTheRift.NPCs;
using EchoesOfTheRift.Bosses;
using EchoesOfTheRift.Player;

namespace EchoesOfTheRift.UI
{
    /// <summary>Temporary Arabic-first HUD for technical validation; not the final Canvas.</summary>
    [DisallowMultipleComponent]
    public sealed class BasicGameplayHUD : MonoBehaviour
    {
        [SerializeField] private CombatHealth playerHealth;
        [SerializeField] private EnergyResource playerEnergy;
        [SerializeField] private StaminaResource playerStamina;
        [SerializeField] private TransformationController transformations;
        [SerializeField] private PlayerInteractor playerInteractor;
        [SerializeField] private QuestLog questLog;
        [SerializeField] private PlayerAbilityCaster abilityCaster;
        [SerializeField] private DialogueSession dialogueSession;
        [SerializeField] private BossBrain trackedBoss;
        [SerializeField] private LockOnTargeting targetLock;
        [SerializeField] private PlayerCombatController playerCombat;
        [SerializeField] private bool showDebugStatus;
        private GUIStyle labelStyle;
        private GUIStyle smallStyle;

        private void Awake()
        {
            if (playerCombat == null && playerHealth != null)
                playerCombat = playerHealth.GetComponent<PlayerCombatController>();
        }

        private void OnEnable()
        {
            BossBrain.BossReady += TrackBoss;
            BossBrain.BossRemoved += ClearBoss;
        }

        private void OnDisable()
        {
            BossBrain.BossReady -= TrackBoss;
            BossBrain.BossRemoved -= ClearBoss;
        }

        private void TrackBoss(BossBrain boss)
        {
            if (boss != null && !boss.IsDefeated) trackedBoss = boss;
        }

        private void ClearBoss(BossBrain boss)
        {
            if (trackedBoss == boss) trackedBoss = null;
        }

        public void Configure(CombatHealth health, EnergyResource energy,
            TransformationController transformationController, PlayerInteractor interactor = null,
            QuestLog activeQuestLog = null, PlayerAbilityCaster caster = null,
            DialogueSession dialogue = null, BossBrain boss = null,
            LockOnTargeting lockTarget = null)
        {
            playerHealth = health;
            playerEnergy = energy;
            playerStamina = health != null ? health.GetComponent<StaminaResource>() : null;
            playerCombat = health != null ? health.GetComponent<PlayerCombatController>() : null;
            transformations = transformationController;
            playerInteractor = interactor;
            questLog = activeQuestLog;
            abilityCaster = caster;
            dialogueSession = dialogue;
            trackedBoss = boss;
            targetLock = lockTarget;
        }

        private void OnGUI()
        {
            if (PremiumGameplayCanvasView.IsActive) return;
            EnsureStyles();
            GameLocale.ApplyTextAlignment(labelStyle, TextAnchor.MiddleLeft, TextAnchor.MiddleRight);
            GameLocale.ApplyTextAlignment(smallStyle, TextAnchor.MiddleLeft, TextAnchor.MiddleRight);
            float width = Screen.width;
            float height = Screen.height;
            bool heavyCharging = playerCombat != null && playerCombat.IsHeavyCharging;
            float statusPanelHeight = heavyCharging ? 162f : 132f;
            float statusPanelX = GameLocale.DirectionalX(16f, 242f, 0f, width);
            GUI.Box(new Rect(statusPanelX, 14f, 242f, statusPanelHeight), GUIContent.none);

            float hp = playerHealth != null && playerHealth.MaximumHealth > 0f
                ? playerHealth.CurrentHealth / playerHealth.MaximumHealth : 1f;
            float ep = playerEnergy != null && playerEnergy.Maximum > 0f
                ? playerEnergy.Current / playerEnergy.Maximum : 0f;
            float stamina = playerStamina != null ? playerStamina.Normalized : 1f;

            GUI.Label(new Rect(statusPanelX + 12f, 19f, 218f, 24f), GameLocale.ForDisplay(GameLocale.Text("الصحة  ", "Health  ") + Mathf.RoundToInt(hp * 100f) + "%"), labelStyle);
            DrawBar(new Rect(statusPanelX + 12f, 45f, 218f, 9f), hp, new Color(0.72f, 0.16f, 0.18f));
            GUI.Label(new Rect(statusPanelX + 12f, 55f, 218f, 24f), GameLocale.ForDisplay(GameLocale.Text("الطاقة  ", "Energy  ") + Mathf.RoundToInt(ep * 100f) + "%"), labelStyle);
            DrawBar(new Rect(statusPanelX + 12f, 80f, 218f, 8f), ep, new Color(0.08f, 0.72f, 0.85f));
            GUI.Label(new Rect(statusPanelX + 12f, 91f, 218f, 24f), GameLocale.ForDisplay(GameLocale.Text("التحمل  ", "Stamina  ") + Mathf.RoundToInt(stamina * 100f) + "%"), labelStyle);
            DrawBar(new Rect(statusPanelX + 12f, 116f, 218f, 8f), stamina, new Color(0.88f, 0.68f, 0.16f));
            if (heavyCharging)
            {
                GUI.Label(new Rect(statusPanelX + 12f, 126f, 218f, 18f),
                    GameLocale.ForDisplay(GameLocale.Text("شحن الهجوم الثقيل", "Heavy Attack Charge")), smallStyle);
                DrawBar(new Rect(statusPanelX + 12f, 146f, 218f, 8f),
                    playerCombat.HeavyChargeProgress, new Color(0.95f, 0.42f, 0.12f));
            }

            GUI.Box(new Rect(width * 0.40f, 14f, width * 0.58f, 38f), GUIContent.none);
            GUI.Label(new Rect(width * 0.41f, 18f, width * 0.56f, 28f),
                GameLocale.ForDisplay(transformations != null && transformations.IsActive
                    ? GameLocale.Text("أصداء الصدع  •  ", "ECHOES OF THE RIFT  •  ") + transformations.CurrentForm.DisplayName
                    : GameLocale.Text("أصداء الصدع  •  فيردانت ريتش", "ECHOES OF THE RIFT  •  VERDANT REACH")), labelStyle);

            DrawControl(new Rect(18f, 118f, 126f, 54f), GameLocale.Text("ركض", "Run"));
            DrawControl(new Rect(18f, height - 154f, 142f, 136f), GameLocale.Text("حركة", "Move"));
            DrawControl(new Rect(width - 318f, height - 124f, 300f, 106f),
                GameLocale.Text("ضربة خفيفة   ضربة ثقيلة\nمراوغة   قفز   صد   تحوّل", "Light attack   Heavy attack\nDodge   Jump   Guard   Transform"));
            GUI.Label(new Rect(width - 310f, height - 158f, 290f, 26f),
                GameLocale.ForDisplay(GameLocale.Text("الكاميرا: أعلى اليمين • R: قدرة • Y: تبديل • F: تفاعل", "Camera: upper-right • R: Ability • Y: Cycle • F: Interact")), smallStyle);
            if (abilityCaster != null && !string.IsNullOrEmpty(abilityCaster.CurrentSecondaryAbilityName))
                GUI.Label(new Rect(width - 310f, height - 184f, 290f, 24f),
                    GameLocale.ForDisplay(GameLocale.Text("القدرة الثانوية: ", "Secondary ability: ") + abilityCaster.CurrentSecondaryAbilityName), smallStyle);

            if (questLog != null && !string.IsNullOrEmpty(questLog.CurrentObjectiveLine))
            {
                GUI.Box(new Rect(width * 0.5f - 185f, 64f, 370f, 54f), GUIContent.none);
                GUI.Label(new Rect(width * 0.5f - 175f, 68f, 350f, 46f),
                    GameLocale.ForDisplay(questLog.CurrentObjectiveLine), smallStyle);
            }
            if (targetLock != null && targetLock.IsLocked && targetLock.LockedHealth != null)
            {
                GUI.Box(new Rect(width - 260f, 62f, 244f, 52f), GUIContent.none);
                GUI.Label(new Rect(width - 250f, 66f, 224f, 22f),
                    GameLocale.ForDisplay(GameLocale.Text("الهدف: ", "Target: ") + targetLock.LockedHealth.name), smallStyle);
                float targetFraction = targetLock.LockedHealth.MaximumHealth > 0f
                    ? targetLock.LockedHealth.CurrentHealth / targetLock.LockedHealth.MaximumHealth : 0f;
                DrawBar(new Rect(width - 250f, 91f, 224f, 10f), targetFraction,
                    new Color(0.88f, 0.36f, 0.12f));
            }
            if (trackedBoss != null && !trackedBoss.IsDefeated && trackedBoss.Definition != null)
            {
                GUI.Box(new Rect(width * 0.5f - 170f, height - 215f, 340f, 50f), GUIContent.none);
                string bossName = GameLocale.Text(trackedBoss.Definition.DisplayNameArabic,
                    trackedBoss.Definition.DisplayNameEnglish);
                GUI.Label(new Rect(width * 0.5f - 160f, height - 210f, 320f, 22f), GameLocale.ForDisplay(bossName), smallStyle);
                DrawBar(new Rect(width * 0.5f - 160f, height - 185f, 320f, 10f),
                    trackedBoss.HealthFraction, new Color(0.68f, 0.1f, 0.22f));
            }

            if (dialogueSession != null && dialogueSession.IsActive)
            {
                GUI.Box(new Rect(24f, height - 310f, width - 48f, 128f), GUIContent.none);
                GUI.Label(new Rect(40f, height - 302f, width - 80f, 24f), GameLocale.ForDisplay(dialogueSession.SpeakerName), labelStyle);
                if (dialogueSession.IsOfferingQuest)
                {
                    GUI.Label(new Rect(40f, height - 270f, width - 80f, 30f), GameLocale.ForDisplay(dialogueSession.QuestChoicePrompt), smallStyle);
                    if (GUI.Button(new Rect(width - 260f, height - 222f, 104f, 32f), GameLocale.ForDisplay(GameLocale.Text("قبول", "Accept"))))
                        dialogueSession.AcceptQuest();
                    if (GUI.Button(new Rect(width - 144f, height - 222f, 104f, 32f), GameLocale.ForDisplay(GameLocale.Text("لاحقاً", "Later"))))
                        dialogueSession.Close();
                }
                else if (!string.IsNullOrEmpty(dialogueSession.ResultMessage))
                {
                    GUI.Label(new Rect(40f, height - 270f, width - 80f, 32f), GameLocale.ForDisplay(dialogueSession.ResultMessage), smallStyle);
                    if (GUI.Button(new Rect(width - 160f, height - 222f, 120f, 32f), GameLocale.ForDisplay(GameLocale.Text("إغلاق", "Close"))))
                        dialogueSession.Close();
                }
                else
                {
                    GUI.Label(new Rect(40f, height - 270f, width - 80f, 42f), GameLocale.ForDisplay(dialogueSession.CurrentLine), smallStyle);
                    if (GUI.Button(new Rect(width - 160f, height - 222f, 120f, 32f), GameLocale.ForDisplay(GameLocale.Text("التالي", "Next"))))
                        dialogueSession.Advance();
                }
            }

            if ((dialogueSession == null || !dialogueSession.IsActive) &&
                playerInteractor != null && !string.IsNullOrEmpty(playerInteractor.CurrentPrompt))
            {
                GUI.Box(new Rect(width * 0.5f - 150f, height * 0.70f, 300f, 44f), GUIContent.none);
                GUI.Label(new Rect(width * 0.5f - 140f, height * 0.70f + 4f, 280f, 34f),
                    GameLocale.ForDisplay(playerInteractor.CurrentPrompt + "  •  F"), labelStyle);
            }

            if (showDebugStatus)
                GUI.Label(new Rect(18f, height - 18f, 520f, 18f),
                    GameLocale.ForDisplay("GRAYBOX VALIDATION • NOT FINAL UI OR ART"), smallStyle);
        }

        private void EnsureStyles()
        {
            if (labelStyle != null) return;
            labelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.Clamp(Screen.height / 38, 14, 24),
                wordWrap = true,
                alignment = TextAnchor.MiddleLeft
            };
            labelStyle.normal.textColor = Color.white;
            smallStyle = new GUIStyle(labelStyle) { fontSize = Mathf.Clamp(Screen.height / 52, 11, 18) };
        }

        private static void DrawControl(Rect rect, string label)
        {
            GUI.Box(rect, GUIContent.none);
            GUI.Label(new Rect(rect.x + 9f, rect.y + 8f, rect.width - 18f, rect.height - 16f),
                GameLocale.ForDisplay(label), GUI.skin.label);
        }

        private static void DrawBar(Rect rect, float fraction, Color fillColor)
        {
            GUI.color = new Color(0f, 0f, 0f, 0.65f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = fillColor;
            float fillWidth = rect.width * Mathf.Clamp01(fraction);
            float fillX = GameLocale.IsRightToLeft ? rect.xMax - fillWidth : rect.x;
            GUI.DrawTexture(new Rect(fillX, rect.y, fillWidth, rect.height),
                Texture2D.whiteTexture);
            GUI.color = Color.white;
        }
    }
}