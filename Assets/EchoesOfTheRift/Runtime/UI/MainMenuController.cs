using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using EchoesOfTheRift.Localization;
using EchoesOfTheRift.Save;
using EchoesOfTheRift.Settings;

namespace EchoesOfTheRift.UI
{
    [DisallowMultipleComponent]
    public sealed class MainMenuController : MonoBehaviour
    {
        [SerializeField] private GameSettingsController settings;
        [SerializeField] private string gameplaySceneName = "ValidationScene";
        [SerializeField] private string openingSceneName = "OpeningCinematic";
        [SerializeField] private bool continueAvailable;
        [SerializeField, Range(1, SaveService.SaveSlotCount)] private int selectedSaveSlot = 1;
        [SerializeField] private bool overwriteConfirmationOpen;
        [SerializeField] private bool creditsOpen;
        [SerializeField] private bool isLoading;
        [SerializeField] private string statusMessage;
        [SerializeField, Min(0.1f)] private float entranceDuration = 1.25f;
        [SerializeField, Min(0.1f)] private float transitionDuration = 0.55f;
        private float enteredAt;

        private GUIStyle titleStyle;
        private GUIStyle subtitleStyle;
        private GUIStyle buttonStyle;
        private GUIStyle footerStyle;
        private GUIStyle panelStyle;

        public bool ContinueAvailable => continueAvailable;
        public int SelectedSaveSlot => selectedSaveSlot;
        public bool IsOverwriteConfirmationOpen => overwriteConfirmationOpen;
        public bool IsCreditsOpen => creditsOpen;
        public bool IsLoading => isLoading;
        public string StatusMessage => statusMessage ?? string.Empty;

        public void UiSelectSaveSlot(int slot) => SelectSaveSlot(slot);
        public void UiRequestNewGame() => StartNewGame();
        public void UiConfirmOverwrite() => BeginNewGame();
        public void UiCancelOverwrite() => overwriteConfirmationOpen = false;
        public void UiRequestContinue() => ContinueGame();
        public void UiSetCreditsOpen(bool value) => creditsOpen = value;

        public void Configure(GameSettingsController gameSettings, string firstPlayableScene)
        {
            settings = gameSettings;
            if (!string.IsNullOrWhiteSpace(firstPlayableScene))
                gameplaySceneName = firstPlayableScene;
        }

        private void Awake()
        {
            if (settings == null) settings = GetComponent<GameSettingsController>();
            selectedSaveSlot = SaveService.ActiveSlot;
            RefreshContinueState();
        }

        private void Start()
        {
            enteredAt = Time.unscaledTime;
            if (settings != null)
                settings.Configure(null, null, null, false);
            RefreshContinueState();
        }

        private void RefreshContinueState()
        {
            continueAvailable = SaveService.HasValidSaveInSlot(selectedSaveSlot);
        }

        private void SelectSaveSlot(int slot)
        {
            if (!SaveService.SelectSlot(slot, out string error))
            {
                statusMessage = error;
                return;
            }

            selectedSaveSlot = slot;
            RefreshContinueState();
            overwriteConfirmationOpen = false;
            statusMessage = string.Empty;
        }

