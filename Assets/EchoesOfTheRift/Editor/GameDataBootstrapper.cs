using UnityEditor;
using EchoesOfTheRift.Abilities;
using UnityEngine;
using EchoesOfTheRift.Combat;
using EchoesOfTheRift.Transformations;
using EchoesOfTheRift.Progression;
using EchoesOfTheRift.Quests;
using EchoesOfTheRift.World;
using EchoesOfTheRift.NPCs;
using EchoesOfTheRift.Bosses;
using EchoesOfTheRift.Inventory;
using EchoesOfTheRift.Crafting;
using EchoesOfTheRift.Localization;

namespace EchoesOfTheRift.Editor
{
    internal static class GameDataBootstrapper
    {
        private const string WeaponFolder = "Assets/EchoesOfTheRift/Data/Weapons";
        private const string TransformationFolder = "Assets/EchoesOfTheRift/Data/Transformations";
        private const string AbilityFolder = "Assets/EchoesOfTheRift/Data/Abilities";
        private const string SkillFolder = "Assets/EchoesOfTheRift/Data/Skills";
        private const string QuestFolder = "Assets/EchoesOfTheRift/Data/Quests";
        private const string RegionFolder = "Assets/EchoesOfTheRift/Data/Regions";
        private const string NPCFolder = "Assets/EchoesOfTheRift/Data/NPCs";
        private const string BossFolder = "Assets/EchoesOfTheRift/Data/Bosses";
        private const string ItemFolder = "Assets/EchoesOfTheRift/Data/Items";
        private const string ArmourFolder = "Assets/EchoesOfTheRift/Data/Armour";
        private const string MapFolder = "Assets/EchoesOfTheRift/Data/Map";
        private const string CraftingFolder = "Assets/EchoesOfTheRift/Data/Crafting";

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
                EnsureAbility("Ability_RiftBlast.asset", "ability.rift_blast", "انفجار الصدع", "Rift Blast",
                    22f, 5f, 2.5f, 2.1f, 34f),
                EnsureAbility("Ability_Earthbreaker.asset", "ability.earthbreaker", "كاسر الأرض", "Earthbreaker",
                    30f, 7f, 1.8f, 3.0f, 48f),
                EnsureAbility("Ability_NovaBurst.asset", "ability.nova_burst", "انفجار نوفا", "Nova Burst",
                    42f, 9f, 2.8f, 3.4f, 64f),
                EnsureAbility("Ability_VoidImpact.asset", "ability.void_impact", "صدمة الفراغ", "Void Impact",
                    55f, 12f, 3.2f, 3.8f, 82f)
            };
            abilities[0].ConfigureBehavior(AbilityBehavior.ForwardBlast, 12f, 0f, 4f, 1f, 0f, 0f, 0, new Color(0.05f, 0.9f, 0.8f));
            abilities[1].ConfigureBehavior(AbilityBehavior.GroundShockwave, 12f, 0f, 8f, 1f, 0f, 0f, 0, new Color(0.9f, 0.3f, 0.08f));
            abilities[2].ConfigureBehavior(AbilityBehavior.RadialBurst, 12f, 0f, 7f, 1f, 0f, 0f, 0, new Color(0.3f, 0.5f, 1f));
            abilities[3].ConfigureBehavior(AbilityBehavior.DelayedImpact, 12f, 0f, 10f, 1f, 0f, 1.1f, 0, new Color(0.7f, 0.1f, 0.9f));

            TransformationDefinition[] forms =
            {
                EnsureTransformation("Transformation_RiftAwakening.asset",
                    TransformationForm.RiftAwakening, "form.rift_awakening", "يقظة الصدع", "Rift Awakening",
                    25f, 35f, 1.30f, 1.12f, 0.82f, new Color(0.05f, 0.90f, 0.78f)),
                EnsureTransformation("Transformation_WildheartAscension.asset",
                    TransformationForm.WildheartAscension, "form.wildheart_ascension", "ارتقاء القلب البري", "Wildheart Ascension",
                    22f, 40f, 1.55f, 1.05f, 0.70f, new Color(0.88f, 0.32f, 0.08f),
                    unlockBossId: "boss.verdant_guardian"),
                EnsureTransformation("Transformation_AstralAscendant.asset",
                    TransformationForm.AstralAscendant, "form.astral_ascendant", "السامي النجمي", "Astral Ascendant",
                    20f, 48f, 1.42f, 1.18f, 0.76f, new Color(0.28f, 0.48f, 1.0f),
                    unlockBossId: "boss.frost_warden"),
                EnsureTransformation("Transformation_RiftSovereign.asset",
                    TransformationForm.RiftSovereign, "form.rift_sovereign", "سيّد الصدع", "Rift Sovereign",
                    18f, 60f, 1.85f, 1.22f, 0.62f, new Color(0.86f, 0.12f, 0.94f),
                    unlockBossId: "boss.mire_oracle")
            };

