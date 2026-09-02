using UnityEngine;

[CreateAssetMenu(
    fileName = "NewEarthMagicWeapon",
    menuName = "Game/Equipment/Earth Magic Ranged Weapon")]
public sealed class EarthMagicWeaponData : EquipmentData
{
    [SerializeField] private bool twoHanded = true;
    [SerializeField] private bool rangedWeapon = true;
    [SerializeField] private EarthMagicSkillData[] skills;

    public bool TwoHanded => twoHanded;
    public bool RangedWeapon => rangedWeapon;
    public System.Collections.Generic.IReadOnlyList<EarthMagicSkillData> Skills =>
        skills;
}
