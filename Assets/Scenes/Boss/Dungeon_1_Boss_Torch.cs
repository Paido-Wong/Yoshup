using UnityEngine;
using UnityEngine.Rendering.Universal;

public sealed class Dungeon_1_Boss_Torch : MonoBehaviour
{
    public const int LightNoiseRadiusBlocks = 1;
    public const int BreakNoiseRadiusBlocks = 2;

    private const int MinimumLifetimeRounds = 80;
    private const int MaximumLifetimeRounds = 120;
    private const int NormalLightLevel = 7;
    private const int FullBurnLightLevel = 10;
    private const int FullBurnConsumptionPerRound = 3;

    private Vector2Int coordinates;
    private Light2D visualLight;
    private float blockSize;
    private int remainingRounds;
    private bool isLit;
    private bool isFullBurn;
    private bool isBroken;

    public Vector2Int Coordinates => coordinates;
    public int RemainingRounds => remainingRounds;
    public bool IsLit => isLit;
    public bool IsFullBurn => isFullBurn;
    public bool IsBroken => isBroken;
    public bool IsCarryable => false;
    public int CurrentMaximumLightLevel => isFullBurn
        ? FullBurnLightLevel
        : NormalLightLevel;

    public void Initialize(
        Vector2Int torchCoordinates,
        Light2D light,
        float mapBlockSize)
    {
        coordinates = torchCoordinates;
        visualLight = light;
        blockSize = mapBlockSize;
        LightNormally();
    }

    public int GetLightLevelAt(Vector2Int targetCoordinates)
    {
        if (!isLit || isBroken)
        {
            return 0;
        }

        int blockDistance = Mathf.CeilToInt(
            Vector2Int.Distance(targetCoordinates, coordinates));
        return Mathf.Max(0, CurrentMaximumLightLevel - blockDistance);
    }

    public void AdvanceRound()
    {
        if (!isLit || isBroken)
        {
            return;
        }

        remainingRounds -= isFullBurn ? FullBurnConsumptionPerRound : 1;
        if (remainingRounds <= 0)
        {
            Extinguish();
        }
    }

    public void HitWithFireAttack()
    {
        if (isBroken)
        {
            return;
        }

        if (!isLit)
        {
            LightNormally();
            return;
        }

        isFullBurn = true;
        UpdateVisualLight();
    }

    public bool TryLightWithFlintAndSteel()
    {
        if (isBroken || isLit)
        {
            return false;
        }

        LightNormally();
        return true;
    }

    public void BreakTorch()
    {
        isBroken = true;
        isLit = false;
        isFullBurn = false;
        remainingRounds = 0;
        UpdateVisualLight();
    }

    public void Extinguish()
    {
        isLit = false;
        isFullBurn = false;
        remainingRounds = 0;
        UpdateVisualLight();
    }

    private void LightNormally()
    {
        isLit = true;
        isFullBurn = false;
        remainingRounds = Random.Range(
            MinimumLifetimeRounds,
            MaximumLifetimeRounds + 1);
        UpdateVisualLight();
    }

    private void UpdateVisualLight()
    {
        if (visualLight == null)
        {
            return;
        }

        visualLight.enabled = isLit && !isBroken;
        visualLight.pointLightOuterRadius =
            CurrentMaximumLightLevel * blockSize;
        visualLight.pointLightInnerRadius =
            visualLight.pointLightOuterRadius * 0.25f;
        visualLight.intensity = isFullBurn ? 1.2f : 0.8f;
    }
}