            for (int index = 0; index < forms.Length; index++)
            {
                forms[index].SetUniqueAbility(abilities[index]);
                EditorUtility.SetDirty(forms[index]);
            }
            AssetDatabase.SaveAssets();
            return forms;
        }

        internal static AbilityDefinition[] LoadSpecialTechniqueCatalogue()
        {
            TransformationDefinition[] forms = LoadAllTransformations();
            AbilityDefinition spiralCore = EnsureAbility("Ability_SpiralCore.asset",
                "ability.spiral_core", "النواة الحلزونية", "Spiral Core", 18f, 4.5f, 0.6f, 0.4f, 26f);
            spiralCore.ConfigureBehavior(AbilityBehavior.Projectile, 13f, 0f, 2.5f, 1f, 0f, 0f, 1,
                new Color(0.08f, 0.85f, 1f));

            AbilityDefinition shadowFlash = EnsureAbility("Ability_ShadowFlash.asset",
                "ability.shadow_flash", "وميض الظل", "Shadow Flash", 24f, 6f, 0.5f, 2.1f, 39f);
            shadowFlash.ConfigureBehavior(AbilityBehavior.DashStrike, 14f, 6.2f, 5f, 1f, 0f, 0f, 0,
                new Color(0.25f, 0.12f, 0.48f));

            AbilityDefinition astralEdge = EnsureAbility("Ability_AstralEdge.asset",
                "ability.astral_edge", "النصل النجمي", "Astral Edge", 28f, 11f, 0f, 1f, 0f);
            astralEdge.ConfigureBehavior(AbilityBehavior.WeaponEnhancement, 14f, 0f, 0f, 1.65f, 9f, 0f, 0,
                new Color(0.35f, 0.65f, 1f));

            AbilityDefinition celestialSpear = EnsureAbility("Ability_CelestialSpear.asset",
                "ability.celestial_spear", "الرمح السماوي", "Celestial Spear", 38f, 9f, 0.7f, 0.3f, 62f);
            celestialSpear.ConfigureBehavior(AbilityBehavior.PiercingProjectile, 22f, 0f, 7f, 1f, 0f, 0f, 4,
                new Color(0.9f, 0.85f, 0.45f));

            AbilityDefinition[] catalogue = new[]
            {
                spiralCore,
                EnsureAbility("Ability_RiftBlast.asset", "ability.rift_blast", "انفجار الصدع", "Rift Blast", 22f, 5f, 2.5f, 2.1f, 34f),
                shadowFlash,
                EnsureAbility("Ability_Earthbreaker.asset", "ability.earthbreaker", "كاسر الأرض", "Earthbreaker", 30f, 7f, 1.8f, 3f, 48f),
                astralEdge,
                EnsureAbility("Ability_NovaBurst.asset", "ability.nova_burst", "انفجار نوفا", "Nova Burst", 42f, 9f, 2.8f, 3.4f, 64f),
                celestialSpear,
                EnsureAbility("Ability_VoidImpact.asset", "ability.void_impact", "صدمة الفراغ", "Void Impact", 55f, 12f, 3.2f, 3.8f, 82f)
            };
            AssetDatabase.SaveAssets();
            return catalogue;
        }

        internal static NPCDefinition[] LoadStoryNPCs()
        {
            EnsureFolder(NPCFolder);
            return new[]
            {
                EnsureStoryNPC("NPC_Mira.asset", "npc.mira",
                    "ميرا حارسة الأطلال", "Mira, Keeper of the Ruins",
                    new[]
                    {
                        new LocalizedLine { arabic = "أخيراً وصل حامل العلامة. الغابة تهمس باسمك منذ أن انشقّ الصدع.",
                            english = "At last, the bearer of the mark has arrived. The forest has whispered your name since the Rift opened." },
                        new LocalizedLine { arabic = "اهزم مخلوقين من مخلوقات الصدع وافتح الصندوق القديم؛ فقد تركت لك فيه مورداً يساعدك.",
                            english = "Defeat two Rift creatures and open the ancient cache; I left supplies there to help you." },
                        new LocalizedLine { arabic = "هذه أولى خطواتك. لا تثق بكل ما تسمعه من الصدع.",
                            english = "This is only your first step. Do not trust everything you hear from the Rift." }
                    }, "quest.first_echoes"),
                EnsureStoryNPC("NPC_Rami.asset", "npc.rami",
                    "رامي صياد الصدع", "Rami, Rift Hunter",
                    new[]
                    {
                        new LocalizedLine { arabic = "انحسر الخطر الأول، لكنه لم ينتهِ. ما زالت آثار المخلوقات تظهر قرب الممر الشمالي.",
                            english = "The first threat has faded, but it is not over. Creature tracks still appear near the northern pass." },
                        new LocalizedLine { arabic = "أحتاج منك صيد مخلوقين آخرين. لا تقترب منهما دون استعداد.",
                            english = "I need you to hunt two more creatures. Do not approach them unprepared." }
                    }, "quest.rift_hunt"),
                EnsureStoryNPC("NPC_Sahar.asset", "npc.sahar",
                    "سحر باحثة الآثار", "Sahar, Relic Scholar",
                    new[]
                    {
                        new LocalizedLine { arabic = "الشظايا التي تتساقط من الصدع تحمل نمطاً لا أفهمه بعد.",
                            english = "The shards falling from the Rift carry a pattern I do not yet understand." },
                        new LocalizedLine { arabic = "اجمع شظيتين نظيفتين من الغابة وسأكافئك على العينة.",
                            english = "Gather two clean shards from the forest and I will reward you for the samples." }
                    }, "quest.shards_for_scholar"),
                EnsureStoryNPC("NPC_Nabil.asset", "npc.nabil",
                    "نبيل رسام الخرائط", "Nabil, Cartographer",
                    new[]
                    {
                        new LocalizedLine { arabic = "هناك جسر حجري قديم في الشمال، لكنه غاب عن الخرائط الجديدة.",
                            english = "There is an ancient stone bridge to the north, but it has vanished from the newer maps." },
                        new LocalizedLine { arabic = "اعثر عليه وأعد لي وصفاً للطريق. أحتاج إلى تحديث خريطتي.",
                            english = "Find it and bring me a description of the route. I need to update my map." }
                    }, "quest.old_bridge"),
                EnsureStoryNPC("NPC_Marek.asset", "npc.ember.marek",
                    "مَرْكِن حارس المسبك", "Marek, Keeper of the Forge",
                    new[]
                    {
                        new LocalizedLine { arabic = "المسبك القديم ابتلعه الرماد، لكن قلبه ما زال ينبض تحت الصخور.",
                            english = "Ash swallowed the old forge, but its heart still beats beneath the rock." },
                        new LocalizedLine { arabic = "اجمع قلبين من الجمر واكشف مدخل المسبك لأعيد إشعال أفرانه.",
                            english = "Gather two Ember Cores and find the forge entrance so I can relight its furnaces." }
                    }, "quest.ember.ashen_forge"),
                EnsureStoryNPC("NPC_Eira.asset", "npc.frost.eira",
                    "إيرا حارسة الصقيع", "Eira, Frost Watcher",
                    new[]
                    {
                        new LocalizedLine { arabic = "تحت الجليد الأزرق تتردد أصوات الحراس الذين لم يعودوا.",
                            english = "Beneath the blue ice echo the voices of watchers who never returned." },
                        new LocalizedLine { arabic = "اجمع جوهرين من الصقيع واكتشف الكهف الزجاجي.",
                            english = "Gather two Frost Essences and discover the Blueglass Cavern." }
                    }, "quest.frost.blueglass_cavern"),
                EnsureStoryNPC("NPC_Salim.asset", "npc.mire.salim",
                    "سليم دليل المستنقع", "Salim, Mire Ferryman",
                    new[]
                    {
                        new LocalizedLine { arabic = "ابتلع الماء الطريق إلى المعبد، ولم يبقَ سوى ضوء خافت يدل عليه.",
                            english = "The water swallowed the path to the chapel; only a dim light still points toward it." },
                        new LocalizedLine { arabic = "اجمع شظيتين من الصدع واعثر على معبد الماء الغارق.",
                            english = "Gather two Rift Shards and locate the Drowned Chapel." }
                    }, "quest.mire.drowned_chapel"),
                EnsureStoryNPC("NPC_Veyra.asset", "npc.citadel.veyra",
                    "فيرا حارسة الختم", "Veyra, Keeper of the Seal",
                    new[]
                    {
                        new LocalizedLine { arabic = "القلعة تتداعى، والختم الأخير يخفت مع كل نبضة للصدع.",
                            english = "The citadel is collapsing, and the final seal dims with every pulse of the Rift." },
                        new LocalizedLine { arabic = "أحضِر شظية واحدة واكتشف قبو الفراغ قبل أن ينكسر الختم.",
                            english = "Bring one Rift Shard and discover the Void Vault before the seal breaks." }
                    }, "quest.citadel.void_vault"),
                EnsureStoryNPC("NPC_Alen.asset", "npc.verdant.alen",
                    "ألين جامع الأعشاب", "Alen, Herb Gatherer",
                    new[]
                    {
                        new LocalizedLine { arabic = "أجمع أوراقاً طازجة قبل أن يلامسها ضوء الغروب. رائحتها تذكرني بأيام هادئة.",
                            english = "I gather fresh leaves before sunset touches them. Their scent reminds me of quieter days." },
                        new LocalizedLine { arabic = "إذا سمعت الأشجار تهمس، فابقَ قرب النار حتى يهدأ الهواء.",
                            english = "When you hear the trees whisper, stay near the fire until the air settles." }
                    }, ""),
                EnsureStoryNPC("NPC_Baran.asset", "npc.ember.baran",
                    "باران صانع الفخار", "Baran, Potter",
                    new[]
                    {
                        new LocalizedLine { arabic = "الرماد يلوّن كل شيء هنا، لكنه يمنح الفخار لمعاناً لا أجده في مكان آخر.",
                            english = "Ash stains everything here, but it gives pottery a glow I find nowhere else." },
                        new LocalizedLine { arabic = "أحلم بيوم أفتح فيه نافذتي ولا أرى السماء حمراء.",
                            english = "I dream of opening my window one day and seeing a sky that is not red." }
                    }, ""),
                EnsureStoryNPC("NPC_Helia.asset", "npc.frost.helia",
                    "هيليا ناسجة الصوف", "Helia, Wool Weaver",
                    new[]
                    {
                        new LocalizedLine { arabic = "أنسج الصوف قرب المدفأة؛ فالثلج لا ينتظر حتى أنتهي من عملي.",
                            english = "I weave wool beside the hearth; the snow never waits for me to finish." },
                        new LocalizedLine { arabic = "كلما صفا الجليد، ظهرت تحته أضواء زرقاء بعيدة.",
                            english = "Whenever the ice clears, distant blue lights appear beneath it." }
                    }, ""),
                EnsureStoryNPC("NPC_Sada.asset", "npc.mire.sada",
                    "سَدى حارسة الفوانيس", "Sada, Lantern Keeper",
                    new[]
                    {
                        new LocalizedLine { arabic = "أبدّل زيت الفوانيس كل مساء. الضباب يبتلع الطريق إذا انطفأ واحد منها.",
                            english = "I replace the lantern oil every evening. The fog swallows the path when even one goes dark." },
                        new LocalizedLine { arabic = "اتبع الضوء الأخضر إن ضللت طريقك، ولا تتبع الأصوات فوق الماء.",
                            english = "Follow the green light if you lose your way, and never follow voices above the water." }
                    }, ""),
                EnsureStoryNPC("NPC_Orin.asset", "npc.citadel.orin",
                    "أورين ناسخ السجلات", "Orin, Keeper of Records",
                    new[]
                    {
                        new LocalizedLine { arabic = "أنسخ أسماء الذين مرّوا من هنا. بعض الصفحات تُمحى وحدها عند منتصف الليل.",
                            english = "I copy the names of those who passed here. Some pages erase themselves at midnight." },
                        new LocalizedLine { arabic = "إن سمعت الجرس، فلا تبحث عن مصدره؛ فليس له برج في هذه القلعة.",
                            english = "When you hear the bell, do not seek its source; this citadel has no bell tower." }
                    }, "")
            };
        }

        internal static ArmourDefinition[] LoadStarterArmour()
        {
            EnsureFolder(ArmourFolder);
            return new[]
            {
                EnsureArmour("Armour_Traveler.asset", "armour.traveler", "درع المسافر",
                    "Traveler's Garb", 0.08f, 5f, 0, 75, 3f, 0.015f),
                EnsureArmour("Armour_Rootguard.asset", "armour.rootguard", "حارس الجذور",
                    "Rootguard", 0.18f, 15f, 250, 90, 4f, 0.02f),
                EnsureArmour("Armour_Emberplate.asset", "armour.emberplate", "درع الجمر",
                    "Emberplate", 0.28f, 22f, 500, 120, 5f, 0.02f),
                EnsureArmour("Armour_Frostweave.asset", "armour.frostweave", "نسج الصقيع",
                    "Frostweave", 0.22f, 20f, 420, 110, 4f, 0.02f),
                EnsureArmour("Armour_RiftAegis.asset", "armour.rift_aegis", "درع الصدع",
                    "Rift Aegis", 0.36f, 35f, 1000, 180, 7f, 0.025f)
            };
        }

        private static ArmourDefinition EnsureArmour(string fileName, string id,
            string arabic, string english, float reduction, float healthBonus, int unlockCost,
            int upgradeCost, float healthPerLevel, float mitigationPerLevel)
        {
            string path = ArmourFolder + "/" + fileName;
            ArmourDefinition asset = AssetDatabase.LoadAssetAtPath<ArmourDefinition>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<ArmourDefinition>();
                AssetDatabase.CreateAsset(asset, path);
            }
            asset.Configure(id, arabic, english, reduction, healthBonus, unlockCost,
                upgradeCost, healthPerLevel, mitigationPerLevel, 5);
            EditorUtility.SetDirty(asset);
            return asset;
        }

        internal static InventoryItemDefinition[] LoadStarterItems()
        {
            EnsureFolder(ItemFolder);
            return new[]
            {
                EnsureItem("Item_HealingHerb.asset", "item.healing_herb", "عشبة شفاء", "Healing Herb",
                    InventoryItemKind.Consumable, 20, 35f, 0f),
                EnsureItem("Item_RiftShard.asset", "item.rift_shard", "شظية الصدع", "Rift Shard",
                    InventoryItemKind.Material, 99, 0f, 0f),
                EnsureItem("Item_IronOre.asset", "item.iron_ore", "خام الحديد", "Iron Ore",
                    InventoryItemKind.Material, 99, 0f, 0f),
                EnsureItem("Item_FrostEssence.asset", "item.frost_essence", "جوهر الصقيع", "Frost Essence",
                    InventoryItemKind.Material, 99, 0f, 0f),
                EnsureItem("Item_EmberCore.asset", "item.ember_core", "قلب الجمر", "Ember Core",
                    InventoryItemKind.Material, 99, 0f, 0f),
                EnsureItem("Item_GreaterHealingHerb.asset", "item.greater_healing_herb", "جرعة الشفاء الكبرى", "Greater Healing Draught",
                    InventoryItemKind.Consumable, 10, 80f, 0f),
                EnsureItem("Item_RiftsteelIngot.asset", "item.riftsteel_ingot", "سبيكة فولاذ الصدع", "Riftsteel Ingot",
                    InventoryItemKind.Material, 99, 0f, 0f),
                EnsureItem("Item_RiftElixir.asset", "item.rift_elixir", "إكسير الصدع", "Rift Elixir",
                    InventoryItemKind.Consumable, 10, 45f, 45f),
                EnsureItem("Item_AncientKey.asset", "item.ancient_key", "مفتاح الأطلال القديم", "Ancient Ruins Key",
                    InventoryItemKind.KeyItem, 1, 0f, 0f)
            };
        }

        internal static CraftingRecipeDefinition[] LoadCraftingRecipes()
        {
            EnsureFolder(CraftingFolder);
            return new[]
            {
                EnsureRecipe("Recipe_GreaterHealing.asset", "recipe.greater_healing",
                    "جرعة الشفاء الكبرى", "Greater Healing Draught",
                    new[]
                    {
                        new CraftingIngredient("item.healing_herb", 2),
                        new CraftingIngredient("item.rift_shard", 1)
                    }, "item.greater_healing_herb", 1, 12),
                EnsureRecipe("Recipe_Riftsteel.asset", "recipe.riftsteel",
                    "سبيكة فولاذ الصدع", "Riftsteel Ingot",
                    new[]
                    {
                        new CraftingIngredient("item.iron_ore", 2),
                        new CraftingIngredient("item.rift_shard", 1)
                    }, "item.riftsteel_ingot", 1, 8),
                EnsureRecipe("Recipe_RiftElixir.asset", "recipe.rift_elixir",
                    "إكسير الصدع", "Rift Elixir",
                    new[]
                    {
                        new CraftingIngredient("item.ember_core", 1),
                        new CraftingIngredient("item.frost_essence", 1),
                        new CraftingIngredient("item.rift_shard", 1)
                    }, "item.rift_elixir", 1, 20)
            };
        }

        private static CraftingRecipeDefinition EnsureRecipe(string fileName, string id,
            string arabicName, string englishName, CraftingIngredient[] ingredients,
            string outputItemId, int outputAmount, int cost)
        {
            string path = CraftingFolder + "/" + fileName;
            CraftingRecipeDefinition asset =
                AssetDatabase.LoadAssetAtPath<CraftingRecipeDefinition>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<CraftingRecipeDefinition>();
                AssetDatabase.CreateAsset(asset, path);
            }
            asset.Configure(id, arabicName, englishName, ingredients, outputItemId, outputAmount, cost);
            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static InventoryItemDefinition EnsureItem(string fileName, string id,
            string arabic, string english, InventoryItemKind kind, int stack, float heal, float restoreEnergy)
        {
            string path = ItemFolder + "/" + fileName;
            InventoryItemDefinition asset = AssetDatabase.LoadAssetAtPath<InventoryItemDefinition>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<InventoryItemDefinition>();
                AssetDatabase.CreateAsset(asset, path);
            }
            asset.Configure(id, arabic, english, kind, stack, heal, restoreEnergy);
            EditorUtility.SetDirty(asset);
            return asset;
        }

        internal static BossDefinition[] LoadAllBosses()
        {
            EnsureFolder(BossFolder);
            return new[]
            {
                EnsureBoss("Boss_VerdantGuardian.asset", "boss.verdant_guardian", "VerdantReach",
                    "حارس الجذور القديمة", "Guardian of Ancient Roots", 850f, 2.5f, 3f, 240),
                EnsureBoss("Boss_EmberTyrant.asset", "boss.ember_tyrant", "EmberScar",
                    "طاغية الجمر", "Ember Tyrant", 1250f, 2.8f, 3.2f, 420),
                EnsureBoss("Boss_FrostWarden.asset", "boss.frost_warden", "Frostveil",
                    "حارس الصقيع", "Frost Warden", 1500f, 2.2f, 3.4f, 600),
                EnsureBoss("Boss_MireOracle.asset", "boss.mire_oracle", "DrownedMire",
                    "عرّافة المستنقع", "Mire Oracle", 1850f, 2.1f, 3.5f, 820),
                EnsureBoss("Boss_RiftSovereign.asset", "boss.rift_sovereign", "HollowCitadel",
                    "سيّد الصدع", "Rift Sovereign", 2600f, 3f, 3.8f, 1400)
            };
        }

        private static BossDefinition EnsureBoss(string fileName, string id, string regionId,
            string arabic, string english, float health, float speed, float range, int xp)
        {
            string path = BossFolder + "/" + fileName;
            BossDefinition asset = AssetDatabase.LoadAssetAtPath<BossDefinition>(path);
            if (asset == null)
                asset = ScriptableObject.CreateInstance<BossDefinition>();

            var patterns = new[]
            {
                BossPatternFactory.Create(id + ".sweep", BossAttackStyle.MeleeSweep,
                    0f, 4.2f, 24f, 2.2f, 0.85f, 0.7f, 2.8f, 11f),
                BossPatternFactory.Create(id + ".shockwave", BossAttackStyle.GroundShockwave,
                    0f, 8f, 32f, 4.4f, 1.25f, 1f, 5.4f, 11f),
                BossPatternFactory.Create(id + ".rift_projectile", BossAttackStyle.RiftProjectile,
                    4f, 20f, 27f, 1.2f, 0.9f, 0.8f, 4.3f, 13f)
            };
            asset.Configure(id, regionId, arabic, english, health, speed, range, xp,
                0.68f, 0.32f, patterns);
            if (AssetDatabase.GetAssetPath(asset) == string.Empty) AssetDatabase.CreateAsset(asset, path);
            EditorUtility.SetDirty(asset);
            return asset;
        }

        internal static WorldRegionDefinition[] LoadAllRegions()
        {
            EnsureFolder(RegionFolder);
            return new[]
            {
                EnsureRegion("Region_VerdantReach.asset", "VerdantReach", "فيردانت ريتش", "Verdant Reach", "VerdantReach",
                    RegionKind.EnchantedForest, 1, new Color(0.20f, 0.40f, 0.28f),
                    new Color(0.34f, 0.42f, 0.38f), WorldWeather.Clear, 0.006f),
                EnsureRegion("Region_EmberScar.asset", "EmberScar", "ندبة الجمر", "Ember Scar", "EmberScar",
                    RegionKind.VolcanicWastes, 3, new Color(0.34f, 0.12f, 0.08f),
                    new Color(0.28f, 0.17f, 0.14f), WorldWeather.VolcanicAsh, 0.018f),
                EnsureRegion("Region_Frostveil.asset", "Frostveil", "ستار الصقيع", "Frostveil", "Frostveil",
                    RegionKind.FrozenHighlands, 6, new Color(0.42f, 0.60f, 0.72f),
                    new Color(0.40f, 0.48f, 0.57f), WorldWeather.Snow, 0.012f),
                EnsureRegion("Region_DrownedMire.asset", "DrownedMire", "المستنقع الغارق", "Drowned Mire", "DrownedMire",
                    RegionKind.CursedSwamp, 9, new Color(0.18f, 0.28f, 0.20f),
                    new Color(0.22f, 0.28f, 0.23f), WorldWeather.Fog, 0.025f),
                EnsureRegion("Region_HollowCitadel.asset", "HollowCitadel", "القلعة الجوفاء", "Hollow Citadel", "HollowCitadel",
                    RegionKind.RiftCitadel, 12, new Color(0.20f, 0.12f, 0.30f),
                    new Color(0.18f, 0.14f, 0.23f), WorldWeather.RiftStorm, 0.028f)
            };
        }

        internal static WorldMapLocationDefinition[] LoadMapLocations()
        {
            EnsureFolder(MapFolder);
            return new[]
            {
                EnsureMapLocation("Map_Verdant_Shrine.asset", "loc.verdant.shrine", "VerdantReach",
                    "مزار الغابة", "Forest Shrine", MapLocationKind.Shrine,
                    new Vector3(-2.4f, 0.35f, 1f), new Vector3(-2.4f, 0.06f, -1.4f), true),
                EnsureMapLocation("Map_Verdant_Bridge.asset", "loc.verdant.bridge", "VerdantReach",
                    "الجسر القديم", "Ancient Bridge", MapLocationKind.Landmark,
                    new Vector3(0f, 0.6f, 9f), new Vector3(0f, 0.06f, 9f), false),
                EnsureMapLocation("Map_Verdant_Mira.asset", "loc.verdant.mira", "VerdantReach",
                    "مخيم ميرا", "Mira's Camp", MapLocationKind.Quest,
                    new Vector3(-1.65f, 0.5f, 1.75f), new Vector3(-1.65f, 0.06f, 1.75f), false),
                EnsureMapLocation("Map_Verdant_Boss.asset", "loc.verdant.boss", "VerdantReach",
                    "عرين حارس الجذور", "Ancient Roots Guardian Lair", MapLocationKind.Boss,
                    new Vector3(7f, 0.7f, 7f), new Vector3(7f, 0.06f, 7f), false),
                EnsureMapLocation("Map_Verdant_Gate.asset", "loc.verdant.gate", "VerdantReach",
                    "بوابة ندبة الجمر", "Ember Scar Gate", MapLocationKind.LockedArea,
                    new Vector3(0f, 1.4f, 13.5f), new Vector3(0f, 0.06f, 13.5f), false),

                EnsureMapLocation("Map_Ember_Shrine.asset", "loc.ember.shrine", "EmberScar",
                    "مذبح الجمر", "Ember Altar", MapLocationKind.Shrine,
                    new Vector3(-5f, 0.35f, 1f), new Vector3(-5f, 0.06f, -1.5f), true),
                EnsureMapLocation("Map_Ember_Crater.asset", "loc.ember.crater", "EmberScar",
                    "فوهة البازلت", "Basalt Crater", MapLocationKind.Landmark,
                    new Vector3(-5f, 2.3f, 10f), new Vector3(-5f, 0.06f, 10f), false),
                EnsureMapLocation("Map_Ember_Boss.asset", "loc.ember.boss", "EmberScar",
                    "عرين طاغية الجمر", "Ember Tyrant Lair", MapLocationKind.Boss,
                    new Vector3(7f, 0.7f, 7f), new Vector3(7f, 0.06f, 7f), false),
                EnsureMapLocation("Map_Ember_Gate.asset", "loc.ember.gate", "EmberScar",
                    "ممر ستار الصقيع", "Frostveil Pass", MapLocationKind.LockedArea,
                    new Vector3(0f, 1.4f, 13.5f), new Vector3(0f, 0.06f, 13.5f), false),

                EnsureMapLocation("Map_Frost_Shrine.asset", "loc.frost.shrine", "Frostveil",
                    "مزار الجليد", "Glacial Shrine", MapLocationKind.Shrine,
                    new Vector3(-5f, 0.35f, 1f), new Vector3(-5f, 0.06f, -1.5f), true),
                EnsureMapLocation("Map_Frost_Lake.asset", "loc.frost.lake", "Frostveil",
                    "البحيرة المتجمدة", "Frozen Lake", MapLocationKind.Landmark,
                    new Vector3(0f, 0.1f, 6f), new Vector3(0f, 0.06f, 6f), false),
                EnsureMapLocation("Map_Frost_Boss.asset", "loc.frost.boss", "Frostveil",
                    "عرين حارس الصقيع", "Frost Warden Lair", MapLocationKind.Boss,
                    new Vector3(7f, 0.7f, 7f), new Vector3(7f, 0.06f, 7f), false),
                EnsureMapLocation("Map_Frost_Gate.asset", "loc.frost.gate", "Frostveil",
                    "طريق المستنقع الغارق", "Drowned Mire Passage", MapLocationKind.LockedArea,
                    new Vector3(0f, 1.4f, 13.5f), new Vector3(0f, 0.06f, 13.5f), false),

                EnsureMapLocation("Map_Mire_Shrine.asset", "loc.mire.shrine", "DrownedMire",
                    "مزار المستنقع", "Mire Shrine", MapLocationKind.Shrine,
                    new Vector3(-5f, 0.35f, 1f), new Vector3(-5f, 0.06f, -1.5f), true),
                EnsureMapLocation("Map_Mire_Pool.asset", "loc.mire.pool", "DrownedMire",
                    "البركة السامة", "Toxic Pool", MapLocationKind.Landmark,
                    new Vector3(-4.5f, 0.1f, 6f), new Vector3(-4.5f, 0.06f, 6f), false),
                EnsureMapLocation("Map_Mire_Boss.asset", "loc.mire.boss", "DrownedMire",
                    "عرين عرّافة المستنقع", "Mire Oracle Lair", MapLocationKind.Boss,
                    new Vector3(7f, 0.7f, 7f), new Vector3(7f, 0.06f, 7f), false),
                EnsureMapLocation("Map_Mire_Gate.asset", "loc.mire.gate", "DrownedMire",
                    "بوابة القلعة الجوفاء", "Hollow Citadel Gate", MapLocationKind.LockedArea,
                    new Vector3(0f, 1.4f, 13.5f), new Vector3(0f, 0.06f, 13.5f), false),

                EnsureMapLocation("Map_Citadel_Shrine.asset", "loc.citadel.shrine", "HollowCitadel",
                    "مزار الصدع", "Rift Shrine", MapLocationKind.Shrine,
                    new Vector3(0f, 0.35f, 3f), new Vector3(0f, 0.06f, 0.5f), true),
                EnsureMapLocation("Map_Citadel_Core.asset", "loc.citadel.core", "HollowCitadel",
                    "قلب الصدع", "Rift Core", MapLocationKind.Landmark,
                    new Vector3(0f, 4f, 12f), new Vector3(0f, 0.06f, 12f), false),
                EnsureMapLocation("Map_Citadel_Boss.asset", "loc.citadel.boss", "HollowCitadel",
                    "عرين سيد الصدع", "Rift Sovereign Lair", MapLocationKind.Boss,
                    new Vector3(7f, 0.7f, 7f), new Vector3(7f, 0.06f, 7f), false),
                EnsureMapLocation("Map_Citadel_Final.asset", "loc.citadel.final", "HollowCitadel",
                    "البوابة النهائية", "Final Rift Gate", MapLocationKind.LockedArea,
                    new Vector3(0f, 2.8f, 18f), new Vector3(0f, 0.06f, 18f), false),

                EnsureMapLocation("Map_Verdant_Cavern.asset", "loc.verdant.rootbound_cavern", "VerdantReach",
                    "كهف الجذور", "Rootbound Cavern", MapLocationKind.Cave,
                    new Vector3(-8f, 0.45f, 16f), new Vector3(-8f, 0.06f, 16f), false),
                EnsureMapLocation("Map_Verdant_Watchtower.asset", "loc.verdant.watchtower", "VerdantReach",
                    "برج المراقبة المنهار", "Fallen Watchtower", MapLocationKind.Secret,
                    new Vector3(8f, 0.45f, 16f), new Vector3(8f, 0.06f, 16f), false),

                EnsureMapLocation("Map_Ember_Mine.asset", "loc.ember.obsidian_mine", "EmberScar",
                    "منجم الأوبسيديان", "Obsidian Mine", MapLocationKind.Cave,
                    new Vector3(-8f, 0.45f, 3f), new Vector3(-8f, 0.06f, 3f), false),
                EnsureMapLocation("Map_Ember_Forge.asset", "loc.ember.ashen_forge", "EmberScar",
                    "مسبك الرماد", "Ashen Forge", MapLocationKind.Dungeon,
                    new Vector3(6f, 0.45f, 3f), new Vector3(6f, 0.06f, 3f), false),

                EnsureMapLocation("Map_Frost_Cavern.asset", "loc.frost.blueglass_cavern", "Frostveil",
                    "كهف الزجاج الأزرق", "Blueglass Cavern", MapLocationKind.Cave,
                    new Vector3(-8f, 0.45f, 15f), new Vector3(-8f, 0.06f, 15f), false),
                EnsureMapLocation("Map_Frost_Observatory.asset", "loc.frost.windward_observatory", "Frostveil",
                    "مرصد الرياح", "Windward Observatory", MapLocationKind.Secret,
                    new Vector3(8f, 0.45f, 4f), new Vector3(8f, 0.06f, 4f), false),

                EnsureMapLocation("Map_Mire_Ferry.asset", "loc.mire.sunken_ferry", "DrownedMire",
                    "عبّارة الغارقين", "Sunken Ferry", MapLocationKind.Secret,
                    new Vector3(-8f, 0.45f, 14f), new Vector3(-8f, 0.06f, 14f), false),
                EnsureMapLocation("Map_Mire_Chapel.asset", "loc.mire.drowned_chapel", "DrownedMire",
                    "معبد الماء الغارق", "Drowned Chapel", MapLocationKind.Dungeon,
                    new Vector3(8f, 0.45f, 16f), new Vector3(8f, 0.06f, 16f), false),

                EnsureMapLocation("Map_Citadel_Archive.asset", "loc.citadel.ashen_archive", "HollowCitadel",
                    "أرشيف الرماد", "Ashen Archive", MapLocationKind.Dungeon,
                    new Vector3(-7f, 0.45f, 14f), new Vector3(-7f, 0.06f, 14f), false),
                EnsureMapLocation("Map_Citadel_Vault.asset", "loc.citadel.void_vault", "HollowCitadel",
                    "قبو الفراغ", "Void Vault", MapLocationKind.Secret,
                    new Vector3(7f, 0.45f, 14f), new Vector3(7f, 0.06f, 14f), false),

                EnsureMapLocation("Map_Verdant_Village.asset", "loc.verdant.willowhaven", "VerdantReach",
                    "قرية ويلوهيفن", "Willowhaven Village", MapLocationKind.Village,
                    new Vector3(-3f, 0.45f, -0.5f), new Vector3(-3f, 0.06f, -0.5f), false),
                EnsureMapLocation("Map_Ember_Camp.asset", "loc.ember.ashfall_camp", "EmberScar",
                    "مخيم آشْفول", "Ashfall Camp", MapLocationKind.Village,
                    new Vector3(-3f, 0.45f, -0.5f), new Vector3(-3f, 0.06f, -0.5f), false),
                EnsureMapLocation("Map_Frost_Refuge.asset", "loc.frost.frostholm_refuge", "Frostveil",
                    "ملاذ فروستهولم", "Frostholm Refuge", MapLocationKind.Village,
                    new Vector3(-3f, 0.45f, -0.5f), new Vector3(-3f, 0.06f, -0.5f), false),
                EnsureMapLocation("Map_Mire_Landing.asset", "loc.mire.reedwater_landing", "DrownedMire",
                    "مرسى ريدووتر", "Reedwater Landing", MapLocationKind.Village,
                    new Vector3(-3f, 0.45f, -0.5f), new Vector3(-3f, 0.06f, -0.5f), false),
                EnsureMapLocation("Map_Citadel_Vigil.asset", "loc.citadel.last_vigil", "HollowCitadel",
                    "مأوى الحراسة الأخيرة", "Last Vigil Refuge", MapLocationKind.Village,
                    new Vector3(-3f, 0.45f, -0.5f), new Vector3(-3f, 0.06f, -0.5f), false)
            };
        }

        private static WorldMapLocationDefinition EnsureMapLocation(string fileName, string id,
            string region, string arabicName, string englishName, MapLocationKind kind,
            Vector3 markerPosition, Vector3 travelPosition, bool fastTravel)
        {
            string path = MapFolder + "/" + fileName;
            WorldMapLocationDefinition asset =
                AssetDatabase.LoadAssetAtPath<WorldMapLocationDefinition>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<WorldMapLocationDefinition>();
                AssetDatabase.CreateAsset(asset, path);
            }
            asset.Configure(id, region, arabicName, englishName, kind,
                markerPosition, travelPosition, Vector3.zero, fastTravel);
            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static WorldRegionDefinition EnsureRegion(string fileName, string id, string arabicName,
            string englishName, string sceneName, RegionKind kind, int unlockLevel, Color fogColor, Color ambientColor,
            WorldWeather weather, float fogDensity)
        {
            string path = RegionFolder + "/" + fileName;
            WorldRegionDefinition asset = AssetDatabase.LoadAssetAtPath<WorldRegionDefinition>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<WorldRegionDefinition>();
                AssetDatabase.CreateAsset(asset, path);
            }
            asset.Configure(id, arabicName, englishName, sceneName, kind, unlockLevel,
                fogColor, ambientColor, weather, fogDensity);
            EditorUtility.SetDirty(asset);
            return asset;
        }

        internal static SkillDefinition[] LoadStarterSkills()
        {
            EnsureFolder(SkillFolder);
            return new[]
            {
                EnsureSkill("Skill_PowerStrike.asset", "skill.physical.power_strike", "ضربة حاسمة",
                    SkillTreeCategory.PhysicalCombat, 1, 1, "", 1.05f, 1f, 0f, 0f,
                    "Mighty Strike", "تزيد ضرر الضربات المباشرة.", "Increases direct attack damage."),
                EnsureSkill("Skill_WeaponDiscipline.asset", "skill.weapon.discipline", "إتقان السلاح",
                    SkillTreeCategory.WeaponMastery, 2, 1, "", 1.08f, 1f, 0f, 0f,
                    "Weapon Discipline", "تحسن إتقانك لكل أنواع الأسلحة.", "Improves damage with all weapon types."),
                EnsureSkill("Skill_EnergyFlow.asset", "skill.energy.flow", "تدفق الطاقة",
                    SkillTreeCategory.EnergyTechniques, 2, 1, "", 1f, 1f, 0f, 20f,
                    "Energy Flow", "تزيد الحد الأقصى لطاقة الصدع.", "Increases maximum Rift energy."),
                EnsureSkill("Skill_Resonance.asset", "skill.transformation.resonance", "رنين التحول",
                    SkillTreeCategory.TransformationMastery, 4, 2, "skill.energy.flow", 1.08f, 1f, 0f, 0f,
                    "Transformation Resonance", "تقوي أثر التحولات وتتطلب تدفق الطاقة.", "Strengthens transformations; requires Energy Flow."),
                EnsureSkill("Skill_Stalwart.asset", "skill.defence.stalwart", "الثبات",
                    SkillTreeCategory.Defence, 1, 1, "", 1f, 1f, 25f, 0f,
                    "Stalwart Defence", "تزيد الحد الأقصى للصحة.", "Increases maximum health."),
                EnsureSkill("Skill_WindStep.asset", "skill.mobility.wind_step", "خطوة الريح",
                    SkillTreeCategory.Mobility, 1, 1, "", 1f, 1.08f, 0f, 0f,
                    "Wind Step", "تحسن سرعة الحركة والتنقل.", "Improves movement speed and mobility")
            };
        }

        internal static QuestDefinition[] LoadStoryQuests()
        {
            EnsureFolder(QuestFolder);
            return new[]
            {
                EnsureFirstEchoesQuest(),
                EnsureRiftHuntQuest(),
                EnsureShardCollectionQuest(),
                EnsureLandmarkExplorationQuest(),
                EnsureRegionalExplorationQuest(
                    "Quest_EmberAshenForge.asset", "quest.ember.ashen_forge",
                    "قلب المسبك", "Heart of the Forge",
                    "أعد الحياة إلى المسبك القديم في ندبة الجمر.", "Restore the ancient forge in Ember Scar.",
                    "ember.collect_cores", "world.resource_gathered.region.ember.item.ember_core",
                    "اجمع قلبين من الجمر في ندبة الجمر", "Gather two Ember Cores in Ember Scar", 2,
                    "ember.find_forge", "world.location_discovered.loc.ember.ashen_forge",
                    "اكتشف مسبك الرماد", "Discover the Ashen Forge", 1, 120, 100),
                EnsureRegionalExplorationQuest(
                    "Quest_FrostBlueglass.asset", "quest.frost.blueglass_cavern",
                    "أصداء تحت الجليد", "Echoes Beneath the Ice",
                    "اقتفِ أثر الحراس المفقودين في فروستفيل.", "Follow the lost watchers' trail in Frostveil.",
                    "frost.collect_essence", "world.resource_gathered.region.frost.item.frost_essence",
                    "اجمع جوهرين من الصقيع في فروستفيل", "Gather two Frost Essences in Frostveil", 2,
                    "frost.find_cavern", "world.location_discovered.loc.frost.blueglass_cavern",
                    "اكتشف كهف الزجاج الأزرق", "Discover the Blueglass Cavern", 1, 145, 120),
                EnsureRegionalExplorationQuest(
                    "Quest_MireDrownedChapel.asset", "quest.mire.drowned_chapel",
                    "أنوار المستنقع", "Lanterns in the Mire",
                    "أعد الشظايا إلى دليل العبّارة واكشف سر المعبد.", "Return the shards to the ferryman and uncover the chapel's secret.",
                    "mire.collect_shards", "world.resource_gathered.region.mire.item.rift_shard",
                    "اجمع شظيتين من الصدع في المستنقع", "Gather two Rift Shards in the Mire", 2,
                    "mire.find_chapel", "world.location_discovered.loc.mire.drowned_chapel",
                    "اكتشف معبد الماء الغارق", "Discover the Drowned Chapel", 1, 170, 140),
                EnsureRegionalExplorationQuest(
                    "Quest_CitadelVoidVault.asset", "quest.citadel.void_vault",
                    "ختم الفراغ الأخير", "The Final Void Seal",
                    "أكمل طقس الختم داخل القلعة الجوفاء.", "Complete the sealing rite inside the Hollow Citadel.",
                    "citadel.collect_shard", "world.resource_gathered.region.citadel.item.rift_shard",
                    "اجمع شظية صدع واحدة من القلعة", "Gather one Rift Shard in the Citadel", 1,
                    "citadel.find_vault", "world.location_discovered.loc.citadel.void_vault",
                    "اكتشف قبو الفراغ", "Discover the Void Vault", 1, 220, 180)
            };
        }

        private static QuestDefinition EnsureRiftHuntQuest()
        {
            const string path = "Assets/EchoesOfTheRift/Data/Quests/Quest_RiftHunt.asset";
            QuestDefinition asset = AssetDatabase.LoadAssetAtPath<QuestDefinition>(path);
            if (asset == null) asset = ScriptableObject.CreateInstance<QuestDefinition>();
            var objectives = new[] { new QuestObjectiveDefinition() };
            objectives[0].Configure("rift_hunt.defeat_stalkers", "combat.enemy_defeated",
                "اقضِ على مخلوقين إضافيين من الصدع", 2,
                "Hunt two additional Rift creatures");
            asset.Configure("quest.rift_hunt", "صيد الصدع",
                "يهدد الصيادون قرب الأطلال. خفف أعداد المخلوقات قبل حلول الظلام.",
                objectives, 75, 60, "Rift Hunt",
                "Rift creatures threaten the ruins. Reduce their numbers before nightfall.");
            if (AssetDatabase.GetAssetPath(asset) == string.Empty) AssetDatabase.CreateAsset(asset, path);
            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static QuestDefinition EnsureShardCollectionQuest()
        {
            const string path = "Assets/EchoesOfTheRift/Data/Quests/Quest_ShardsForTheScholar.asset";
            QuestDefinition asset = AssetDatabase.LoadAssetAtPath<QuestDefinition>(path);
            if (asset == null) asset = ScriptableObject.CreateInstance<QuestDefinition>();
            var objectives = new[] { new QuestObjectiveDefinition() };
            objectives[0].Configure("shards.collect_rift", "world.resource_gathered.item.rift_shard",
                "اجمع شظيتي صدع من الغابة", 2,
                "Gather two Rift Shards from the forest");
            asset.Configure("quest.shards_for_scholar", "عينات من الصدع",
                "تحتاج الباحثة إلى عينات مستقرة لفهم أثر الصدع على الغابة.",
                objectives, 65, 45, "Shards for the Scholar",
                "The scholar needs stable samples to understand the Rift's effect on the forest.");
            if (AssetDatabase.GetAssetPath(asset) == string.Empty) AssetDatabase.CreateAsset(asset, path);
            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static QuestDefinition EnsureLandmarkExplorationQuest()
        {
            const string path = "Assets/EchoesOfTheRift/Data/Quests/Quest_OldBridge.asset";
            QuestDefinition asset = AssetDatabase.LoadAssetAtPath<QuestDefinition>(path);
            if (asset == null) asset = ScriptableObject.CreateInstance<QuestDefinition>();
            var objectives = new[] { new QuestObjectiveDefinition() };
            objectives[0].Configure("old_bridge.discover",
                "world.location_discovered.loc.verdant.bridge",
                "اكتشف الجسر الحجري القديم شمال الغابة", 1,
                "Discover the ancient stone bridge in the northern forest");
            asset.Configure("quest.old_bridge", "درب الخرائط القديم",
                "تقول الخرائط إن جسراً قديماً يربط أطلال الغابة بممر أبعد.",
                objectives, 55, 40, "The Old Cartographer's Trail",
                "The maps say an old bridge connects the forest ruins to a distant pass.");
            if (AssetDatabase.GetAssetPath(asset) == string.Empty) AssetDatabase.CreateAsset(asset, path);
            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static QuestDefinition EnsureRegionalExplorationQuest(
            string fileName, string id, string titleArabic, string titleEnglish,
            string descriptionArabic, string descriptionEnglish,
            string firstObjectiveId, string firstSignalId,
            string firstDescriptionArabic, string firstDescriptionEnglish, int firstCount,
            string secondObjectiveId, string secondSignalId,
            string secondDescriptionArabic, string secondDescriptionEnglish, int secondCount,
            int experienceReward, int currencyReward)
        {
            string path = QuestFolder + "/" + fileName;
            QuestDefinition asset = AssetDatabase.LoadAssetAtPath<QuestDefinition>(path);
            if (asset == null) asset = ScriptableObject.CreateInstance<QuestDefinition>();

            var objectives = new[] { new QuestObjectiveDefinition(), new QuestObjectiveDefinition() };
            objectives[0].Configure(firstObjectiveId, firstSignalId,
                firstDescriptionArabic, firstCount, firstDescriptionEnglish);
            objectives[1].Configure(secondObjectiveId, secondSignalId,
                secondDescriptionArabic, secondCount, secondDescriptionEnglish);
            asset.Configure(id, titleArabic, descriptionArabic, objectives,
                experienceReward, currencyReward, titleEnglish, descriptionEnglish);

            if (AssetDatabase.GetAssetPath(asset) == string.Empty)
                AssetDatabase.CreateAsset(asset, path);
            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static LocalizedLine[] BuildQuestCompletionDialogue(string npcId)
        {
            LocalizedLine response = null;
            switch (npcId)
            {
                case "npc.mira":
                    response = new LocalizedLine
                    {
                        arabic = "لقد فعلتها. عادت همسات الغابة هادئة، وصار الطريق بين الأطلال أكثر أماناً.",
                        english = "You did it. The forest whispers have quieted, and the path through the ruins is safer now."
                    };
                    break;
                case "npc.rami":
                    response = new LocalizedLine
                    {
                        arabic = "آثار المخلوقات بدأت تختفي. أحسنت الصيد، لكن لا تظن أن الصدع نسي أمرنا.",
                        english = "The creature tracks are fading. Good hunting, but do not think the Rift has forgotten us."
                    };
                    break;
                case "npc.sahar":
                    response = new LocalizedLine
                    {
                        arabic = "هذه العينات ستساعدني على فهم الشظايا. لقد منحت البحث بداية لم تكن أملكها.",
                        english = "These samples will help me understand the shards. You have given my research a start I did not have."
                    };
                    break;
                case "npc.nabil":
                    response = new LocalizedLine
                    {
                        arabic = "أضفت الجسر إلى خرائطي. ستعرف الأجيال القادمة أن الطريق لم يضع إلى الأبد.",
                        english = "I have added the bridge to my maps. Future travellers will know the route was never lost forever."
                    };
                    break;
                case "npc.ember.marek":
                    response = new LocalizedLine
                    {
                        arabic = "عاد قلب المسبك ينبض. سيجد أهل المخيم الدفء والعمل من جديد؛ لك مني الامتنان.",
                        english = "The forge heart beats again. The camp will have warmth and work once more; you have my thanks."
                    };
                    break;
                case "npc.frost.eira":
                    response = new LocalizedLine
                    {
                        arabic = "هدأت أصداء الكهف، وأصبح ممكناً سماع الريح بدلاً من أصوات الماضي. أحسنت.",
                        english = "The cavern echoes have softened, and now we can hear the wind instead of the past. Well done."
                    };
                    break;
                case "npc.mire.salim":
                    response = new LocalizedLine
                    {
                        arabic = "عاد ضوء المعبد يظهر فوق الماء. سأرشد العابرين إلى طريق أكثر أماناً.",
                        english = "The chapel light shines over the water again. I will guide travellers along a safer path."
                    };
                    break;
                case "npc.citadel.veyra":
                    response = new LocalizedLine
                    {
                        arabic = "استعاد الختم قوته، وتأجل انهيار القلعة. ما زال أمامنا طريق طويل، لكننا لم نعد وحدنا.",
                        english = "The seal has regained its strength, and the citadel's fall is delayed. The road is long, but we are no longer alone."
                    };
                    break;
            }

            return response != null
                ? new[] { response }
                : new LocalizedLine[0];
        }

        private static NPCDefinition EnsureStoryNPC(string fileName, string id,
            string nameArabic, string nameEnglish, LocalizedLine[] dialogue, string questId)
        {
            string path = NPCFolder + "/" + fileName;
            NPCDefinition asset = AssetDatabase.LoadAssetAtPath<NPCDefinition>(path);
            if (asset == null) asset = ScriptableObject.CreateInstance<NPCDefinition>();
            var name = new LocalizedLine { arabic = nameArabic, english = nameEnglish };
            asset.Configure(id, name, dialogue, questId, BuildQuestCompletionDialogue(id));
            if (AssetDatabase.GetAssetPath(asset) == string.Empty) AssetDatabase.CreateAsset(asset, path);
            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static QuestDefinition EnsureFirstEchoesQuest()
        {
            const string path = "Assets/EchoesOfTheRift/Data/Quests/Quest_FirstEchoes.asset";
            QuestDefinition asset = AssetDatabase.LoadAssetAtPath<QuestDefinition>(path);
            if (asset == null)
                asset = ScriptableObject.CreateInstance<QuestDefinition>();

            var objectives = new[] { new QuestObjectiveDefinition(), new QuestObjectiveDefinition() };
            objectives[0].Configure("first_echoes.defeat_stalkers", "combat.enemy_defeated",
                "اهزم مخلوقين من مخلوقات الصدع", 2,
                "Defeat two creatures of the Rift");
            objectives[1].Configure("first_echoes.open_cache", "world.treasure_opened",
                "افتح صندوق الكنز القديم", 1,
                "Open the ancient treasure cache");

            asset.Configure("quest.first_echoes", "أولى الأصداء",
                "استكشف الغابة واكتشف مصدر الهمسات التي تتردد بين الأطلال.",
                objectives, 90, 80, "First Echoes",
                "Explore the forest and discover the source of the whispers among the ruins.");

            if (AssetDatabase.GetAssetPath(asset) == string.Empty)
                AssetDatabase.CreateAsset(asset, path);
            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static SkillDefinition EnsureSkill(string fileName, string id, string arabicName,
            SkillTreeCategory category, int requiredLevel, int cost, string prerequisite,
            float damage, float movement, float healthBonus, float energyBonus,
            string englishName, string arabicDescription, string englishDescription)
        {
            string path = SkillFolder + "/" + fileName;
            SkillDefinition asset = AssetDatabase.LoadAssetAtPath<SkillDefinition>(path);
            if (asset == null) asset = ScriptableObject.CreateInstance<SkillDefinition>();
            asset.Configure(id, arabicName, category, requiredLevel, cost, prerequisite,
                damage, movement, healthBonus, energyBonus,
                englishName, arabicDescription, englishDescription);
            if (AssetDatabase.GetAssetPath(asset) == string.Empty) AssetDatabase.CreateAsset(asset, path);
            EditorUtility.SetDirty(asset);
            return asset;
        }

        internal static WeaponDefinition[] EnsureAllWeapons()
        {
            EnsureFolder(WeaponFolder);
            return new[]
            {
                EnsureWeapon("Weapon_SingleSword.asset", "weapon.single_sword", WeaponCategory.SingleSword,
                    13f, 27f, 1.2f, 1.45f, 7f,
                    lightWindupSeconds: 0.12f, heavyWindupSeconds: 0.28f,
                    lightActiveDuration: 0.13f, heavyActiveDuration: 0.19f,
                    lightRecoverySeconds: 0.34f, heavyRecoverySeconds: 0.62f),
                EnsureWeapon("Weapon_DualBlades.asset", "weapon.dual_blades", WeaponCategory.DualBlades,
                    8f, 18f, 1.0f, 1.1f, 5f,
                    lightWindupSeconds: 0.07f, heavyWindupSeconds: 0.22f,
                    lightActiveDuration: 0.12f, heavyActiveDuration: 0.14f,
                    lightRecoverySeconds: 0.26f, heavyRecoverySeconds: 0.52f),
                EnsureWeapon("Weapon_Greatsword.asset", "weapon.greatsword", WeaponCategory.Greatsword,
                    21f, 45f, 1.55f, 1.75f, 9f,
                    lightWindupSeconds: 0.20f, heavyWindupSeconds: 0.36f,
                    lightActiveDuration: 0.20f, heavyActiveDuration: 0.28f,
                    lightRecoverySeconds: 0.48f, heavyRecoverySeconds: 0.84f),
                EnsureWeapon("Weapon_Spear.asset", "weapon.spear", WeaponCategory.Spear,
                    12f, 31f, 1.1f, 2.1f, 7f,
                    lightWindupSeconds: 0.14f, heavyWindupSeconds: 0.30f,
                    lightActiveDuration: 0.12f, heavyActiveDuration: 0.18f,
                    lightRecoverySeconds: 0.40f, heavyRecoverySeconds: 0.72f),
                EnsureWeapon("Weapon_Bow.asset", "weapon.bow", WeaponCategory.Bow,
                    14f, 34f, 0.8f, 7f, 8f,
                    lightWindupSeconds: 0.24f, heavyWindupSeconds: 0.40f,
                    lightActiveDuration: 0.08f, heavyActiveDuration: 0.12f,
                    lightRecoverySeconds: 0.46f, heavyRecoverySeconds: 0.78f),
                EnsureWeapon("Weapon_Energy.asset", "weapon.energy", WeaponCategory.EnergyWeapon,
                    16f, 38f, 1.35f, 1.6f, 11f,
                    lightWindupSeconds: 0.14f, heavyWindupSeconds: 0.32f,
                    lightActiveDuration: 0.16f, heavyActiveDuration: 0.24f,
                    lightRecoverySeconds: 0.38f, heavyRecoverySeconds: 0.76f)
            };
        }

        private static WeaponDefinition EnsureWeapon(string fileName, string id,
            WeaponCategory category, float light, float heavy, float radius, float reach, float energy,
            float lightWindupSeconds = 0.12f, float heavyWindupSeconds = 0.28f,
            float lightActiveDuration = 0.13f, float heavyActiveDuration = 0.18f,
            float lightRecoverySeconds = 0.34f, float heavyRecoverySeconds = 0.62f)
        {
            string path = WeaponFolder + "/" + fileName;
            WeaponDefinition asset = AssetDatabase.LoadAssetAtPath<WeaponDefinition>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<WeaponDefinition>();
                AssetDatabase.CreateAsset(asset, path);
                asset.Configure(id, category, light, heavy, radius, reach, energy);
            }

            // Update only timing data on existing generated assets. Preserve any intentional
            // inspector tuning to weapon damage, reach, radius, economy and upgrade values.
            asset.ConfigureAttackTiming(
                lightWindupSeconds, heavyWindupSeconds,
                lightActiveDuration, heavyActiveDuration,
                lightRecoverySeconds, heavyRecoverySeconds);
            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static AbilityDefinition EnsureAbility(string fileName, string id,
            string arabicName, string englishName, float cost, float cooldown,
            float offset, float radius, float damage)
        {
            EnsureFolder(AbilityFolder);
            string path = AbilityFolder + "/" + fileName;
            AbilityDefinition asset = AssetDatabase.LoadAssetAtPath<AbilityDefinition>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<AbilityDefinition>();
                asset.Configure(id, arabicName, cost, cooldown, offset, radius, damage);
                AssetDatabase.CreateAsset(asset, path);
            }
            asset.SetEnglishName(englishName);
            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static TransformationDefinition EnsureTransformation(string fileName,
            TransformationForm form, string id, string arabicName, string englishName,
            float duration, float cost, float damage, float movement, float defense, Color aura,
            string unlockBossId = "")
        {
            string path = TransformationFolder + "/" + fileName;
            TransformationDefinition asset = AssetDatabase.LoadAssetAtPath<TransformationDefinition>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<TransformationDefinition>();
                asset.Configure(form, id, arabicName, duration, cost, damage, movement, defense, aura);
                AssetDatabase.CreateAsset(asset, path);
            }
            asset.SetEnglishName(englishName);
            asset.SetUnlockBossId(unlockBossId);
            EditorUtility.SetDirty(asset);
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