        private void OnGUI()
        {
            if (PremiumMainMenuCanvasView.IsActive) return;
            EnsureStyles();
            Rect screenSafeArea = Screen.safeArea;
            Rect safe = new Rect(screenSafeArea.x, Screen.height - screenSafeArea.yMax,
                screenSafeArea.width, screenSafeArea.height);
            float entrance = Mathf.SmoothStep(0f, 1f,
                Mathf.Clamp01((Time.unscaledTime - enteredAt) / entranceDuration));
            GUI.color = new Color(0.025f, 0.035f, 0.075f, 0.56f * entrance);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = new Color(0.08f, 0.13f, 0.24f, 0.30f * entrance);
            GUI.DrawTexture(new Rect(safe.x + safe.width * 0.08f,
                safe.y + safe.height * 0.17f, safe.width * 0.84f, safe.height * 0.65f),
                Texture2D.whiteTexture);
            GUI.color = Color.white;

            GUI.color = new Color(1f, 1f, 1f, entrance);
            float titleTop = safe.y + safe.height * 0.08f;
            float panelWidth = Mathf.Min(safe.width * 0.54f, 470f);
            float titleX = GameLocale.IsRightToLeft ? safe.xMax - panelWidth - 24f : safe.x + 24f;
            GUI.Label(new Rect(titleX, titleTop, panelWidth, 64f),
                GameLocale.ForDisplay(GameLocale.Text("أصداء الصدع", "ECHOES OF THE RIFT")), titleStyle);
            GUI.Label(new Rect(titleX, titleTop + 60f, panelWidth, 30f),
                GameLocale.ForDisplay(GameLocale.Text("حين يستيقظ الصدع، يتردد صدى العالم.", "When the Rift awakens, the world answers.")),
                subtitleStyle);

            float buttonWidth = Mathf.Min(340f, safe.width * 0.47f);
            float buttonHeight = Mathf.Clamp(safe.height * 0.13f, 40f, 52f);
            float buttonX = GameLocale.IsRightToLeft ? safe.xMax - buttonWidth - 40f : safe.x + 40f;
            float firstY = safe.y + safe.height * 0.47f;

            GUI.Label(new Rect(buttonX, firstY - 44f, buttonWidth, 30f),
                GameLocale.ForDisplay(GameLocale.Text("اختر خانة الحفظ", "Choose a Save Slot")), subtitleStyle);
            float slotGap = 6f;
            float slotWidth = (buttonWidth - slotGap * (SaveService.SaveSlotCount - 1)) /
                SaveService.SaveSlotCount;
            for (int slot = 1; slot <= SaveService.SaveSlotCount; slot++)
            {
                int capturedSlot = slot;
                float visualSlot = GameLocale.IsRightToLeft ? SaveService.SaveSlotCount - slot : slot - 1;
                float slotX = buttonX + visualSlot * (slotWidth + slotGap);
                bool hasSave = SaveService.HasValidSaveInSlot(slot);
                string slotText = GameLocale.Text(
                    "فتحة " + slot + (hasSave ? " • محفوظ" : " • فارغة"),
                    "Slot " + slot + (hasSave ? " • Saved" : " • Empty"));
                Color oldBackground = GUI.backgroundColor;
                GUI.backgroundColor = slot == selectedSaveSlot
                    ? new Color(0.45f, 0.32f, 0.72f, 1f)
                    : new Color(0.16f, 0.23f, 0.36f, 0.88f);
                GUI.enabled = !isLoading;
                if (GUI.Button(new Rect(slotX, firstY - 12f, slotWidth, 38f), GameLocale.ForDisplay(slotText), buttonStyle))
                    SelectSaveSlot(capturedSlot);
                GUI.backgroundColor = oldBackground;
            }

            GUI.enabled = !isLoading;
            DrawPrimaryButton(new Rect(buttonX, firstY, buttonWidth, buttonHeight),
                GameLocale.Text("لعبة جديدة", "New Game"), StartNewGame);
            GUI.enabled = !isLoading && continueAvailable;
            DrawSecondaryButton(new Rect(buttonX, firstY + buttonHeight + 8f, buttonWidth, buttonHeight),
                GameLocale.Text("متابعة الرحلة", "Continue"), ContinueGame);
            GUI.enabled = !isLoading;
            DrawSecondaryButton(new Rect(buttonX, firstY + (buttonHeight + 8f) * 2f,
                    buttonWidth, buttonHeight * 0.78f),
                GameLocale.Text("اعتمادات المشروع", "Credits"), () => creditsOpen = true);
            GUI.enabled = true;

            Rect languageRect = new Rect(GameLocale.IsRightToLeft ? safe.xMax - 142f : safe.x + 12f, safe.yMax - 44f, 130f, 34f);
            if (GUI.Button(languageRect, GameLocale.ForDisplay(GameLocale.Text("English", "العربية")), buttonStyle))
            {
                GameLocale.SetLanguage(GameLocale.CurrentLanguage == GameLanguage.Arabic
                    ? GameLanguage.English : GameLanguage.Arabic);
            }

            Rect exitRect = new Rect(GameLocale.IsRightToLeft ? safe.x + 12f : safe.xMax - 112f, safe.yMax - 44f, 100f, 34f);
            if (GUI.Button(exitRect, GameLocale.ForDisplay(GameLocale.Text("خروج", "Exit")), buttonStyle))
                Application.Quit();

            if (!string.IsNullOrEmpty(statusMessage))
                GUI.Label(new Rect(safe.x + 12f, safe.yMax - 82f, safe.width - 24f, 30f),
                    GameLocale.ForDisplay(statusMessage), footerStyle);

            if (creditsOpen) DrawCredits(safe);
            if (overwriteConfirmationOpen) DrawOverwriteConfirmation(safe);
            if (isLoading) DrawLoading(safe);
            GUI.color = Color.white;
        }

