using System;
using System.Collections.Generic;
using UnityEngine;
using EchoesOfTheRift.Combat;
using EchoesOfTheRift.Save;

namespace EchoesOfTheRift.Progression
{
    public enum PlayerAttribute { Vitality, Strength, Agility, Spirit }

    [DisallowMultipleComponent]
    public sealed class PlayerProgression : MonoBehaviour
    {
        [SerializeField, Min(1)] private int level = 1;
        [SerializeField, Min(0)] private long experience;
        [SerializeField, Min(0)] private int skillPoints;
        [SerializeField, Range(0, 20)] private int vitality;
        [SerializeField, Range(0, 20)] private int strength;
        [SerializeField, Range(0, 20)] private int agility;
        [SerializeField, Range(0, 20)] private int spirit;
        [SerializeField] private SkillDefinition[] availableSkills;
        [SerializeField] private List<string> unlockedSkillIds = new List<string>();

        private CombatHealth health;
        private EnergyResource energy;

        public event Action ProgressionChanged;
        public int Level => level;
        public long Experience => experience;
        public int SkillPoints => skillPoints;
        public int Vitality => vitality;
        public int Strength => strength;
        public int Agility => agility;
        public int Spirit => spirit;
        public long ExperienceForNextLevel => 100L + Math.Max(0, level - 1) * 50L;
        public IReadOnlyList<string> UnlockedSkillIds => unlockedSkillIds;
        public SkillDefinition[] AvailableSkills => availableSkills ?? Array.Empty<SkillDefinition>();
        public SkillDefinition GetSkillDefinition(string skillId) => FindSkill(skillId);

        public float DamageMultiplier
        {
            get
            {
                float result = 1f + strength * 0.02f;
                if (availableSkills == null) return result;
                for (int index = 0; index < availableSkills.Length; index++)
                {
                    SkillDefinition skill = availableSkills[index];
                    if (skill != null && IsSkillUnlocked(skill.SkillId))
                        result *= skill.DamageMultiplier;
                }
                return Mathf.Max(1f, result);
            }
        }

        public float MovementMultiplier
        {
            get
            {
                float result = 1f + agility * 0.015f;
                if (availableSkills == null) return result;
                for (int index = 0; index < availableSkills.Length; index++)
                {
                    SkillDefinition skill = availableSkills[index];
                    if (skill != null && IsSkillUnlocked(skill.SkillId))
                        result *= skill.MovementMultiplier;
                }
                return Mathf.Max(1f, result);
            }
        }

        private void Awake()
        {
            if (health == null) health = GetComponent<CombatHealth>();
            if (energy == null) energy = GetComponent<EnergyResource>();
            level = Mathf.Max(1, level);
            if (unlockedSkillIds == null) unlockedSkillIds = new List<string>();
        }

        private void Start()
        {
            ApplyResourceBonuses();
        }

        public void Configure(CombatHealth actorHealth, EnergyResource energyResource,
            SkillDefinition[] skillDefinitions)
        {
            health = actorHealth;
            energy = energyResource;
            availableSkills = skillDefinitions;
        }

        public void AddExperience(int amount)
        {
            if (amount <= 0) return;
            experience += amount;

            while (level < 99 && experience >= ExperienceForNextLevel)
            {
                experience -= ExperienceForNextLevel;
                level++;
                skillPoints++;
            }

            ProgressionChanged?.Invoke();
        }

        public bool TryUpgradeAttribute(PlayerAttribute attribute)
        {
            if (skillPoints <= 0) return false;

            switch (attribute)
            {
                case PlayerAttribute.Vitality:
                    if (vitality >= 20) return false;
                    vitality++;
                    break;
                case PlayerAttribute.Strength:
                    if (strength >= 20) return false;
                    strength++;
                    break;
                case PlayerAttribute.Agility:
                    if (agility >= 20) return false;
                    agility++;
                    break;
                case PlayerAttribute.Spirit:
                    if (spirit >= 20) return false;
                    spirit++;
                    break;
                default:
                    return false;
            }

            skillPoints--;
            ApplyResourceBonuses();
            ProgressionChanged?.Invoke();
            return true;
        }

        public bool IsSkillUnlocked(string skillId)
        {
            return !string.IsNullOrEmpty(skillId) && unlockedSkillIds.Contains(skillId);
        }

        public bool TryUnlockSkill(string skillId)
        {
            SkillDefinition skill = FindSkill(skillId);
            if (skill == null || IsSkillUnlocked(skillId) ||
                level < skill.RequiredLevel || skillPoints < skill.SkillPointCost)
                return false;

            if (!string.IsNullOrEmpty(skill.PrerequisiteSkillId) &&
                !IsSkillUnlocked(skill.PrerequisiteSkillId))
                return false;

            skillPoints -= skill.SkillPointCost;
            unlockedSkillIds.Add(skillId);
            ApplyResourceBonuses();
            ProgressionChanged?.Invoke();
            return true;
        }

        public void Capture(GameSaveData data)
        {
            if (data == null) return;
            data.playerLevel = level;
            data.experience = experience;
            data.skillPoints = skillPoints;
            data.vitality = vitality;
            data.strength = strength;
            data.agility = agility;
            data.spirit = spirit;
            data.unlockedSkillIds = unlockedSkillIds.ToArray();
        }

        public void Restore(GameSaveData data)
        {
            if (data == null) return;
            level = Mathf.Max(1, data.playerLevel);
            experience = Math.Max(0L, data.experience);
            skillPoints = Mathf.Max(0, data.skillPoints);
            vitality = Mathf.Clamp(data.vitality, 0, 20);
            strength = Mathf.Clamp(data.strength, 0, 20);
            agility = Mathf.Clamp(data.agility, 0, 20);
            spirit = Mathf.Clamp(data.spirit, 0, 20);

            unlockedSkillIds.Clear();
            if (data.unlockedSkillIds != null)
            {
                for (int index = 0; index < data.unlockedSkillIds.Length; index++)
                {
                    string id = data.unlockedSkillIds[index];
                    if (FindSkill(id) != null && !unlockedSkillIds.Contains(id))
                        unlockedSkillIds.Add(id);
                }
            }

            ApplyResourceBonuses();
            ProgressionChanged?.Invoke();
        }

        private SkillDefinition FindSkill(string skillId)
        {
            if (string.IsNullOrEmpty(skillId) || availableSkills == null) return null;
            for (int index = 0; index < availableSkills.Length; index++)
            {
                SkillDefinition skill = availableSkills[index];
                if (skill != null && skill.SkillId == skillId) return skill;
            }
            return null;
        }

        private void ApplyResourceBonuses()
        {
            float healthBonus = vitality * 10f;
            float energyBonus = spirit * 8f;

            if (availableSkills != null)
            {
                for (int index = 0; index < availableSkills.Length; index++)
                {
                    SkillDefinition skill = availableSkills[index];
                    if (skill == null || !IsSkillUnlocked(skill.SkillId)) continue;
                    healthBonus += skill.MaximumHealthBonus;
                    energyBonus += skill.MaximumEnergyBonus;
                }
            }

            if (health != null) health.SetMaximumHealth(100f + healthBonus);
            if (energy != null) energy.SetMaximum(100f + energyBonus);
        }
    }
}