using Godot;

namespace EchoesOfTheRift.Core;

public partial class LocaleService : Node
{
    public static LocaleService Instance { get; private set; } = null!;
    public event Action? LanguageChanged;
    public string CurrentLocale { get; private set; } = "ar";

    private static readonly Dictionary<string, Dictionary<string, string>> Texts = new()
    {
        ["ar"] = new()
        {
            ["game_title"]="أصداء الصدع", ["subtitle"]="رحلة إلى قلب المجهول",
            ["new_game"]="لعبة جديدة", ["continue"]="متابعة", ["load"]="تحميل لعبة", ["exit"]="خروج", ["settings"]="الإعدادات",
            ["language"]="اللغة", ["credits"]="الاعتمادات", ["back"]="عودة", ["save_slot"]="خانة الحفظ",
            ["objective"]="الهدف الحالي", ["health"]="الصحة", ["energy"]="الطاقة",
            ["stamina"]="التحمل", ["level"]="المستوى", ["save"]="حفظ",
            ["pause"]="إيقاف مؤقت", ["resume"]="متابعة اللعب", ["quit"]="القائمة الرئيسية",
            ["attack"]="هجوم", ["heavy"]="ثقيل", ["jump"]="قفز", ["dodge"]="مراوغة",
            ["block"]="صد", ["transform"]="تحول", ["interact"]="تفاعل",
            ["region"]="المنطقة", ["quest"]="مهمة", ["locked"]="مغلق",
            ["first_objective"]="استكشف الغابة وابحث عن أول أثر للصدع.",
            ["loading"]="جارٍ تحميل العالم...", ["quality"]="جودة الرسوم",
            ["low"]="منخفض", ["medium"]="متوسط", ["high"]="عالٍ", ["ultra"]="فائق",
            ["anti_aliasing"]="مضاد التعرج", ["texture_bias"]="تحيز تفاصيل الخامات",
            ["anisotropic_filtering"]="ترشيح الخامات المائل",
            ["saved"]="تم حفظ التقدم", ["save_failed"]="تعذر حفظ التقدم",
            ["defeated"]="لقد سقطت — استعد قواك وحاول مجددًا", ["interact_prompt"]="اضغط للتفاعل"
        },
        ["en"] = new()
        {
            ["game_title"]="ECHOES OF THE RIFT", ["subtitle"]="A journey into the unknown",
            ["new_game"]="New Game", ["continue"]="Continue", ["load"]="Load Game", ["exit"]="Exit", ["settings"]="Settings",
            ["language"]="Language", ["credits"]="Credits", ["back"]="Back", ["save_slot"]="Save Slot",
            ["objective"]="Current Objective", ["health"]="Health", ["energy"]="Energy",
            ["stamina"]="Stamina", ["level"]="Level", ["save"]="Save",
            ["pause"]="Paused", ["resume"]="Resume", ["quit"]="Main Menu",
            ["attack"]="Attack", ["heavy"]="Heavy", ["jump"]="Jump", ["dodge"]="Dodge",
            ["block"]="Block", ["transform"]="Transform", ["interact"]="Interact",
            ["region"]="Region", ["quest"]="Quest", ["locked"]="Locked",
            ["first_objective"]="Explore the forest and seek the first trace of the Rift.",
            ["loading"]="Loading world...", ["quality"]="Graphics quality",
            ["low"]="Low", ["medium"]="Medium", ["high"]="High", ["ultra"]="Ultra",
            ["anti_aliasing"]="Anti-aliasing (0 Off, 1 2x MSAA, 2 4x MSAA, 3 8x MSAA, 4 FXAA, 5 SMAA)",
            ["texture_bias"]="Texture mipmap bias", ["anisotropic_filtering"]="Anisotropic filtering (0–4)",
            ["saved"]="Progress saved", ["save_failed"]="Could not save progress",
            ["defeated"]="You have fallen — recover and try again", ["interact_prompt"]="Tap to interact"
        }
    };

    public override void _EnterTree() => Instance = this;
    public override void _Ready() => SetLanguage(GameState.Instance.Language);

    public string Text(string key) => Texts[CurrentLocale].GetValueOrDefault(key, Texts["ar"].GetValueOrDefault(key, key));

    public void SetLanguage(string locale)
    {
        if (locale is not ("ar" or "en")) return;
        CurrentLocale = locale;
        GameState.Instance.Language = locale;
        TranslationServer.SetLocale(locale);
        LanguageChanged?.Invoke();
    }

    public void ToggleLanguage() => SetLanguage(CurrentLocale == "ar" ? "en" : "ar");
    public bool IsRtl => CurrentLocale == "ar";

    public void ApplyDirection(Control control)
    {
        Control.LayoutDirectionEnum direction = IsRtl
            ? Control.LayoutDirectionEnum.Rtl
            : Control.LayoutDirectionEnum.Ltr;
        control.LayoutDirection = direction;

        // TextDirection is a nested Control enum exposed by text-rendering
        // controls (not a property of the base Control class).
        Control.TextDirection textDirection = IsRtl
            ? Control.TextDirection.Rtl
            : Control.TextDirection.Ltr;
        // TextDirection is exposed by text-rendering controls, not by the
        // base Control class. Apply it to every built-in text control we use in
        // the HUD, menus, journal, dialogue and settings entry fields.
        switch (control)
        {
            case Label label:
                label.TextDirection = textDirection;
                break;
            case RichTextLabel richTextLabel:
                richTextLabel.TextDirection = textDirection;
                break;
            case Button button:
                button.TextDirection = textDirection;
                break;
            case LineEdit lineEdit:
                lineEdit.TextDirection = textDirection;
                break;
            case TextEdit textEdit:
                textEdit.TextDirection = textDirection;
                break;
        }

        foreach (Node child in control.GetChildren())
            if (child is Control nested) ApplyDirection(nested);
    }
}
