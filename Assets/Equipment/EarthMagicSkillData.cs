using UnityEngine;

public enum EarthMagicSkillEffect
{
    RangedPhysicalDamage,
    PermanentMudSwamp
}

[CreateAssetMenu(
    fileName = "NewEarthMagicSkill",
    menuName = "Game/Skills/Earth Magic Skill")]
public sealed class EarthMagicSkillData : ScriptableObject
{
    [SerializeField] private EarthMagicSkillEffect effect;
    [SerializeField, Min(0)] private int manaCost;
    [SerializeField, Min(0)] private int cooldownTurns;
    [SerializeField, Min(1)] private int rangeBlocks = 1;
    [SerializeField, Min(0)] private int physicalDamage;
    [SerializeField, Min(0)] private int areaWidth = 1;
    [SerializeField, Min(0)] private int areaHeight = 1;
    [SerializeField] private bool requiresLineOfSight = true;
    [SerializeField] private bool requiresNoMovementThisTurn;
    [SerializeField, Min(0)] private int noiseRadiusBlocks;

    public EarthMagicSkillEffect Effect => effect;
    public int ManaCost => manaCost;
    public int CooldownTurns => cooldownTurns;
    public int RangeBlocks => rangeBlocks;
    public int PhysicalDamage => physicalDamage;
    public int AreaWidth => areaWidth;
    public int AreaHeight => areaHeight;
    public bool RequiresLineOfSight => requiresLineOfSight;
    public bool RequiresNoMovementThisTurn => requiresNoMovementThisTurn;
    public int NoiseRadiusBlocks => noiseRadiusBlocks;
}
