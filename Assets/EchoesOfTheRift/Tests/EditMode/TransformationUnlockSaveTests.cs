using NUnit.Framework;
using UnityEngine;
using EchoesOfTheRift.Save;
using EchoesOfTheRift.Transformations;

namespace EchoesOfTheRift.Tests.EditMode
{
    public sealed class TransformationUnlockSaveTests
    {
        private GameObject owner;
        private TransformationController controller;
        private TransformationDefinition[] definitions;

        [SetUp]
        public void SetUp()
        {
            owner = new GameObject("Transformation unlock save test");
            controller = owner.AddComponent<TransformationController>();
        }

        [TearDown]
        public void TearDown()
        {
            if (owner != null) Object.DestroyImmediate(owner);
            if (definitions == null) return;
            for (int index = 0; index < definitions.Length; index++)
                if (definitions[index] != null)
                    Object.DestroyImmediate(definitions[index]);
        }

        [Test]
        public void RestoreAndCapture_UseFormIdentityNotCatalogueArrayOrder()
        {
            definitions = new[]
            {
                CreateDefinition(TransformationForm.RiftSovereign, "form.rift_sovereign"),
                CreateDefinition(TransformationForm.AstralAscendant, "form.astral_ascendant"),
                CreateDefinition(TransformationForm.RiftAwakening, "form.rift_awakening"),
                CreateDefinition(TransformationForm.WildheartAscension, "form.wildheart_ascension")
            };
            controller.Configure(definitions, null, null, null, null, null);

            var saved = new GameSaveData
            {
                unlockedTransformationIds = new[]
                {
                    "form.rift_sovereign",
                    "form.wildheart_ascension"
                }
            };
            controller.Restore(saved);

            var captured = new GameSaveData();
            controller.Capture(captured);

            CollectionAssert.AreEquivalent(
                new[]
                {
                    "form.rift_awakening",
                    "form.rift_sovereign",
                    "form.wildheart_ascension"
                },
                captured.unlockedTransformationIds);
        }

        [Test]
        public void RestoreCaptureAndUnlock_InvalidEnumValuesAreIgnoredSafely()
        {
            definitions = new[]
            {
                CreateDefinition(TransformationForm.RiftAwakening, "form.rift_awakening"),
                CreateDefinition((TransformationForm)99, "form.invalid")
            };
            controller.Configure(definitions, null, null, null, null, null);

            controller.Restore(new GameSaveData
            {
                unlockedTransformationIds = new[] { "form.invalid" }
            });

            Assert.IsFalse(controller.UnlockForm((TransformationForm)99));
            Assert.IsFalse(controller.Activate((TransformationForm)99));
            Assert.IsFalse(controller.Activate(TransformationForm.WildheartAscension));

            var captured = new GameSaveData();
            controller.Capture(captured);
            CollectionAssert.AreEqual(
                new[] { "form.rift_awakening" },
                captured.unlockedTransformationIds);
        }

        [Test]
        public void Restore_AlwaysKeepsTheIntroductoryFormUnlocked()
        {
            definitions = new[]
            {
                CreateDefinition(TransformationForm.RiftAwakening, "form.rift_awakening"),
                CreateDefinition(TransformationForm.WildheartAscension, "form.wildheart_ascension")
            };
            controller.Configure(definitions, null, null, null, null, null);

            controller.Restore(new GameSaveData
            {
                unlockedTransformationIds = System.Array.Empty<string>()
            });

            var captured = new GameSaveData();
            controller.Capture(captured);
            CollectionAssert.AreEqual(
                new[] { "form.rift_awakening" },
                captured.unlockedTransformationIds);
        }

        [Test]
        public void TransformationDefinition_ClampsNonFiniteStatsAndAuraChannels()
        {
            TransformationDefinition definition =
                ScriptableObject.CreateInstance<TransformationDefinition>();
            try
            {
                definition.Configure(
                    TransformationForm.RiftAwakening,
                    "form.test",
                    "تحول",
                    float.NaN,
                    float.PositiveInfinity,
                    float.NaN,
                    float.NegativeInfinity,
                    float.NaN,
                    new Color(float.NaN, float.PositiveInfinity, -0.5f, float.NegativeInfinity));

                Assert.AreEqual(25f, definition.DurationSeconds);
                Assert.AreEqual(35f, definition.EnergyCost);
                Assert.AreEqual(1f, definition.DamageMultiplier);
                Assert.AreEqual(1f, definition.MovementMultiplier);
                Assert.AreEqual(1f, definition.DamageTakenMultiplier);
                Assert.AreEqual(0.15f, definition.AuraColor.r);
                Assert.AreEqual(0.9f, definition.AuraColor.g);
                Assert.AreEqual(0f, definition.AuraColor.b);
                Assert.AreEqual(1f, definition.AuraColor.a);
            }
            finally
            {
                Object.DestroyImmediate(definition);
            }
        }

        private static TransformationDefinition CreateDefinition(
            TransformationForm form, string id)
        {
            TransformationDefinition definition =
                ScriptableObject.CreateInstance<TransformationDefinition>();
            definition.Configure(
                form, id, "تحول اختبار",
                20f, 10f, 1.2f, 1.1f, 0.8f, Color.cyan);
            return definition;
        }
    }
}
