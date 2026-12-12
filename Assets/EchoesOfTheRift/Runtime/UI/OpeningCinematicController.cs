using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using EchoesOfTheRift.Localization;

namespace EchoesOfTheRift.UI
{
    [DisallowMultipleComponent]
    public sealed class OpeningCinematicController : MonoBehaviour
    {
        [SerializeField] private Camera cinematicCamera;
        [SerializeField] private Transform hero;
        [SerializeField] private MainMenuBackdropController backdrop;
        [SerializeField] private string gameplaySceneName = "ValidationScene";
        [SerializeField, Min(3f)] private float durationSeconds = 13f;
        [SerializeField, Min(0.1f)] private float fadeDuration = 0.65f;

        private Coroutine playRoutine;
        private float sequenceElapsed;
        private bool isCompleting;
        private bool isLoading;
        private string loadError;
        private GUIStyle captionStyle;
        private GUIStyle skipStyle;

        public float SequenceElapsed => sequenceElapsed;
        public bool IsCompleting => isCompleting;
        public bool IsLoading => isLoading;
        public bool HasLoadError => !string.IsNullOrWhiteSpace(loadError);
        public string LoadError => loadError ?? string.Empty;

        public void SkipIntro()
        {
            if (isCompleting || isLoading) return;
            CompleteAndLoad();
        }

        public void RetryLoading()
        {
            if (isLoading || !HasLoadError) return;
            loadError = null;
            StartCoroutine(FadeAndLoadGameplay());
        }

        public void Configure(Camera camera, Transform heroTarget,
            MainMenuBackdropController riftBackdrop, string nextScene)
        {
            cinematicCamera = camera;
            hero = heroTarget;
            backdrop = riftBackdrop;
            if (!string.IsNullOrWhiteSpace(nextScene)) gameplaySceneName = nextScene;
        }

        private void Awake()
        {
            if (cinematicCamera == null) cinematicCamera = Camera.main;
        }

        private void Start()
        {
            playRoutine = StartCoroutine(PlaySequence());
        }

        private void Update()
        {
            if (isCompleting || isLoading) return;
            bool skip = Keyboard.current != null &&
                (Keyboard.current.spaceKey.wasPressedThisFrame ||
                 Keyboard.current.escapeKey.wasPressedThisFrame);
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
                skip = true;
            if (Touchscreen.current != null &&
                Touchscreen.current.primaryTouch.press.wasPressedThisFrame)
                skip = true;
            if (skip) CompleteAndLoad();
        }

        private IEnumerator PlaySequence()
        {
            yield return null;
            if (cinematicCamera == null) cinematicCamera = Camera.main;
            if (hero == null)
            {
                GameObject actor = GameObject.Find("Opening Cinematic Hero");
                if (actor != null) hero = actor.transform;
            }
            if (backdrop == null) backdrop = FindFirstObjectByType<MainMenuBackdropController>();
            if (cinematicCamera == null || hero == null)
            {
                loadError = GameLocale.Text(
                    "تعذر تشغيل المشهد الافتتاحي؛ سيتم دخول العالم مباشرة.",
                    "Opening scene setup was incomplete; entering the world directly.");
                CompleteAndLoad();
                yield break;
            }

            Vector3 heroFocus = hero.position + Vector3.up * 1.25f;
            Vector3 portalFocus = backdrop != null && backdrop.PortalRoot != null
                ? backdrop.PortalRoot.position
                : hero.position + Vector3.up * 2f + Vector3.forward * 2f;

            Vector3[] cameraOffsets =
            {
                new Vector3(-7.5f, 4.1f, -10.5f),
                new Vector3(-4.2f, 2.6f, -7.2f),
                new Vector3(3.2f, 2.5f, -6.2f),
                new Vector3(0.8f, 1.8f, -4.2f)
            };
            float elapsed = 0f;
            while (elapsed < durationSeconds && !isCompleting)
            {
                elapsed += Time.unscaledDeltaTime;
                sequenceElapsed = elapsed;
                float progress = Mathf.Clamp01(elapsed / durationSeconds);
                float segment = progress * (cameraOffsets.Length - 1);
                int index = Mathf.Clamp(Mathf.FloorToInt(segment), 0, cameraOffsets.Length - 2);
                float local = Mathf.SmoothStep(0f, 1f, segment - index);

                Vector3 from = hero.position + cameraOffsets[index];
                Vector3 to = hero.position + cameraOffsets[index + 1];
                Vector3 desiredPosition = Vector3.Lerp(from, to, local);
                Vector3 lookTarget = progress < 0.36f
                    ? Vector3.Lerp(portalFocus, heroFocus, progress / 0.36f)
                    : heroFocus;

                cinematicCamera.transform.position = Vector3.Lerp(
                    cinematicCamera.transform.position, desiredPosition,
                    1f - Mathf.Exp(-5.5f * Time.unscaledDeltaTime));
                Quaternion desiredRotation = Quaternion.LookRotation(
                    lookTarget - cinematicCamera.transform.position, Vector3.up);
                cinematicCamera.transform.rotation = Quaternion.Slerp(
                    cinematicCamera.transform.rotation, desiredRotation,
                    1f - Mathf.Exp(-4.8f * Time.unscaledDeltaTime));
                cinematicCamera.fieldOfView = Mathf.Lerp(50f, 38f, Mathf.SmoothStep(0f, 1f, progress));

                if (backdrop != null && backdrop.PortalRoot != null)
                {
                    float intensity = progress < 0.55f
                        ? Mathf.Lerp(0.65f, 1.25f, progress / 0.55f)
                        : Mathf.Lerp(1.25f, 0.85f, (progress - 0.55f) / 0.45f);
                    backdrop.SetCinematicIntensity(intensity);
                }
                yield return null;
            }

            CompleteAndLoad();
        }

