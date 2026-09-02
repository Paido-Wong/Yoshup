using System;
using System.Collections.Generic;
using UnityEngine;

public enum CharacterSize
{
    Small,
    Medium,
    Big
}

public enum CharacterType
{
    Human,
    Goblin
}

public sealed class Character : MonoBehaviour
{
    private const int DefaultUnarmedAttackRange = 1;
    private const int DefaultBaseArmor = 0;
    private const int DefaultBaseMagicResistance = 0;
    private const float DefaultAttackSpeed = 1f;
    private const int DefaultMovementSpeedBlocksPerRound = 3;
    private const int MovementSpeedBlocksPerAgility = 1;
    private const float DefaultBaseCriticalChancePercent = 0f;
    private const float CriticalChancePercentPerLuck = 3f;
    private const float DefaultCriticalDamageMultiplier = 2f;
    private const float DefaultBaseEvasionChancePercent = 0f;
    private const float EvasionChancePercentPerLuck = 2f;
    private const float EvasionChancePercentPerAgility = 3f;
    private const float OverencumberedThreshold = 0.7f;
    private const float HumanBaseCarryingWeight = 10f;
    private const int HumanInventorySlotCount = 9;
    private const int HumanUnarmedAttackDamage = 10;
    private const float GoblinBaseCarryingWeight = 5f;
    private const int GoblinInventorySlotCount = 4;
    private const int GoblinUnarmedAttackDamage = 5;

    [Header("Resources")]
    [SerializeField, Min(0)] private int currentHP = 40;
    [SerializeField, Min(1)] private int maximumHP = 40;
    [SerializeField, Min(0)] private int currentMP = 10;
    [SerializeField, Min(1)] private int maximumMP = 10;

    [Header("Attributes")]
    [SerializeField, Min(0)] private int strength = 1;
    [SerializeField, Min(0)] private int agility = 1;
    [SerializeField, Min(0)] private int intelligence = 1;
    [SerializeField, Min(0)] private int endurance = 1;
    [SerializeField, Min(0)] private int luck = 1;
    [SerializeField, Min(0)] private int charisma = 1;

    [Header("Combat")]
    [SerializeField, Min(0)] private int unarmedAttackDamage = HumanUnarmedAttackDamage;
    [SerializeField, Min(1)] private int unarmedAttackRange = DefaultUnarmedAttackRange;
    [SerializeField, Min(0)] private int baseArmor = DefaultBaseArmor;
    [SerializeField, Min(0)] private int baseMagicResistance = DefaultBaseMagicResistance;
    [SerializeField, Min(0f)] private float attackSpeed = DefaultAttackSpeed;
    [SerializeField, Min(0)] private int baseMovementSpeedBlocksPerRound =
        DefaultMovementSpeedBlocksPerRound;
    [SerializeField, Range(0f, 100f)] private float baseCriticalChancePercent =
        DefaultBaseCriticalChancePercent;
    [SerializeField, Min(1f)] private float criticalDamageMultiplier =
        DefaultCriticalDamageMultiplier;
    [SerializeField, Range(0f, 100f)] private float baseEvasionChancePercent =
        DefaultBaseEvasionChancePercent;

    [Header("Classification")]
    [SerializeField] private CharacterSize size = CharacterSize.Big;
    [SerializeField] private CharacterType type = CharacterType.Human;

    [Header("Inventory")]
    [SerializeField, Min(0f)] private float baseCarryingWeight = HumanBaseCarryingWeight;
    [SerializeField, Min(0f)] private float currentCarriedWeight;
    [SerializeField] private UnityEngine.Object[] inventorySlots =
        new UnityEngine.Object[HumanInventorySlotCount];

