using UnityEngine;

public enum EquipmentRarity
{
    Common,
    Rare,
    VeryRare,
    Rarest,
    Quest,
    Special
}

public enum EquipmentSlot
{
    Helmet,
    ChestArmor,
    Leggings,
    Shoes,
    Mainhand,
    Offhand
}

[CreateAssetMenu(
    fileName = "NewEquipment",
    menuName = "Game/Equipment/Equipment Data")]
public class EquipmentData : ScriptableObject
{
    [SerializeField] private EquipmentSlot slot;
    [SerializeField, Min(0f)] private float weight;
    [SerializeField, Min(0)] private int itemValue;
    [SerializeField] private EquipmentRarity rarity = EquipmentRarity.Common;
    [SerializeField, Min(0)] private int armor;
    [SerializeField, Min(0)] private int magicResistance;
    [SerializeField, TextArea(3, 8)] private string description;

    public EquipmentSlot Slot => slot;
    public float Weight => weight;
    public int ItemValue => itemValue;
    public EquipmentRarity Rarity => rarity;
    public int Armor => armor;
    public int MagicResistance => magicResistance;
    public string Description => description;
    public Color NameColor => GetNameColor(rarity);

    public static Color GetNameColor(EquipmentRarity equipmentRarity)
    {
        switch (equipmentRarity)
        {
            case EquipmentRarity.Common:
                return Color.white;
            case EquipmentRarity.Rare:
                return new Color(0.1f, 0.25f, 0.8f);
            case EquipmentRarity.VeryRare:
                return new Color(0.65f, 0.25f, 0.9f);
            case EquipmentRarity.Rarest:
                return new Color(1f, 0.72f, 0.1f);
            case EquipmentRarity.Quest:
                return new Color(0.5f, 1f, 0.5f);
            case EquipmentRarity.Special:
                return new Color(1f, 0.2f, 0.2f);
            default:
                return Color.white;
        }
    }
}