        private void CompleteAndLoad()
        {
            if (isCompleting || isLoading) return;
            isCompleting = true;
            if (playRoutine != null) StopCoroutine(playRoutine);

            PlayerPrefs.SetInt("eotr.intro.seen", 1);
            PlayerPrefs.Save();
            StartCoroutine(FadeAndLoadGameplay());
        }

        private IEnumerator FadeAndLoadGameplay()
        {
            isLoading = true;
            float elapsed = 0f;
            while (elapsed < fadeDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            if (!Application.CanStreamedLevelBeLoaded(gameplaySceneName))
            {
                isLoading = false;
                loadError = GameLocale.Text(
                    "مشهد اللعب غير موجود في إعدادات البناء.",
                    "Gameplay scene is missing from Build Settings.");
                yield break;
            }

            AsyncOperation operation = SceneManager.LoadSceneAsync(gameplaySceneName, LoadSceneMode.Single);
            if (operation == null)
            {
                isLoading = false;
                loadError = GameLocale.Text("تعذر تحميل العالم.", "Could not load the world.");
            }
        }

        private void OnGUI()
        {
            if (PremiumOpeningCinematicCanvasView.IsActive) return;
            EnsureStyles();
            Rect safeArea = Screen.safeArea;
            Rect safe = new Rect(safeArea.x, Screen.height - safeArea.yMax,
                safeArea.width, safeArea.height);

            float elapsed = sequenceElapsed;
            string caption = elapsed < 3.5f
                ? GameLocale.Text("منذ زمنٍ بعيد، انشق نسيج العالم...", "Long ago, the fabric of the world was torn...")
                : elapsed < 7.5f
                    ? GameLocale.Text("ومن قلب الصدع، بدأ الصدى ينادي.", "And from within the Rift, an echo began to call.")
                    : GameLocale.Text("كان على الحارس أن يختار مصير أثيريا.", "The Warden would decide the fate of Aetheria.");

            GUI.color = new Color(0.02f, 0.03f, 0.07f, isLoading ? 0.82f : 0.25f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;

            if (!isLoading && string.IsNullOrEmpty(loadError))
            {
                GUI.Label(new Rect(safe.x + 24f, safe.yMax - 88f, safe.width - 48f, 56f),
                    GameLocale.ForDisplay(caption), captionStyle);
                if (GUI.Button(new Rect(GameLocale.IsRightToLeft ? safe.x + 16f : safe.xMax - 156f, safe.y + 18f, 140f, 42f),
                    GameLocale.ForDisplay(GameLocale.Text("تخطي المقدمة", "Skip Intro")), skipStyle))
                    CompleteAndLoad();
            }
            else
            {
                string message = isLoading
                    ? GameLocale.Text("جارٍ فتح العالم...", "Opening the world...")
                    : loadError;
                GUI.Label(new Rect(safe.center.x - 210f, safe.center.y - 34f, 420f, 68f),
                    GameLocale.ForDisplay(message), captionStyle);
                if (!isLoading && GUI.Button(new Rect(safe.center.x - 90f,
                    safe.center.y + 40f, 180f, 42f), GameLocale.ForDisplay(GameLocale.Text("دخول العالم", "Enter World")), skipStyle))
                    StartCoroutine(FadeAndLoadGameplay());
            }
        }

        private void EnsureStyles()
        {
            if (captionStyle != null) return;
            captionStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = Mathf.Clamp(Screen.height / 34, 14, 23),
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(0.92f, 0.95f, 1f) },
                wordWrap = true
            };
            skipStyle = new GUIStyle(GUI.skin.button)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = Mathf.Clamp(Screen.height / 58, 11, 16),
                normal = { textColor = Color.white },
                wordWrap = true
            };
        }
    }
}