    [Header("Equipment")]
    [SerializeField] private bool canEquipHelmet = true;
    [SerializeField] private bool canEquipChestArmor = true;
    [SerializeField] private bool canEquipLeggings = true;
    [SerializeField] private bool canEquipShoes = true;
    [SerializeField] private bool canEquipMainhandWeapon = true;
    [SerializeField] private bool canEquipOffhandWeapon = true;
    [SerializeField] private EquipmentData helmet;
    [SerializeField] private EquipmentData chestArmor;
    [SerializeField] private EquipmentData leggings;
    [SerializeField] private EquipmentData shoes;
    [SerializeField] private EquipmentData mainhandWeapon;
    [SerializeField] private EquipmentData offhandWeapon;

    public int CurrentHP => currentHP;
    public int MaximumHP => maximumHP;
    public int CurrentMP => currentMP;
    public int MaximumMP => maximumMP;
    public int Strength => strength;
    public int Agility => agility;
    public int Intelligence => intelligence;
    public int Endurance => endurance;
    public int Luck => luck;
    public int Charisma => charisma;
    public int UnarmedAttackDamage => unarmedAttackDamage;
    public int UnarmedAttackRange => unarmedAttackRange;
    public int Armor => baseArmor + GetEquippedArmor();
    public int MagicResistance => baseMagicResistance + GetEquippedMagicResistance();
    public float AttackSpeed => attackSpeed;
    public int BaseMovementSpeedBlocksPerRound => baseMovementSpeedBlocksPerRound;
    public int MovementSpeedBeforeWeightPenaltyBlocksPerRound =>
        baseMovementSpeedBlocksPerRound + agility * MovementSpeedBlocksPerAgility;
    public int OverencumberedMovementPenaltyBlocks => Mathf.RoundToInt(
        MovementSpeedBeforeWeightPenaltyBlocksPerRound *
        OverencumberedPenaltyPercent /
        100f);
    public int MovementSpeedBlocksPerRound => Mathf.Max(
        0,
        MovementSpeedBeforeWeightPenaltyBlocksPerRound -
        OverencumberedMovementPenaltyBlocks);
    public float BaseCriticalChancePercent => baseCriticalChancePercent;
    public float CriticalChancePercent => Mathf.Clamp(
        baseCriticalChancePercent + luck * CriticalChancePercentPerLuck,
        0f,
        100f);
    public float CriticalDamageMultiplier => criticalDamageMultiplier;
    public float BaseEvasionChancePercent => baseEvasionChancePercent;
    public float EvasionChanceBeforeWeightPenaltyPercent => Mathf.Clamp(
        baseEvasionChancePercent +
        luck * EvasionChancePercentPerLuck +
        agility * EvasionChancePercentPerAgility,
        0f,
        100f);
    public float EvasionChancePercent => Mathf.Clamp(
        EvasionChanceBeforeWeightPenaltyPercent - OverencumberedEvasionPenaltyPercent,
        0f,
        100f);
    public CharacterSize Size => size;
    public CharacterType Type => type;
    public float BaseCarryingWeight => baseCarryingWeight;
    public float CurrentCarriedWeight => currentCarriedWeight;
    public float CarriedWeightRatio => baseCarryingWeight > 0f
        ? currentCarriedWeight / baseCarryingWeight
        : 0f;
    public bool IsOverencumbered => baseCarryingWeight > 0f &&
        CarriedWeightRatio >= OverencumberedThreshold;
    public float OverencumberedPenaltyPercent => IsOverencumbered
        ? Mathf.Max(0f, (CarriedWeightRatio - OverencumberedThreshold) * 100f)
        : 0f;
    public float OverencumberedEvasionPenaltyPercent => OverencumberedPenaltyPercent;
    public IReadOnlyList<UnityEngine.Object> InventorySlots => inventorySlots;
    public bool CanEquipHelmet => canEquipHelmet;
    public bool CanEquipChestArmor => canEquipChestArmor;
    public bool CanEquipLeggings => canEquipLeggings;
    public bool CanEquipShoes => canEquipShoes;
    public bool CanEquipMainhandWeapon => canEquipMainhandWeapon;
    public bool CanEquipOffhandWeapon => canEquipOffhandWeapon;
    public EquipmentData Helmet => helmet;
    public EquipmentData ChestArmor => chestArmor;
    public EquipmentData Leggings => leggings;
    public EquipmentData Shoes => shoes;
    public EquipmentData MainhandWeapon => mainhandWeapon;
    public EquipmentData OffhandWeapon => IsUsingTwoHandedMainhand
        ? null
        : offhandWeapon;
    public bool IsUsingTwoHandedMainhand =>
        mainhandWeapon is EarthMagicWeaponData earthWeapon &&
        earthWeapon.TwoHanded;
    public bool IsDefeated => currentHP <= 0;

