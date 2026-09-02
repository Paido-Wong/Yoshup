using System.Collections.Generic;
using UnityEngine;

public enum CombatTeam
{
    Player,
    Enemy
}

public enum CombatAttackStyle
{
    Melee,
    Ranged
}

public enum CombatRangedWeaponKind
{
    Bow,
    Crossbow
}

public enum FacingDirection
{
    Up,
    Right,
    Down,
    Left
}

public enum CombatantAlertState
{
    Normal,
    Alerted,
    Combat
}

[RequireComponent(typeof(Character))]
[RequireComponent(typeof(BoxCollider2D))]
public sealed class Dungeon_1_Boss_Combatant : MonoBehaviour
{
    public const int DefaultActionPointsPerRound = 1;
    public const int BaseSightRangeBlocks = 4;
    public const int BaseHearingRangeBlocks = 3;
    public const float NormalSightArcDegrees = 90f;
    public const float AlertedSightArcDegrees = 120f;
    public const int AlertedThreshold = 60;
    public const int CombatThreshold = 100;
    public const int StealthActionPointCost = 1;
    public const int StealthMovementPenaltyBlocks = 2;
    public const int StealthWalkingNoiseReductionBlocks = 2;
    public const float StealthRangedDamageMultiplier = 1.5f;
    public const float StealthMeleeDamageMultiplier = 3f;
    public const float StealthMeleeDamageMultiplierAgainstAlerted = 2f;
    public const int MeleeAttackNoiseRadiusBlocks = 2;
    public const int BowAttackNoiseRadiusBlocks = 2;
    public const int CrossbowAttackNoiseRadiusBlocks = 3;

    [SerializeField] private CombatTeam team;
    [SerializeField] private bool playerControllable;
    [SerializeField] private CombatAttackStyle attackStyle;
    [SerializeField] private CombatRangedWeaponKind rangedWeaponKind =
        CombatRangedWeaponKind.Bow;
    [SerializeField, Min(1)] private int attackRange = 1;
    [SerializeField] private Vector2Int gridCoordinates;
    [SerializeField] private bool useTeamDefaultFacing = true;
    [SerializeField] private FacingDirection facing = FacingDirection.Up;
    [SerializeField, Range(0, 100)] private int alertValue;
    [SerializeField, Min(0)] private int hearingRangeBlocks =
        BaseHearingRangeBlocks;

    private Character character;
    private int remainingActionPoints;
    private int remainingMovementBlocks;
    private bool hasAttacked;
    private bool hasMovedThisTurn;
    private bool turnEnded = true;
    private int lostContactRounds;
    private int pendingSoundAlertStimulus;
    private bool pendingCombatShout;
    private bool isInStealthMode;
    private readonly Dictionary<EarthMagicSkillData, int> skillCooldowns =
        new Dictionary<EarthMagicSkillData, int>();

    public event System.Action<Dungeon_1_Boss_Combatant> DefeatedOnCliff;

    public Character Character => character;
    public CombatTeam Team => team;
    public bool PlayerControllable => playerControllable;
    public CombatAttackStyle AttackStyle => attackStyle;
    public CombatRangedWeaponKind RangedWeaponKind => rangedWeaponKind;
    public int AttackRange => Mathf.Max(1, attackRange);
    public Vector2Int GridCoordinates => gridCoordinates;
    public FacingDirection Facing => facing;
    public int SightRangeBlocks => BaseSightRangeBlocks;
    public int HearingRangeBlocks => Mathf.Max(0, hearingRangeBlocks);
    public int AlertValue => alertValue;
    public int LostContactRounds => lostContactRounds;
    public CombatantAlertState AlertState => alertValue >= CombatThreshold
        ? CombatantAlertState.Combat
        : alertValue >= AlertedThreshold
            ? CombatantAlertState.Alerted
            : CombatantAlertState.Normal;
    public bool IsImmuneToStealthStrikeBonus =>
        AlertState == CombatantAlertState.Combat;
    public float CurrentSightArcDegrees => AlertState == CombatantAlertState.Normal
        ? NormalSightArcDegrees
        : AlertedSightArcDegrees;
    public int RemainingActionPoints => remainingActionPoints;
    public int RemainingMovementBlocks => remainingMovementBlocks;
    public bool HasAttacked => hasAttacked;
    public bool HasMovedThisTurn => hasMovedThisTurn;
    public bool TurnEnded => turnEnded;
    public bool IsInStealthMode => isInStealthMode;
    public int MaximumMovementBlocksThisTurn => Mathf.Max(
        0,
        character.MovementSpeedBlocksPerRound -
        (isInStealthMode ? StealthMovementPenaltyBlocks : 0));
    public int WalkingNoiseRadiusReductionBlocks => isInStealthMode
        ? StealthWalkingNoiseReductionBlocks
        : 0;
    public int AttackNoiseRadiusBlocks => attackStyle == CombatAttackStyle.Melee
        ? MeleeAttackNoiseRadiusBlocks
        : rangedWeaponKind == CombatRangedWeaponKind.Crossbow
            ? CrossbowAttackNoiseRadiusBlocks
            : BowAttackNoiseRadiusBlocks;
    public bool CanMove => !turnEnded &&
                           !hasAttacked &&
                           remainingMovementBlocks > 0 &&
                           !character.IsDefeated;
    public bool CanUseAction => !turnEnded &&
                                remainingActionPoints > 0 &&
                                !character.IsDefeated;

