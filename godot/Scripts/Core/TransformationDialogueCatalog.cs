using System;
using System.Collections.Generic;
using System.Linq;

namespace EchoesOfTheRift.Core;

public sealed record TransformationSubtitleLine(
    float StartSeconds,
    float HoldSeconds,
    string SpeakerArabic,
    string SpeakerEnglish,
    string TextArabic,
    string TextEnglish);

/// <summary>
/// Four distinct Arabic/English story beats for the transformation cinematics.
/// These are on-screen subtitle performances; they do not imply recorded voice acting.
/// </summary>
public static class TransformationDialogueCatalog
{
    private static readonly IReadOnlyDictionary<string, TransformationSubtitleLine[]> Scripts =
        new Dictionary<string, TransformationSubtitleLine[]>(StringComparer.Ordinal)
        {
            ["rift_awakening"] =
            [
                new(0.05f, 0.72f, "صدى الصدع", "Rift Echo",
                    "لا تخف من النداء الأول...", "Do not fear the first call..."),
                new(0.98f, 0.78f, "صدى الصدع", "Rift Echo",
                    "الأرض تتذكر اسمك.", "The earth remembers your name."),
                new(2.12f, 0.78f, "صدى الصدع", "Rift Echo",
                    "انهض، فما زال في العالم أمل.", "Rise. There is still hope in this world.")
            ],
            ["wildheart_ascension"] =
            [
                new(0.05f, 0.78f, "روح الجذور", "Spirit of the Roots",
                    "أصغِ إلى نبض ما زال حياً...", "Listen to what still lives..."),
                new(1.02f, 0.82f, "روح الجذور", "Spirit of the Roots",
                    "كل غصن يحمل ذكرى، وكل جذر يحمل وعداً.", "Every branch carries a memory; every root, a promise."),
                new(2.18f, 0.82f, "روح الجذور", "Spirit of the Roots",
                    "احمل الغابة، ولا تدعها تنكسر.", "Carry the forest. Do not let it break.")
            ],
            ["astral_ascendant"] =
            [
                new(0.05f, 0.78f, "مرشدة النجوم", "Star Guide",
                    "النجوم لا تمنح الطريق لمن يطلب القوة...", "The stars do not reveal the way to those who seek power..."),
                new(1.02f, 0.82f, "مرشدة النجوم", "Star Guide",
                    "بل لمن يجرؤ على رؤية الحقيقة.", "But to those who dare to see the truth."),
                new(2.18f, 0.82f, "مرشدة النجوم", "Star Guide",
                    "دع النور يقود خطوتك الأخيرة.", "Let the light guide your next step.")
            ],
            ["rift_sovereign"] =
            [
                new(0.05f, 0.82f, "صوت ما وراء الصدع", "Voice Beyond the Rift",
                    "كل باب له ثمن...", "Every gate demands a price..."),
                new(1.04f, 0.84f, "صوت ما وراء الصدع", "Voice Beyond the Rift",
                    "وليس كل انتصار يعني النجاة.", "And not every victory means survival."),
                new(2.22f, 0.86f, "صوت ما وراء الصدع", "Voice Beyond the Rift",
                    "اختر ما سيبقى بعد الصمت.", "Choose what will remain after the silence.")
            ]
        };

    public static IReadOnlyList<string> FormIds => Scripts.Keys.ToArray();

    public static IReadOnlyList<TransformationSubtitleLine> GetLines(string formId) =>
        Scripts.TryGetValue(formId, out TransformationSubtitleLine[]? lines)
            ? lines
            : Scripts["rift_awakening"];

    public static bool Validate(out string reason)
    {
        if (Scripts.Count != 4 ||
            Scripts.Values.Any(lines => lines.Length != 3) ||
            Scripts.Values.Select(lines => string.Join("|", lines.Select(line => line.TextEnglish)))
                .Distinct(StringComparer.Ordinal).Count() != 4)
        {
            reason = "Each transformation must have a unique three-line cinematic subtitle script.";
            return false;
        }

        foreach (TransformationSubtitleLine[] lines in Scripts.Values)
        {
            for (int index = 0; index < lines.Length; index++)
            {
                TransformationSubtitleLine line = lines[index];
                if (line.StartSeconds < 0 ||
                    line.HoldSeconds < .25f ||
                    string.IsNullOrWhiteSpace(line.SpeakerArabic) ||
                    string.IsNullOrWhiteSpace(line.SpeakerEnglish) ||
                    string.IsNullOrWhiteSpace(line.TextArabic) ||
                    string.IsNullOrWhiteSpace(line.TextEnglish) ||
                    (index > 0 && line.StartSeconds <= lines[index - 1].StartSeconds))
                {
                    reason = "Transformation subtitles contain an invalid time, speaker, order or localized line.";
                    return false;
                }
            }
        }

        reason = "";
        return true;
    }
}
