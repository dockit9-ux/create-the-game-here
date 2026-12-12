using NUnit.Framework;
using UnityEngine;
using EchoesOfTheRift.Transformations;

namespace EchoesOfTheRift.Tests.PlayMode
{
    public sealed class TransformationVisualSetPlayModeTests
    {
        private GameObject owner;
        private GameObject baseVisual;
        private GameObject wildheartVisual;
        private GameObject astralVisual;
        private Animator wildheartAnimator;
        private Animator astralAnimator;
        private TransformationVisualSet visualSet;
        private TransformationVisualEntry[] entries;

        [SetUp]
        public void SetUp()
        {
            owner = new GameObject("Transformation visual set test owner");
            baseVisual = CreateVisual("BaseHero");
            wildheartVisual = CreateVisual("WildheartHero");
            astralVisual = CreateVisual("AstralHero");
            wildheartAnimator = wildheartVisual.AddComponent<Animator>();
            astralAnimator = astralVisual.AddComponent<Animator>();

            entries = new[]
            {
                new TransformationVisualEntry
                {
                    Form = TransformationForm.WildheartAscension,
                    VisualRoot = wildheartVisual
                },
                new TransformationVisualEntry
                {
                    Form = TransformationForm.AstralAscendant,
                    VisualRoot = astralVisual
                }
            };

            visualSet = owner.AddComponent<TransformationVisualSet>();
            visualSet.Configure(baseVisual, entries, null);
        }

        [TearDown]
        public void TearDown()
        {
            if (owner != null) Object.DestroyImmediate(owner);
            if (baseVisual != null) Object.DestroyImmediate(baseVisual);
            if (wildheartVisual != null) Object.DestroyImmediate(wildheartVisual);
            if (astralVisual != null) Object.DestroyImmediate(astralVisual);
        }

        [Test]
        public void Configure_UsesTheBaseHeroAndKeepsAllTransformationModelsHidden()
        {
            Assert.IsTrue(baseVisual.activeSelf);
            Assert.IsFalse(wildheartVisual.activeSelf);
            Assert.IsFalse(astralVisual.activeSelf);
            Assert.IsNull(visualSet.ActiveForm);
            Assert.Greater(visualSet.ActiveRenderers.Length, 0);
        }

        [Test]
        public void ActivateForm_ShowsOnlyTheSelectedRigAndReturnsItsRenderers()
        {
            Renderer[] active = visualSet.ActivateForm(TransformationForm.WildheartAscension);

            Assert.IsFalse(baseVisual.activeSelf);
            Assert.IsTrue(wildheartVisual.activeSelf);
            Assert.IsFalse(astralVisual.activeSelf);
            Assert.AreEqual(TransformationForm.WildheartAscension, visualSet.ActiveForm);
            Assert.Greater(active.Length, 0);
            CollectionAssert.AreEqual(
                wildheartVisual.GetComponentsInChildren<Renderer>(true), active);
        }

        [Test]
        public void ActivateForm_ExposesAnimatorFromOnlyTheCurrentlyActiveRig()
        {
            Assert.IsNull(visualSet.ActiveAnimator);

            visualSet.ActivateForm(TransformationForm.WildheartAscension);
            Assert.AreSame(wildheartAnimator, visualSet.ActiveAnimator);

            visualSet.ActivateForm(TransformationForm.AstralAscendant);
            Assert.AreSame(astralAnimator, visualSet.ActiveAnimator);
            Assert.IsFalse(wildheartVisual.activeSelf);

            visualSet.RestoreBaseVisual();
            Assert.IsNull(visualSet.ActiveAnimator);
        }

        [Test]
        public void SwitchingForms_HidesThePreviousRigWithoutDuplicatingVisibleCharacters()
        {
            visualSet.ActivateForm(TransformationForm.WildheartAscension);
            Renderer[] active = visualSet.ActivateForm(TransformationForm.AstralAscendant);

            Assert.IsFalse(baseVisual.activeSelf);
            Assert.IsFalse(wildheartVisual.activeSelf);
            Assert.IsTrue(astralVisual.activeSelf);
            Assert.AreEqual(TransformationForm.AstralAscendant, visualSet.ActiveForm);
            Assert.Greater(active.Length, 0);
        }

        [Test]
        public void RestoreBaseVisual_HidesEveryFormAndRestoresTheOriginalHero()
        {
            visualSet.ActivateForm(TransformationForm.AstralAscendant);
            Renderer[] restored = visualSet.RestoreBaseVisual();

            Assert.IsTrue(baseVisual.activeSelf);
            Assert.IsFalse(wildheartVisual.activeSelf);
            Assert.IsFalse(astralVisual.activeSelf);
            Assert.IsNull(visualSet.ActiveForm);
            CollectionAssert.AreEqual(
                baseVisual.GetComponentsInChildren<Renderer>(true), restored);
        }

        [Test]
        public void ActivateMissingForm_DoesNotHideTheCurrentCharacter()
        {
            visualSet.ActivateForm(TransformationForm.WildheartAscension);
            Renderer[] missing = visualSet.ActivateForm(TransformationForm.RiftSovereign);

            Assert.AreEqual(0, missing.Length);
            Assert.IsFalse(baseVisual.activeSelf);
            Assert.IsTrue(wildheartVisual.activeSelf);
            Assert.IsFalse(astralVisual.activeSelf);
            Assert.AreEqual(TransformationForm.WildheartAscension, visualSet.ActiveForm);
        }

        private GameObject CreateVisual(string name)
        {
            GameObject root = new GameObject(name);
            GameObject mesh = GameObject.CreatePrimitive(PrimitiveType.Cube);
            mesh.name = name + "_Mesh";
            mesh.transform.SetParent(root.transform, false);
            Object.DestroyImmediate(mesh.GetComponent<Collider>());
            return root;
        }
    }
}
