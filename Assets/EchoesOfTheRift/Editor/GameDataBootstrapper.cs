using UnityEditor;
using EchoesOfTheRift.Abilities;
using UnityEngine;
using EchoesOfTheRift.Combat;
using EchoesOfTheRift.Transformations;

namespace EchoesOfTheRift.Editor
{
    internal static class GameDataBootstrapper
    {
        private const string WeaponFolder = "Assets/EchoesOfTheRift/Data/Weapons";
        private const string TransformationFolder = "Assets/EchoesOfTheRift/Data/Transformations";
        private const string AbilityFolder = "Assets/EchoesOfTheRift/Data/Abilities";

        internal static WeaponDefinition LoadTrainingSword()
        {
            EnsureFolder(WeaponFolder);
            return EnsureWeapon("Weapon_TrainingSword.asset", "weapon.training_sword",
                WeaponCategory.SingleSword, 13f, 27f, 1.25f, 1.45f, 7f);
        }

        internal static TransformationDefinition[] LoadAllTransformations()
        {
            EnsureFolder(TransformationFolder);
            AbilityDefinition[] abilities =
            {
                EnsureAbility("Ability_RiftBlast.asset", "ability.rift_blast", "انفجار الصدع",
                    22f, 5f, 2.5f, 2.1f, 34f),
                EnsureAbility("Ability_Earthbreaker.asset", "ability.earthbreaker", "كاسر الأرض",
                    30f, 7f, 1.8f, 3.0f, 48f),
                EnsureAbility("Ability_NovaBurst.asset", "ability.nova_burst", "انفجار نوفا",
                    42f, 9f, 2.8f, 3.4f, 64f),
                EnsureAbility("Ability_VoidImpact.asset", "ability.void_impact", "صدمة الفراغ",
                    55f, 12f, 3.2f, 3.8f, 82f)
            };

            TransformationDefinition[] forms =
            {
                EnsureTransformation("Transformation_RiftAwakening.asset",
                    TransformationForm.RiftAwakening, "form.rift_awakening", "يقظة الصدع",
                    25f, 35f, 1.30f, 1.12f, 0.82f, new Color(0.05f, 0.90f, 0.78f)),
                EnsureTransformation("Transformation_WildheartAscension.asset",
                    TransformationForm.WildheartAscension, "form.wildheart_ascension", "ارتقاء القلب البري",
                    22f, 40f, 1.55f, 1.05f, 0.70f, new Color(0.88f, 0.32f, 0.08f)),
                EnsureTransformation("Transformation_AstralAscendant.asset",
                    TransformationForm.AstralAscendant, "form.astral_ascendant", "السامي النجمي",
                    20f, 48f, 1.42f, 1.18f, 0.76f, new Color(0.28f, 0.48f, 1.0f)),
                EnsureTransformation("Transformation_RiftSovereign.asset",
                    TransformationForm.RiftSovereign, "form.rift_sovereign", "سيّد الصدع",
                    18f, 60f, 1.85f, 1.22f, 0.62f, new Color(0.86f, 0.12f, 0.94f))
            };

            for (int index = 0; index < forms.Length; index++)
            {
                forms[index].SetUniqueAbility(abilities[index]);
                EditorUtility.SetDirty(forms[index]);
            }
            AssetDatabase.SaveAssets();
            return forms;
        }

        internal static WeaponDefinition[] EnsureAllWeapons()
        {
            EnsureFolder(WeaponFolder);
            return new[]
            {
                EnsureWeapon("Weapon_SingleSword.asset", "weapon.single_sword", WeaponCategory.SingleSword,
                    13f, 27f, 1.2f, 1.45f, 7f),
                EnsureWeapon("Weapon_DualBlades.asset", "weapon.dual_blades", WeaponCategory.DualBlades,
                    8f, 18f, 1.0f, 1.1f, 5f),
                EnsureWeapon("Weapon_Greatsword.asset", "weapon.greatsword", WeaponCategory.Greatsword,
                    21f, 45f, 1.55f, 1.75f, 9f),
                EnsureWeapon("Weapon_Spear.asset", "weapon.spear", WeaponCategory.Spear,
                    12f, 31f, 1.1f, 2.1f, 7f),
                EnsureWeapon("Weapon_Bow.asset", "weapon.bow", WeaponCategory.Bow,
                    14f, 34f, 0.8f, 7f, 8f),
                EnsureWeapon("Weapon_Energy.asset", "weapon.energy", WeaponCategory.EnergyWeapon,
                    16f, 38f, 1.35f, 1.6f, 11f)
            };
        }

        private static WeaponDefinition EnsureWeapon(string fileName, string id,
            WeaponCategory category, float light, float heavy, float radius, float reach, float energy)
        {
            string path = WeaponFolder + "/" + fileName;
            WeaponDefinition asset = AssetDatabase.LoadAssetAtPath<WeaponDefinition>(path);
            if (asset != null) return asset;

            asset = ScriptableObject.CreateInstance<WeaponDefinition>();
            asset.Configure(id, category, light, heavy, radius, reach, energy);
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static AbilityDefinition EnsureAbility(string fileName, string id, string arabicName,
            float cost, float cooldown, float offset, float radius, float damage)
        {
            EnsureFolder(AbilityFolder);
            string path = AbilityFolder + "/" + fileName;
            AbilityDefinition asset = AssetDatabase.LoadAssetAtPath<AbilityDefinition>(path);
            if (asset != null) return asset;

            asset = ScriptableObject.CreateInstance<AbilityDefinition>();
            asset.Configure(id, arabicName, cost, cooldown, offset, radius, damage);
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static TransformationDefinition EnsureTransformation(string fileName,
            TransformationForm form, string id, string arabicName, float duration,
            float cost, float damage, float movement, float defense, Color aura)
        {
            string path = TransformationFolder + "/" + fileName;
            TransformationDefinition asset = AssetDatabase.LoadAssetAtPath<TransformationDefinition>(path);
            if (asset != null) return asset;

            asset = ScriptableObject.CreateInstance<TransformationDefinition>();
            asset.Configure(form, id, arabicName, duration, cost, damage, movement, defense, aura);
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static void EnsureFolder(string folderPath)
        {
            string[] parts = folderPath.Split('/');
            string current = parts[0];
            for (int index = 1; index < parts.Length; index++)
            {
                string next = current + "/" + parts[index];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[index]);
                current = next;
            }
        }
    }
}