    private void Awake()
    {
        character = GetComponent<Character>();
        pendingCombatShout = alertValue >= CombatThreshold;
        if (useTeamDefaultFacing)
        {
            facing = team == CombatTeam.Player
                ? FacingDirection.Up
                : FacingDirection.Down;
        }
    }

    public void PlaceOnMap(Dungeon_1_Boss_Map map)
    {
        if (map != null && map.GetTile(gridCoordinates) != null)
        {
            transform.position = map.GetWorldPosition(gridCoordinates);
            ResolveLandingTerrain(map);
        }
    }

    public bool ForcePlaceOnMap(
        Vector2Int destination,
        Dungeon_1_Boss_Map map)
    {
        if (map == null || map.GetTile(destination) == null)
        {
            return false;
        }

        gridCoordinates = destination;
        transform.position = map.GetWorldPosition(destination);
        ResolveLandingTerrain(map);
        return true;
    }

    public void BeginTurn()
    {
        if (character.IsDefeated)
        {
            EndTurn();
            return;
        }

        remainingActionPoints = DefaultActionPointsPerRound;
        remainingMovementBlocks = MaximumMovementBlocksThisTurn;
        hasAttacked = false;
        hasMovedThisTurn = false;
        turnEnded = false;
        AdvanceSkillCooldowns();
    }

    public bool TryMoveTo(
        Vector2Int destination,
        int movementCost,
        Dungeon_1_Boss_Map map,
        Vector2Int finalStepDirection = default)
    {
        if (!CanMove ||
            map == null ||
            !map.IsWalkable(destination) ||
            movementCost < 0 ||
            movementCost > remainingMovementBlocks)
        {
            return false;
        }

        if (finalStepDirection != Vector2Int.zero)
        {
            FaceDirection(finalStepDirection);
        }
        else
        {
            FaceTowards(destination);
        }
        gridCoordinates = destination;
        remainingMovementBlocks -= movementCost;
        hasMovedThisTurn |= movementCost > 0;
        transform.position = map.GetWorldPosition(destination);
        return true;
    }

    public void FaceTowards(Vector2Int targetCoordinates)
    {
        Vector2Int delta = targetCoordinates - gridCoordinates;
        if (delta == Vector2Int.zero)
        {
            return;
        }

        FaceDirection(delta);
    }

    public void FaceDirection(Vector2Int direction)
    {
        if (direction == Vector2Int.zero)
        {
            return;
        }

        if (Mathf.Abs(direction.x) > Mathf.Abs(direction.y))
        {
            facing = direction.x > 0 ? FacingDirection.Right : FacingDirection.Left;
        }
        else
        {
            facing = direction.y > 0 ? FacingDirection.Up : FacingDirection.Down;
        }
    }

    public bool CanSee(
        Vector2Int targetCoordinates,
        Dungeon_1_Boss_Map map,
        System.Collections.Generic.ISet<Vector2Int> occupiedCoordinates = null)
    {
        if (character.IsDefeated || map == null)
        {
            return false;
        }

        Vector2Int offset = targetCoordinates - gridCoordinates;
        if (offset == Vector2Int.zero)
        {
            return true;
        }

        int distanceBlocks = Mathf.CeilToInt(offset.magnitude);
        if (distanceBlocks > SightRangeBlocks)
        {
            return false;
        }

        Vector2 facingVector = GetFacingVector();
        float minimumDot = Mathf.Cos(
            CurrentSightArcDegrees * 0.5f * Mathf.Deg2Rad);
        if (Vector2.Dot(facingVector, ((Vector2)offset).normalized) < minimumDot)
        {
            return false;
        }

        return map.HasLineOfSight(
            gridCoordinates,
            targetCoordinates,
            occupiedCoordinates);
    }

    private Vector2 GetFacingVector()
    {
        switch (facing)
        {
            case FacingDirection.Right:
                return Vector2.right;
            case FacingDirection.Down:
                return Vector2.down;
            case FacingDirection.Left:
                return Vector2.left;
            default:
                return Vector2.up;
        }
    }

    private void ResolveLandingTerrain(Dungeon_1_Boss_Map map)
    {
        if (map.IsCliff(gridCoordinates))
        {
            DefeatFromCliff();
        }
    }

