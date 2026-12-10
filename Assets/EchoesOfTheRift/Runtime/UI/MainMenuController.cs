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

        public void Configure(GameSettingsController gameSettings, string firstPlayableScene)
        {
            settings = gameSettings;
            if (!string.IsNullOrWhiteSpace(firstPlayableScene))
                gameplaySceneName = firstPlayableScene;
        }

        private void Awake()
        {
            if (settings == null) settings = GetComponent<GameSettingsController>();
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
            continueAvailable = SaveService.TryLoad(out _, out _);
        }

        private void OnGUI()
        {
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
            GUI.Label(new Rect(safe.x + 24f, titleTop, panelWidth, 64f),
                GameLocale.Text("أصداء الصدع", "ECHOES OF THE RIFT"), titleStyle);
            GUI.Label(new Rect(safe.x + 24f, titleTop + 60f, panelWidth, 30f),
                GameLocale.Text("حين يستيقظ الصدع، يتردد صدى العالم.", "When the Rift awakens, the world answers."),
                subtitleStyle);

            float buttonWidth = Mathf.Min(340f, safe.width * 0.47f);
            float buttonHeight = Mathf.Clamp(safe.height * 0.13f, 40f, 52f);
            float buttonX = safe.x + 40f;
            float firstY = safe.y + safe.height * 0.43f;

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

            Rect languageRect = new Rect(safe.x + 12f, safe.yMax - 44f, 130f, 34f);
            if (GUI.Button(languageRect, GameLocale.Text("English", "العربية"), buttonStyle))
            {
                GameLocale.SetLanguage(GameLocale.CurrentLanguage == GameLanguage.Arabic
                    ? GameLanguage.English : GameLanguage.Arabic);
            }

            Rect exitRect = new Rect(safe.xMax - 112f, safe.yMax - 44f, 100f, 34f);
            if (GUI.Button(exitRect, GameLocale.Text("خروج", "Exit"), buttonStyle))
                Application.Quit();

            if (!string.IsNullOrEmpty(statusMessage))
                GUI.Label(new Rect(safe.x + 12f, safe.yMax - 82f, safe.width - 24f, 30f),
                    statusMessage, footerStyle);

            if (creditsOpen) DrawCredits(safe);
            if (isLoading) DrawLoading(safe);
            GUI.color = Color.white;
        }

        private void StartNewGame()
        {
            if (!SaveService.DeleteSave(out string error))
            {
                statusMessage = GameLocale.Text("تعذر حذف الحفظ السابق: ", "Could not clear previous save: ") + error;
                return;
            }
            LoadSceneWithTransition(openingSceneName);
        }

        private void ContinueGame()
        {
            if (!SaveService.TryLoad(out _, out string error))
            {
                continueAvailable = false;
                statusMessage = GameLocale.Text("لا يوجد حفظ صالح للمتابعة.", "No valid save is available.") + " " + error;
                return;
            }
            LoadSceneWithTransition(gameplaySceneName);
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
                GameLocale.Text("عن المشروع", "About the Project"), titleStyle);
            GUI.Label(new Rect(panel.x + 22f, panel.y + 80f, panel.width - 44f, 100f),
                GameLocale.Text(
                    "أصداء الصدع — لعبة تقمّص أدوار وحركة ثلاثية الأبعاد قيد التطوير.\nمشروع مستقل يقوده صاحبه، ويُبنى تدريجياً من أنظمة قابلة للاختبار.",
                    "Echoes of the Rift — a 3D action RPG in development.\nAn independently directed project, being built through testable gameplay systems."),
                footerStyle);
            if (GUI.Button(new Rect(panel.x + 26f, panel.yMax - 58f, panel.width - 52f, 40f),
                GameLocale.Text("إغلاق", "Close"), buttonStyle))
                creditsOpen = false;
        }

        private void DrawLoading(Rect safe)
        {
            Rect panel = new Rect(safe.center.x - 150f, safe.center.y - 42f, 300f, 84f);
            GUI.Box(panel, GUIContent.none, panelStyle);
            GUI.Label(new Rect(panel.x + 12f, panel.y + 18f, panel.width - 24f, 48f),
                GameLocale.Text("جارٍ دخول العالم...", "Entering the world..."), titleStyle);
        }

        private void DrawPrimaryButton(Rect rect, string label, System.Action action)
        {
            Color previous = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0.56f, 0.31f, 0.82f, 0.96f);
            if (GUI.Button(rect, label, buttonStyle)) action();
            GUI.backgroundColor = previous;
        }

        private void DrawSecondaryButton(Rect rect, string label, System.Action action)
        {
            Color previous = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0.18f, 0.29f, 0.46f, 0.95f);
            if (GUI.Button(rect, label, buttonStyle)) action();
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