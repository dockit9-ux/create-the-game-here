using UnityEngine;
using EchoesOfTheRift.CameraSystem;
using EchoesOfTheRift.Input;
using EchoesOfTheRift.Save;
using EchoesOfTheRift.Localization;
using EchoesOfTheRift.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace EchoesOfTheRift.Settings
{
    public enum MobileQualityPreset { Performance, Balanced, High }
    public enum AudioChannelKind { Music, SoundEffects, Ambience }

    [DisallowMultipleComponent]
    public sealed class GameSettingsController : MonoBehaviour
    {
        private static float musicVolume = 0.8f;
        private static float soundEffectsVolume = 1f;
        private static float ambienceVolume = 0.8f;

        [Header("Connected systems")]
        [SerializeField] private OrbitCameraRig cameraRig;
        [SerializeField] private MobileTouchInput touchInput;
        [SerializeField] private PlayerSaveController saveController;

        [Header("Persisted preferences")]
        [SerializeField] private MobileQualityPreset qualityPreset = MobileQualityPreset.Balanced;
        [SerializeField, Range(30, 60)] private int targetFrameRate = 60;
        [SerializeField, Range(0.02f, 0.25f)] private float cameraSensitivity = 0.09f;
        [SerializeField, Range(0.7f, 1.35f)] private float controlScale = 1f;
        [SerializeField] private bool leftHandedLayout;
        [SerializeField] private bool vibrationEnabled = true;
        [SerializeField] private bool reducedCameraShake = true;
        [SerializeField, Range(0f, 1f)] private float musicLevel = 0.8f;
        [SerializeField, Range(0f, 1f)] private float effectsLevel = 1f;
        [SerializeField, Range(0f, 1f)] private float ambienceLevel = 0.8f;
        [SerializeField, Range(0.65f, 1f)] private float renderScale = 0.9f;
        [SerializeField, Range(0, 2)] private int textureMipmapLimit = 1;
        [SerializeField] private bool shadowsEnabled = true;
        [SerializeField, Range(0, 2)] private int shadowQuality = 1;
        [SerializeField, Range(12f, 55f)] private float shadowDistance = 38f;
        [SerializeField, Range(0.5f, 1.5f)] private float lodDetailScale = 1f;
        [SerializeField] private bool softParticles = true;

        [Header("Runtime interface")]
        [SerializeField] private bool settingsOpen;
        [SerializeField] private bool isPaused;
        [SerializeField] private bool showPauseButton = true;
        private GUIStyle headingStyle;
        private GUIStyle rowStyle;
        private Vector2 settingsScroll;

        public MobileQualityPreset QualityPreset => qualityPreset;
        public int TargetFrameRate => targetFrameRate;
        public bool IsPaused => isPaused;
        public bool IsSettingsOpen => settingsOpen;
        public float ControlScale => controlScale;
        public float CameraSensitivity => cameraSensitivity;
        public bool IsLeftHandedLayout => leftHandedLayout;
        public bool VibrationEnabled => vibrationEnabled;
        public bool ReducedCameraShake => reducedCameraShake;
        public float RenderScale => renderScale;
        public float MusicLevel => musicLevel;
        public float EffectsLevel => effectsLevel;
        public float AmbienceLevel => ambienceLevel;
        public static event System.Action AudioLevelsChanged;

        private void Awake()
        {
            if (touchInput == null) touchInput = GetComponent<MobileTouchInput>();
            if (saveController == null) saveController = GetComponent<PlayerSaveController>();
            ApplyAll();
        }

        private void OnDisable()
        {
            if (isPaused)
            {
                Time.timeScale = 1f;
                AudioListener.pause = false;
                isPaused = false;
            }
        }

        private void Start()
        {
            if (SaveService.TryLoad(out GameSaveData data, out _))
                Restore(data);
            else
                RestoreFromPlayerPrefs();
        }

        public void Configure(OrbitCameraRig camera, MobileTouchInput touch,
            PlayerSaveController save, bool displayPauseButton = true)
        {
            cameraRig = camera;
            touchInput = touch;
            saveController = save;
            showPauseButton = displayPauseButton;
            ApplyAll();
        }

        public void Capture(GameSaveData data)
        {
            if (data == null) return;
            data.qualityPreset = (int)qualityPreset;
            data.targetFrameRate = targetFrameRate;
            data.cameraSensitivity = cameraSensitivity;
            data.controlScale = controlScale;
            data.leftHandedLayout = leftHandedLayout;
            data.vibrationEnabled = vibrationEnabled;
            data.reducedCameraShake = reducedCameraShake;
            data.musicVolume = musicLevel;
            data.soundEffectsVolume = effectsLevel;
            data.ambienceVolume = ambienceLevel;
            data.renderScale = renderScale;
            data.textureMipmapLimit = textureMipmapLimit;
            data.shadowsEnabled = shadowsEnabled;
            data.shadowQuality = shadowQuality;
            data.shadowDistance = shadowDistance;
            data.lodDetailScale = lodDetailScale;
            data.softParticles = softParticles;
        }

        public void Restore(GameSaveData data)
        {
            if (data == null) return;
            qualityPreset = (MobileQualityPreset)Mathf.Clamp(data.qualityPreset, 0, 2);
            targetFrameRate = data.targetFrameRate == 30 ? 30 : 60;
            cameraSensitivity = Mathf.Clamp(data.cameraSensitivity, 0.02f, 0.25f);
            controlScale = Mathf.Clamp(data.controlScale, 0.7f, 1.35f);
            leftHandedLayout = data.leftHandedLayout;
            vibrationEnabled = data.vibrationEnabled;
            reducedCameraShake = data.reducedCameraShake;
            musicLevel = Mathf.Clamp01(data.musicVolume);
            effectsLevel = Mathf.Clamp01(data.soundEffectsVolume);
            ambienceLevel = Mathf.Clamp01(data.ambienceVolume);
            renderScale = Mathf.Clamp(data.renderScale, 0.65f, 1f);
            textureMipmapLimit = Mathf.Clamp(data.textureMipmapLimit, 0, 2);
            shadowsEnabled = data.shadowsEnabled;
            shadowQuality = Mathf.Clamp(data.shadowQuality, 0, 2);
            shadowDistance = Mathf.Clamp(data.shadowDistance, 12f, 55f);
            lodDetailScale = Mathf.Clamp(data.lodDetailScale, 0.5f, 1.5f);
            softParticles = data.softParticles;
            ApplyAll();
        }

        public void SetQualityPreset(MobileQualityPreset value)
        {
            qualityPreset = (MobileQualityPreset)Mathf.Clamp((int)value, 0, 2);
            switch (qualityPreset)
            {
                case MobileQualityPreset.Performance:
                    renderScale = 0.75f;
                    textureMipmapLimit = 2;
                    shadowsEnabled = true;
                    shadowQuality = 0;
                    shadowDistance = 22f;
                    lodDetailScale = 0.7f;
                    softParticles = false;
                    break;
                case MobileQualityPreset.High:
                    renderScale = 1f;
                    textureMipmapLimit = 0;
                    shadowsEnabled = true;
                    shadowQuality = 2;
                    shadowDistance = 55f;
                    lodDetailScale = 1.25f;
                    softParticles = true;
                    break;
                default:
                    renderScale = 0.9f;
                    textureMipmapLimit = 1;
                    shadowsEnabled = true;
                    shadowQuality = 1;
                    shadowDistance = 38f;
                    lodDetailScale = 1f;
                    softParticles = true;
                    break;
            }
            ApplyQuality();
        }

        public void SetTargetFrameRate(int value)
        {
            targetFrameRate = value >= 60 ? 60 : 30;
            Application.targetFrameRate = targetFrameRate;
        }

        public void SetRenderScale(float value)
        {
            renderScale = Mathf.Clamp(value, 0.65f, 1f);
            ApplyQuality();
        }

        public void SetTextureMipmapLimit(int value)
        {
            textureMipmapLimit = Mathf.Clamp(value, 0, 2);
            ApplyQuality();
        }

        public void SetShadowsEnabled(bool value)
        {
            shadowsEnabled = value;
            ApplyQuality();
        }

        public void SetShadowQuality(int value)
        {
            shadowQuality = Mathf.Clamp(value, 0, 2);
            ApplyQuality();
        }

        public void SetShadowDistance(float value)
        {
            shadowDistance = Mathf.Clamp(value, 12f, 55f);
            ApplyQuality();
        }

        public void SetLodDetailScale(float value)
        {
            lodDetailScale = Mathf.Clamp(value, 0.5f, 1.5f);
            ApplyQuality();
        }

        public void SetSoftParticles(bool value)
        {
            softParticles = value;
            ApplyQuality();
        }

        public void SetCameraSensitivity(float value)
        {
            cameraSensitivity = Mathf.Clamp(value, 0.02f, 0.25f);
            cameraRig?.SetTouchSensitivity(cameraSensitivity);
        }

        public void SetControlScale(float value)
        {
            controlScale = Mathf.Clamp(value, 0.7f, 1.35f);
            ApplyTouchPreferences();
        }

        public void SetLeftHandedLayout(bool value)
        {
            leftHandedLayout = value;
            ApplyTouchPreferences();
        }

        public void SetVibration(bool value)
        {
            vibrationEnabled = value;
            ApplyTouchPreferences();
        }

        public void SetReducedCameraShake(bool value)
        {
            reducedCameraShake = value;
            cameraRig?.SetReducedCameraShake(value);
        }

        public void SetMusicVolume(float value)
        {
            musicLevel = Mathf.Clamp01(value);
            ApplyAudioVolumes();
        }

        public void SetEffectsVolume(float value)
        {
            effectsLevel = Mathf.Clamp01(value);
            ApplyAudioVolumes();
        }

        public void SetAmbienceVolume(float value)
        {
            ambienceLevel = Mathf.Clamp01(value);
            ApplyAudioVolumes();
        }

        public void SaveSettings()
        {
            if (saveController != null)
            {
                if (!saveController.SaveNow(out string error))
                    Debug.LogWarning("Settings could not be saved: " + error, this);
                return;
            }

            PlayerPrefs.SetInt("eotr.settings.quality", (int)qualityPreset);
            PlayerPrefs.SetInt("eotr.settings.frameRate", targetFrameRate);
            PlayerPrefs.SetFloat("eotr.settings.cameraSensitivity", cameraSensitivity);
            PlayerPrefs.SetFloat("eotr.settings.controlScale", controlScale);
            PlayerPrefs.SetInt("eotr.settings.leftHanded", leftHandedLayout ? 1 : 0);
            PlayerPrefs.SetInt("eotr.settings.vibration", vibrationEnabled ? 1 : 0);
            PlayerPrefs.SetInt("eotr.settings.reducedShake", reducedCameraShake ? 1 : 0);
            PlayerPrefs.SetFloat("eotr.settings.music", musicLevel);
            PlayerPrefs.SetFloat("eotr.settings.effects", effectsLevel);
            PlayerPrefs.SetFloat("eotr.settings.ambience", ambienceLevel);
            PlayerPrefs.SetFloat("eotr.settings.renderScale", renderScale);
            PlayerPrefs.SetInt("eotr.settings.textureMipmapLimit", textureMipmapLimit);
            PlayerPrefs.SetInt("eotr.settings.shadowsEnabled", shadowsEnabled ? 1 : 0);
            PlayerPrefs.SetInt("eotr.settings.shadowQuality", shadowQuality);
            PlayerPrefs.SetFloat("eotr.settings.shadowDistance", shadowDistance);
            PlayerPrefs.SetFloat("eotr.settings.lodDetailScale", lodDetailScale);
            PlayerPrefs.SetInt("eotr.settings.softParticles", softParticles ? 1 : 0);
            PlayerPrefs.Save();

            // In the main menu there is no player save controller. Update an existing
            // campaign save when present, but never create a Continue entry for settings alone.
            if (SaveService.TryLoad(out GameSaveData existingData, out _))
            {
                Capture(existingData);
                if (!SaveService.TrySave(existingData, out string saveError))
                    Debug.LogWarning("Could not update saved campaign settings: " + saveError, this);
            }
        }

        private void RestoreFromPlayerPrefs()
        {
            qualityPreset = (MobileQualityPreset)Mathf.Clamp(
                PlayerPrefs.GetInt("eotr.settings.quality", (int)MobileQualityPreset.Balanced), 0, 2);
            targetFrameRate = PlayerPrefs.GetInt("eotr.settings.frameRate", 60) == 30 ? 30 : 60;
            cameraSensitivity = Mathf.Clamp(PlayerPrefs.GetFloat("eotr.settings.cameraSensitivity", 0.09f), 0.02f, 0.25f);
            controlScale = Mathf.Clamp(PlayerPrefs.GetFloat("eotr.settings.controlScale", 1f), 0.7f, 1.35f);
            leftHandedLayout = PlayerPrefs.GetInt("eotr.settings.leftHanded", 0) != 0;
            vibrationEnabled = PlayerPrefs.GetInt("eotr.settings.vibration", 1) != 0;
            reducedCameraShake = PlayerPrefs.GetInt("eotr.settings.reducedShake", 1) != 0;
            musicLevel = Mathf.Clamp01(PlayerPrefs.GetFloat("eotr.settings.music", 0.8f));
            effectsLevel = Mathf.Clamp01(PlayerPrefs.GetFloat("eotr.settings.effects", 1f));
            ambienceLevel = Mathf.Clamp01(PlayerPrefs.GetFloat("eotr.settings.ambience", 0.8f));
            renderScale = Mathf.Clamp(PlayerPrefs.GetFloat("eotr.settings.renderScale", 0.9f), 0.65f, 1f);
            textureMipmapLimit = Mathf.Clamp(PlayerPrefs.GetInt("eotr.settings.textureMipmapLimit", 1), 0, 2);
            shadowsEnabled = PlayerPrefs.GetInt("eotr.settings.shadowsEnabled", 1) != 0;
            shadowQuality = Mathf.Clamp(PlayerPrefs.GetInt("eotr.settings.shadowQuality", 1), 0, 2);
            shadowDistance = Mathf.Clamp(PlayerPrefs.GetFloat("eotr.settings.shadowDistance", 38f), 12f, 55f);
            lodDetailScale = Mathf.Clamp(PlayerPrefs.GetFloat("eotr.settings.lodDetailScale", 1f), 0.5f, 1.5f);
            softParticles = PlayerPrefs.GetInt("eotr.settings.softParticles", 1) != 0;
            ApplyAll();
        }

        private void ApplyAll()
        {
            ApplyQuality();
            ApplyTouchPreferences();
            SetCameraSensitivity(cameraSensitivity);
            cameraRig?.SetReducedCameraShake(reducedCameraShake);
            ApplyAudioVolumes();
        }

        private void ApplyQuality()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = targetFrameRate;
            QualitySettings.globalTextureMipmapLimit = textureMipmapLimit;
            QualitySettings.softParticles = softParticles;

            float presetLodBias;
            switch (qualityPreset)
            {
                case MobileQualityPreset.Performance:
                    presetLodBias = 0.65f;
                    QualitySettings.antiAliasing = 0;
                    QualitySettings.maximumLODLevel = 1;
                    break;
                case MobileQualityPreset.High:
                    presetLodBias = 1.35f;
                    QualitySettings.antiAliasing = 4;
                    QualitySettings.maximumLODLevel = 0;
                    break;
                default:
                    presetLodBias = 1f;
                    QualitySettings.antiAliasing = 2;
                    QualitySettings.maximumLODLevel = 0;
                    break;
            }

            QualitySettings.lodBias = presetLodBias * lodDetailScale;
            QualitySettings.shadows = !shadowsEnabled ? ShadowQuality.Disable : ShadowQuality.All;
            QualitySettings.shadowResolution = shadowQuality <= 0 ? ShadowResolution.Low
                : shadowQuality == 1 ? ShadowResolution.Medium : ShadowResolution.High;
            QualitySettings.shadowDistance = shadowsEnabled ? shadowDistance : 0f;

            UniversalRenderPipelineAsset activeUrp =
                GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (activeUrp != null)
                activeUrp.renderScale = renderScale;
        }

        private void ApplyTouchPreferences()
        {
            touchInput?.SetControlPreferences(leftHandedLayout, controlScale, vibrationEnabled);
        }

        private void ApplyAudioVolumes()
        {
            musicVolume = musicLevel;
            soundEffectsVolume = effectsLevel;
            ambienceVolume = ambienceLevel;
            AudioLevelsChanged?.Invoke();
        }

        public static float VolumeFor(AudioChannelKind channel)
        {
            switch (channel)
            {
                case AudioChannelKind.Music: return musicVolume;
                case AudioChannelKind.SoundEffects: return soundEffectsVolume;
                default: return ambienceVolume;
            }
        }

        private void OnGUI()
        {
            if (PremiumMainMenuCanvasView.IsActive || PremiumGameplayCanvasView.IsActive) return;
            EnsureStyles();
            GameLocale.ApplyTextAlignment(headingStyle, TextAnchor.MiddleLeft, TextAnchor.MiddleRight);
            GameLocale.ApplyTextAlignment(rowStyle, TextAnchor.MiddleLeft, TextAnchor.MiddleRight);
            Rect safe = SafeGuiArea();
            if (GUI.Button(new Rect(GameLocale.IsRightToLeft ? safe.x + 12f : safe.xMax - 132f, safe.y + 12f, 120f, 40f),
                GameLocale.ForDisplay(GameLocale.Text("الإعدادات", "Settings"))))
                settingsOpen = !settingsOpen;

            if (showPauseButton && GUI.Button(new Rect(GameLocale.IsRightToLeft ? safe.xMax - 120f : safe.x + 12f, safe.y + 122f, 108f, 40f),
                GameLocale.ForDisplay(isPaused ? GameLocale.Text("متابعة", "Resume") : GameLocale.Text("إيقاف مؤقت", "Pause"))))
                TogglePause();

            if (!settingsOpen && !isPaused) return;

            float panelWidth = Mathf.Min(520f, safe.width - 20f);
            float panelHeight = Mathf.Min(570f, safe.height - 20f);
            Rect panel = new Rect(safe.center.x - panelWidth * 0.5f,
                safe.center.y - panelHeight * 0.5f, panelWidth, panelHeight);
            GUI.Box(panel, GUIContent.none);
            GUI.Label(new Rect(panel.x + 16f, panel.y + 10f, panel.width - 32f, 32f),
                GameLocale.ForDisplay(GameLocale.Text("إعدادات اللعبة", "Game Settings")), headingStyle);

            Rect view = new Rect(panel.x + 8f, panel.y + 48f, panel.width - 16f, panel.height - 104f);
            Rect content = new Rect(0f, 0f, view.width - 22f, 720f);
            settingsScroll = GUI.BeginScrollView(view, settingsScroll, content);
            float y = 6f;
            DrawSectionLabel(content, ref y, GameLocale.Text("الرسوم والأداء", "Graphics & Performance"));
            DrawChoiceRow(content, ref y, GameLocale.Text("الجودة", "Quality"),
                GameLocale.Text("أداء", "Performance"), GameLocale.Text("متوازن", "Balanced"),
                GameLocale.Text("عالٍ", "High"), (int)qualityPreset,
                index => SetQualityPreset((MobileQualityPreset)index));
            DrawChoiceRow(content, ref y, GameLocale.Text("معدل الإطارات", "Frame rate"),
                "30 FPS", "60 FPS", string.Empty, targetFrameRate == 60 ? 1 : 0,
                index => SetTargetFrameRate(index == 0 ? 30 : 60));

            DrawSectionLabel(content, ref y, GameLocale.Text("تفاصيل الرسوم", "Graphics Details"));
            DrawSliderRow(content, ref y, GameLocale.Text("مقياس دقة الرسم", "Render scale"), renderScale, 0.65f, 1f, SetRenderScale, "0.00");
            DrawChoiceRow(content, ref y, GameLocale.Text("دقة الخامات", "Texture mipmaps"), GameLocale.Text("كاملة", "Full"), GameLocale.Text("نصف", "Half"), GameLocale.Text("ربع", "Quarter"), textureMipmapLimit, SetTextureMipmapLimit);
            DrawToggleRow(content, ref y, GameLocale.Text("الظلال", "Shadows"), shadowsEnabled, SetShadowsEnabled);
            DrawChoiceRow(content, ref y, GameLocale.Text("جودة الظلال", "Shadow quality"), GameLocale.Text("منخفضة", "Low"), GameLocale.Text("متوسطة", "Medium"), GameLocale.Text("عالية", "High"), shadowQuality, SetShadowQuality);
            DrawSliderRow(content, ref y, GameLocale.Text("مسافة الظلال", "Shadow distance"), shadowDistance, 12f, 55f, SetShadowDistance, "0");
            DrawSliderRow(content, ref y, GameLocale.Text("تفاصيل النماذج البعيدة", "Distant LOD detail"), lodDetailScale, 0.5f, 1.5f, SetLodDetailScale, "0.00");
            DrawToggleRow(content, ref y, GameLocale.Text("تنعيم الجسيمات", "Soft particles"), softParticles, SetSoftParticles);

            DrawSectionLabel(content, ref y, GameLocale.Text("التحكم والكاميرا", "Controls & Camera"));
            DrawSliderRow(content, ref y, GameLocale.Text("حساسية الكاميرا", "Camera sensitivity"),
                cameraSensitivity, 0.02f, 0.25f, SetCameraSensitivity, "0.00");
            DrawSliderRow(content, ref y, GameLocale.Text("حجم أزرار اللمس", "Touch control size"),
                controlScale, 0.7f, 1.35f, SetControlScale, "0.00");
            DrawToggleRow(content, ref y, GameLocale.Text("تخطيط اليد اليسرى", "Left-handed layout"),
                leftHandedLayout, SetLeftHandedLayout);
            DrawToggleRow(content, ref y, GameLocale.Text("الاهتزاز", "Vibration"),
                vibrationEnabled, SetVibration);
            DrawToggleRow(content, ref y, GameLocale.Text("تقليل اهتزاز الكاميرا", "Reduced camera shake"),
                reducedCameraShake, SetReducedCameraShake);

            DrawSectionLabel(content, ref y, GameLocale.Text("الصوت", "Audio"));
            DrawSliderRow(content, ref y, GameLocale.Text("الموسيقى", "Music"),
                musicLevel, 0f, 1f, SetMusicVolume, "0%");
            DrawSliderRow(content, ref y, GameLocale.Text("المؤثرات", "Sound effects"),
                effectsLevel, 0f, 1f, SetEffectsVolume, "0%");
            DrawSliderRow(content, ref y, GameLocale.Text("الأجواء", "Ambient"),
                ambienceLevel, 0f, 1f, SetAmbienceVolume, "0%");
            GUI.EndScrollView();

            if (GUI.Button(new Rect(panel.x + 16f, panel.yMax - 46f, panel.width - 32f, 34f),
                GameLocale.ForDisplay(GameLocale.Text("حفظ وإغلاق", "Save & Close"))))
            {
                SaveSettings();
                settingsOpen = false;
            }
        }

        public void PauseGame()
        {
            if (!isPaused) TogglePause();
        }

        public void ResumeGame()
        {
            if (isPaused) TogglePause();
        }

        public void OpenSettings()
        {
            settingsOpen = true;
        }

        public void CloseSettings()
        {
            if (!settingsOpen) return;
            settingsOpen = false;
            SaveSettings();
        }

        private void TogglePause()
        {
            isPaused = !isPaused;
            touchInput?.SetInputBlocked(isPaused);
            Time.timeScale = isPaused ? 0f : 1f;
            AudioListener.pause = isPaused;
            if (isPaused) SaveSettings();
        }

        private static Rect SafeGuiArea()
        {
            Rect safe = Screen.safeArea;
            return new Rect(safe.x, Screen.height - safe.yMax, safe.width, safe.height);
        }

        private void EnsureStyles()
        {
            if (headingStyle != null) return;
            headingStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.Clamp(Screen.height / 42, 14, 22),
                fontStyle = FontStyle.Bold,
                wordWrap = true
            };
            rowStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.Clamp(Screen.height / 58, 10, 16),
                wordWrap = true
            };
        }

        private void DrawSectionLabel(Rect panel, ref float y, string text)
        {
            GUI.Label(new Rect(panel.x + 16f, y, panel.width - 32f, 24f), GameLocale.ForDisplay(text), headingStyle);
            y += 26f;
        }

        private void DrawChoiceRow(Rect panel, ref float y, string label, string first,
            string second, string third, int selected, System.Action<int> change)
        {
            GUI.Label(new Rect(GameLocale.IsRightToLeft ? panel.xMax - 154f : panel.x + 16f, y, 138f, 30f), GameLocale.ForDisplay(label), rowStyle);
            float x = GameLocale.IsRightToLeft ? panel.x + 18f : panel.x + 156f;
            float buttonWidth = (panel.width - 184f) / (string.IsNullOrEmpty(third) ? 2f : 3f);
            string[] labels = string.IsNullOrEmpty(third)
                ? new[] { first, second } : new[] { first, second, third };
            for (int index = 0; index < labels.Length; index++)
            {
                if (GUI.Button(new Rect(x + (GameLocale.IsRightToLeft ? labels.Length - 1 - index : index) * buttonWidth, y, buttonWidth - 4f, 30f),
                    GameLocale.ForDisplay(labels[index])))
                    change(index);
            }
            y += 34f;
        }

        private void DrawSliderRow(Rect panel, ref float y, string label, float value,
            float minimum, float maximum, System.Action<float> change, string format)
        {
            GUI.Label(new Rect(GameLocale.IsRightToLeft ? panel.xMax - 166f : panel.x + 16f, y, 150f, 28f), GameLocale.ForDisplay(label), rowStyle);
            float sliderX = GameLocale.IsRightToLeft ? panel.x + 78f : panel.x + 164f;
            float sliderWidth = panel.width - 242f;
            float next = GUI.HorizontalSlider(new Rect(sliderX, y + 9f, sliderWidth, 20f),
                value, minimum, maximum);
            GUI.Label(new Rect(GameLocale.IsRightToLeft ? panel.x + 16f : panel.xMax - 68f, y, 54f, 28f),
                GameLocale.ForDisplay(format == "0%" ? Mathf.RoundToInt(next * 100f).ToString() + "%" : next.ToString(format)),
                rowStyle);
            if (!Mathf.Approximately(next, value)) change(next);
            y += 30f;
        }

        private void DrawToggleRow(Rect panel, ref float y, string label, bool value,
            System.Action<bool> change)
        {
            GUI.Label(new Rect(GameLocale.IsRightToLeft ? panel.x + 122f : panel.x + 16f, y, panel.width - 138f, 28f), GameLocale.ForDisplay(label), rowStyle);
            if (GUI.Button(new Rect(GameLocale.IsRightToLeft ? panel.x + 16f : panel.xMax - 112f, y, 96f, 28f),
                GameLocale.ForDisplay(value ? GameLocale.Text("مفعّل", "On") : GameLocale.Text("متوقف", "Off"))))
                change(!value);
            y += 30f;
        }
    }

}