    public void SetCurrentCarriedWeight(float weight)
    {
        currentCarriedWeight = Mathf.Max(0f, weight);
    }

    public void ReceiveDamage(int damage)
    {
        currentHP = Mathf.Max(0, currentHP - Mathf.Max(0, damage));
    }

    public bool TrySpendMana(int amount)
    {
        int safeAmount = Mathf.Max(0, amount);
        if (currentMP < safeAmount)
        {
            return false;
        }

        currentMP -= safeAmount;
        return true;
    }

    public int RestoreHealth(int amount)
    {
        int previousHP = currentHP;
        currentHP = Mathf.Min(maximumHP, currentHP + Mathf.Max(0, amount));
        return currentHP - previousHP;
    }

    public int RestoreMana(int amount)
    {
        int previousMP = currentMP;
        currentMP = Mathf.Min(maximumMP, currentMP + Mathf.Max(0, amount));
        return currentMP - previousMP;
    }

    public RecoveryItemData FindRecoveryItem(bool preferMana)
    {
        RecoveryItemData fallback = null;
        foreach (UnityEngine.Object item in inventorySlots)
        {
            RecoveryItemData recovery = item as RecoveryItemData;
            if (recovery == null)
            {
                continue;
            }

            bool restoresPreferredResource = preferMana
                ? recovery.ManaRestored > 0 && currentMP < maximumMP
                : recovery.HealthRestored > 0 && currentHP < maximumHP;
            if (restoresPreferredResource)
            {
                return recovery;
            }

            bool restoresOtherResource = preferMana
                ? recovery.HealthRestored > 0 && currentHP < maximumHP
                : recovery.ManaRestored > 0 && currentMP < maximumMP;
            if (fallback == null && restoresOtherResource)
            {
                fallback = recovery;
            }
        }

        return fallback;
    }

    public bool TryConsumeRecoveryItem(RecoveryItemData item)
    {
        if (item == null)
        {
            return false;
        }

        for (int index = 0; index < inventorySlots.Length; index++)
        {
            if (inventorySlots[index] != item)
            {
                continue;
            }

            int restoredHealth = RestoreHealth(item.HealthRestored);
            int restoredMana = RestoreMana(item.ManaRestored);
            if (restoredHealth <= 0 && restoredMana <= 0)
            {
                return false;
            }

            inventorySlots[index] = null;
            currentCarriedWeight = Mathf.Max(
                0f,
                currentCarriedWeight - item.Weight);
            return true;
        }

        return false;
    }

    public void DefeatImmediately()
    {
        currentHP = 0;
    }

    public bool IsSuccessfulEvasion(float rollPercent)
    {
        return Mathf.Clamp(rollPercent, 0f, 100f) < EvasionChancePercent;
    }

    public int ApplyEvasionToIncomingDamage(int incomingDamage, float rollPercent)
    {
        return IsSuccessfulEvasion(rollPercent)
            ? 0
            : Mathf.Max(0, incomingDamage);
    }

    public int ApplyArmorToPhysicalDamage(int incomingDamage)
    {
        if (incomingDamage <= 0)
        {
            return 0;
        }

        return Mathf.Max(1, incomingDamage - Armor);
    }

    public int ResolveIncomingPhysicalDamage(int incomingDamage, float evadeRollPercent)
    {
        if (IsSuccessfulEvasion(evadeRollPercent))
        {
            return 0;
        }

        return ApplyArmorToPhysicalDamage(incomingDamage);
    }