        private void StartNewGame()
        {
            if (continueAvailable)
            {
                overwriteConfirmationOpen = true;
                return;
            }
            BeginNewGame();
        }

        private void BeginNewGame()
        {
            if (!SaveService.SelectSlot(selectedSaveSlot, out string selectError))
            {
                statusMessage = selectError;
                return;
            }
            if (!SaveService.DeleteSaveInSlot(selectedSaveSlot, out string deleteError))
            {
                statusMessage = GameLocale.Text("تعذر مسح خانة الحفظ: ", "Could not clear save slot: ") + deleteError;
                return;
            }
            overwriteConfirmationOpen = false;
            continueAvailable = false;
            LoadSceneWithTransition(openingSceneName);
        }

        private void ContinueGame()
        {
            if (!SaveService.SelectSlot(selectedSaveSlot, out string selectError))
            {
                statusMessage = selectError;
                return;
            }
            if (!SaveService.TryLoadSlot(selectedSaveSlot, out _, out string error))
            {
                continueAvailable = false;
                statusMessage = GameLocale.Text("لا يوجد حفظ صالح في هذه الخانة.", "No valid save exists in this slot.") + " " + error;
                return;
            }
            LoadSceneWithTransition(gameplaySceneName);
        }

        private void DrawOverwriteConfirmation(Rect safe)
        {
            GUI.color = new Color(0f, 0f, 0f, 0.78f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
            float width = Mathf.Min(440f, safe.width - 28f);
            Rect panel = new Rect(safe.center.x - width * 0.5f,
                safe.center.y - 104f, width, 208f);
            GUI.Box(panel, GUIContent.none, panelStyle);
            GUI.Label(new Rect(panel.x + 18f, panel.y + 22f, panel.width - 36f, 66f),
                GameLocale.ForDisplay(GameLocale.Text(
                    "هذه الخانة تحتوي تقدماً محفوظاً. هل تريد بدء لعبة جديدة ومسحها؟",
                    "This slot contains saved progress. Start a new game and erase it?")),
                footerStyle);

            float buttonWidth = (panel.width - 52f) * 0.5f;
            GUI.enabled = !isLoading;
            DrawPrimaryButton(new Rect(GameLocale.IsRightToLeft ? panel.xMax - 18f - buttonWidth : panel.x + 18f, panel.yMax - 64f, buttonWidth, 42f),
                GameLocale.Text("مسح وبدء جديد", "Erase & Start"), BeginNewGame);
            DrawSecondaryButton(new Rect(GameLocale.IsRightToLeft ? panel.x + 34f : panel.x + 34f + buttonWidth, panel.yMax - 64f,
                buttonWidth, 42f), GameLocale.Text("إلغاء", "Cancel"),
                () => overwriteConfirmationOpen = false);
            GUI.enabled = true;
        }

        private void LoadSceneWithTransition(string sceneName)
        {
            if (!Application.CanStreamedLevelBeLoaded(sceneName))
            {
                statusMessage = GameLocale.Text(
                    "مشهد اللعب غير موجود في إعدادات البناء. أعد توليد مشاهد التطوير من Unity.",
                    "Gameplay scene is not in Build Settings. Regenerate development scenes in Unity.");
                return;
            }

            isLoading = true;
            StartCoroutine(LoadSceneAfterTransition(sceneName));
        }

        private IEnumerator LoadSceneAfterTransition(string sceneName)
        {
            yield return new WaitForSecondsRealtime(transitionDuration);
            AsyncOperation operation = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
            if (operation == null)
            {
                isLoading = false;
                statusMessage = GameLocale.Text("تعذر بدء تحميل اللعبة.", "Could not start loading the game.");
            }
        }

        private void DrawCredits(Rect safe)
        {
            Rect panel = new Rect(safe.x + safe.width * 0.14f, safe.y + safe.height * 0.22f,
                safe.width * 0.72f, safe.height * 0.56f);
            GUI.Box(panel, GUIContent.none, panelStyle);
            GUI.Label(new Rect(panel.x + 18f, panel.y + 18f, panel.width - 36f, 42f),
                GameLocale.ForDisplay(GameLocale.Text("عن المشروع", "About the Project")), titleStyle);
            GUI.Label(new Rect(panel.x + 22f, panel.y + 80f, panel.width - 44f, 100f),
                GameLocale.ForDisplay(GameLocale.Text(
                    "أصداء الصدع — لعبة تقمّص أدوار وحركة ثلاثية الأبعاد قيد التطوير.\nمشروع مستقل يقوده صاحبه، ويُبنى تدريجياً من أنظمة قابلة للاختبار.",
                    "Echoes of the Rift — a 3D action RPG in development.\nAn independently directed project, being built through testable gameplay systems.")),
                footerStyle);
            if (GUI.Button(new Rect(panel.x + 26f, panel.yMax - 58f, panel.width - 52f, 40f),
                GameLocale.ForDisplay(GameLocale.Text("إغلاق", "Close")), buttonStyle))
                creditsOpen = false;
        }

        private void DrawLoading(Rect safe)
        {
            Rect panel = new Rect(safe.center.x - 150f, safe.center.y - 42f, 300f, 84f);
            GUI.Box(panel, GUIContent.none, panelStyle);
            GUI.Label(new Rect(panel.x + 12f, panel.y + 18f, panel.width - 24f, 48f),
                GameLocale.ForDisplay(GameLocale.Text("جارٍ دخول العالم...", "Entering the world...")), titleStyle);
        }

        private void DrawPrimaryButton(Rect rect, string label, System.Action action)
        {
            Color previous = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0.56f, 0.31f, 0.82f, 0.96f);
            if (GUI.Button(rect, GameLocale.ForDisplay(label), buttonStyle)) action();
            GUI.backgroundColor = previous;
        }