    public void DefeatFromCliff()
    {
        if (character.IsDefeated)
        {
            return;
        }

        character.DefeatImmediately();
        EndTurn();
        DefeatedOnCliff?.Invoke(this);
    }

    public void AddAlert(int amount)
    {
        int previousValue = alertValue;
        alertValue = Mathf.Clamp(alertValue + amount, 0, CombatThreshold);
        if (previousValue < CombatThreshold && alertValue >= CombatThreshold)
        {
            pendingCombatShout = true;
        }
    }

    public void RegisterHeardHostileNoise(int alertIncrease)
    {
        pendingSoundAlertStimulus += Mathf.Max(0, alertIncrease);
    }

    public bool ConsumePendingCombatShout()
    {
        if (!pendingCombatShout)
        {
            return false;
        }

        pendingCombatShout = false;
        return true;
    }

    public void ResolveAwarenessAtRoundStart(
        int sightAlertStimulus,
        bool hasVisualContact)
    {
        int soundStimulus = pendingSoundAlertStimulus;
        int totalStimulus = Mathf.Max(0, sightAlertStimulus) + soundStimulus;
        bool hadContact = hasVisualContact || soundStimulus > 0;

        // Sound and sight are accumulated during the previous round and are
        // applied to Alert exactly once at the next round boundary.
        if (totalStimulus > 0)
        {
            AddAlert(totalStimulus);
        }

        if (hadContact)
        {
            lostContactRounds = 0;
        }
        else
        {
            lostContactRounds++;
            if (lostContactRounds >= 3)
            {
                AddAlert(-5);
            }
        }

        pendingSoundAlertStimulus = 0;
    }

    public bool TrySpendActionPointsForAttack(int actionPointCost = 1)
    {
        int safeCost = Mathf.Max(1, actionPointCost);
        if (!CanUseAction || remainingActionPoints < safeCost)
        {
            return false;
        }

        remainingActionPoints -= safeCost;
        hasAttacked = true;
        remainingMovementBlocks = 0;
        return true;
    }

    public bool CanUseEarthMagicSkill(EarthMagicSkillData skill)
    {
        if (skill == null ||
            !CanUseAction ||
            GetComponent<EarthMagicUser>() == null ||
            (skill.RequiresNoMovementThisTurn && hasMovedThisTurn))
        {
            return false;
        }

        return !skillCooldowns.TryGetValue(skill, out int turnsRemaining) ||
               turnsRemaining <= 0;
    }

    public bool TryCommitEarthMagicSkill(EarthMagicSkillData skill)
    {
        if (!CanUseEarthMagicSkill(skill) ||
            !character.TrySpendMana(skill.ManaCost))
        {
            return false;
        }

        remainingActionPoints--;
        hasAttacked = true;
        remainingMovementBlocks = 0;
        skillCooldowns[skill] = skill.CooldownTurns;
        return true;
    }

    public bool TrySpendActionPointForItem()
    {
        if (!CanUseAction)
        {
            return false;
        }

        remainingActionPoints--;
        remainingMovementBlocks = 0;
        return true;
    }

    public int GetSkillCooldownTurnsRemaining(EarthMagicSkillData skill)
    {
        return skill != null && skillCooldowns.TryGetValue(skill, out int value)
            ? Mathf.Max(0, value)
            : 0;
    }

    private void AdvanceSkillCooldowns()
    {
        if (skillCooldowns.Count == 0)
        {
            return;
        }

        List<EarthMagicSkillData> skills =
            new List<EarthMagicSkillData>(skillCooldowns.Keys);
        foreach (EarthMagicSkillData skill in skills)
        {
            skillCooldowns[skill] = Mathf.Max(0, skillCooldowns[skill] - 1);
        }
    }

    public bool TryEnterStealthMode()
    {
        if (isInStealthMode ||
            !CanUseAction ||
            remainingActionPoints < StealthActionPointCost)
        {
            return false;
        }

        remainingActionPoints -= StealthActionPointCost;
        remainingMovementBlocks = Mathf.Max(
            0,
            remainingMovementBlocks - StealthMovementPenaltyBlocks);
        isInStealthMode = true;
        return true;
    }

    public float GetStealthAttackDamageMultiplier(
        bool isRangedAttack,
        CombatantAlertState targetAlertState)
    {
        if (!isInStealthMode)
        {
            return 1f;
        }

        if (isRangedAttack)
        {
            return StealthRangedDamageMultiplier;
        }

        return targetAlertState == CombatantAlertState.Alerted
            ? StealthMeleeDamageMultiplierAgainstAlerted
            : StealthMeleeDamageMultiplier;
    }

    public void ExitStealthModeAfterDamage()
    {
        isInStealthMode = false;
    }

    public void EndTurn()
    {
        remainingActionPoints = 0;
        remainingMovementBlocks = 0;
        turnEnded = true;
    }
}
