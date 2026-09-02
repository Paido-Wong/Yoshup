using UnityEngine;

[CreateAssetMenu(
    fileName = "NewRecoveryItem",
    menuName = "Game/Items/Recovery Item")]
public sealed class RecoveryItemData : ScriptableObject
{
    [SerializeField, Min(0f)] private float weight;
    [SerializeField, Min(0)] private int itemValue;
    [SerializeField] private EquipmentRarity rarity = EquipmentRarity.Common;
    [SerializeField, Min(0)] private int healthRestored;
    [SerializeField, Min(0)] private int manaRestored;
    [SerializeField, Min(0)] private int noiseRadiusBlocks;

    public float Weight => weight;
    public int ItemValue => itemValue;
    public EquipmentRarity Rarity => rarity;
    public int HealthRestored => healthRestored;
    public int ManaRestored => manaRestored;
    public int NoiseRadiusBlocks => noiseRadiusBlocks;
    public Color NameColor => EquipmentData.GetNameColor(rarity);
}