        private void DrawSecondaryButton(Rect rect, string label, System.Action action)
        {
            Color previous = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0.18f, 0.29f, 0.46f, 0.95f);
            if (GUI.Button(rect, GameLocale.ForDisplay(label), buttonStyle)) action();
            GUI.backgroundColor = previous;
        }

        private void EnsureStyles()
        {
            if (titleStyle != null) return;
            titleStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = Mathf.Clamp(Screen.height / 13, 24, 48),
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(0.88f, 0.91f, 1f) },
                wordWrap = true
            };
            subtitleStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = Mathf.Clamp(Screen.height / 45, 11, 18),
                normal = { textColor = new Color(0.68f, 0.76f, 0.9f) },
                wordWrap = true
            };
            buttonStyle = new GUIStyle(GUI.skin.button)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = Mathf.Clamp(Screen.height / 42, 14, 20),
                fontStyle = FontStyle.Bold,
                normal = { textColor = Color.white },
                hover = { textColor = Color.white },
                active = { textColor = Color.white },
                focused = { textColor = Color.white },
                wordWrap = true
            };
            footerStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = Mathf.Clamp(Screen.height / 52, 10, 16),
                normal = { textColor = new Color(0.82f, 0.85f, 0.93f) },
                wordWrap = true
            };
            panelStyle = new GUIStyle(GUI.skin.box);
        }
    }
}