    private int GetEquippedArmor()
    {
        return GetEquipmentArmor(canEquipHelmet ? helmet : null) +
               GetEquipmentArmor(canEquipChestArmor ? chestArmor : null) +
               GetEquipmentArmor(canEquipLeggings ? leggings : null) +
               GetEquipmentArmor(canEquipShoes ? shoes : null) +
               GetEquipmentArmor(canEquipMainhandWeapon ? mainhandWeapon : null) +
               GetEquipmentArmor(canEquipOffhandWeapon ? OffhandWeapon : null);
    }

    private int GetEquippedMagicResistance()
    {
        return GetEquipmentMagicResistance(canEquipHelmet ? helmet : null) +
               GetEquipmentMagicResistance(canEquipChestArmor ? chestArmor : null) +
               GetEquipmentMagicResistance(canEquipLeggings ? leggings : null) +
               GetEquipmentMagicResistance(canEquipShoes ? shoes : null) +
               GetEquipmentMagicResistance(canEquipMainhandWeapon ? mainhandWeapon : null) +
               GetEquipmentMagicResistance(canEquipOffhandWeapon ? OffhandWeapon : null);
    }

    private static int GetEquipmentArmor(EquipmentData equipment)
    {
        return equipment != null ? equipment.Armor : 0;
    }

    private static int GetEquipmentMagicResistance(EquipmentData equipment)
    {
        return equipment != null ? equipment.MagicResistance : 0;
    }

    private void Awake()
    {
        ApplyTypeDefaults();
    }

    private void OnValidate()
    {
        ApplyTypeDefaults();
    }

    private void ApplyTypeDefaults()
    {
        unarmedAttackRange = DefaultUnarmedAttackRange;
        baseArmor = DefaultBaseArmor;
        baseMagicResistance = DefaultBaseMagicResistance;
        attackSpeed = DefaultAttackSpeed;
        baseMovementSpeedBlocksPerRound = DefaultMovementSpeedBlocksPerRound;
        baseCriticalChancePercent = DefaultBaseCriticalChancePercent;
        criticalDamageMultiplier = DefaultCriticalDamageMultiplier;
        baseEvasionChancePercent = DefaultBaseEvasionChancePercent;

        switch (type)
        {
            case CharacterType.Human:
                unarmedAttackDamage = HumanUnarmedAttackDamage;
                ApplyInventoryDefaults(
                    HumanBaseCarryingWeight,
                    HumanInventorySlotCount);
                SetEquipmentAvailability(true, true, true, true, true, true);
                break;

            case CharacterType.Goblin:
                unarmedAttackDamage = GoblinUnarmedAttackDamage;
                ApplyInventoryDefaults(
                    GoblinBaseCarryingWeight,
                    GoblinInventorySlotCount);
                SetEquipmentAvailability(true, false, false, false, true, true);
                chestArmor = null;
                leggings = null;
                shoes = null;
                break;
        }
    }

    private void ApplyInventoryDefaults(float carryingWeight, int slotCount)
    {
        baseCarryingWeight = carryingWeight;

        if (inventorySlots == null)
        {
            inventorySlots = new UnityEngine.Object[slotCount];
        }
        else if (inventorySlots.Length != slotCount)
        {
            Array.Resize(ref inventorySlots, slotCount);
        }
    }

    private void SetEquipmentAvailability(
        bool helmetAllowed,
        bool chestArmorAllowed,
        bool leggingsAllowed,
        bool shoesAllowed,
        bool mainhandAllowed,
        bool offhandAllowed)
    {
        canEquipHelmet = helmetAllowed;
        canEquipChestArmor = chestArmorAllowed;
        canEquipLeggings = leggingsAllowed;
        canEquipShoes = shoesAllowed;
        canEquipMainhandWeapon = mainhandAllowed;
        canEquipOffhandWeapon = offhandAllowed;
    }
}
