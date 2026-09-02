using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public readonly struct PhysicalAttackResult
{
    public PhysicalAttackResult(
        bool attackPerformed,
        bool evaded,
        bool critical,
        int damage)
    {
        AttackPerformed = attackPerformed;
        Evaded = evaded;
        Critical = critical;
        Damage = damage;
    }

    public bool AttackPerformed { get; }
    public bool Evaded { get; }
    public bool Critical { get; }
    public int Damage { get; }
}

public sealed class Dungeon_1_Boss_Combat_Controller : MonoBehaviour
{
    private const int CloseSightAlertStimulus = 120;
    private const int CloseSightDistanceBlocks = 3;
    private const float SightReductionPerExtraBlock = 0.1f;

    [SerializeField] private Dungeon_1_Boss_Map map;
    [SerializeField] private bool beginCombatOnStart = true;
    [SerializeField, Min(0)] private int walkingNoiseAlertIncrease = 5;
    [SerializeField, Min(1)] private int walkingNoiseRadiusBlocks = 2;
    [SerializeField, Min(0)] private int attackNoiseAlertIncrease = 5;
    [SerializeField, Min(1)] private int shoutRadiusBlocks = 7;
    [SerializeField, Min(0)] private int shoutAlertIncrease = 80;

    private readonly List<Dungeon_1_Boss_Combatant> combatants =
        new List<Dungeon_1_Boss_Combatant>();
    private int activeCombatantIndex = -1;
    private bool automaticTurnRunning;

    public IReadOnlyList<Dungeon_1_Boss_Combatant> Combatants => combatants;
    public Dungeon_1_Boss_Combatant ActiveCombatant =>
        activeCombatantIndex >= 0 && activeCombatantIndex < combatants.Count
            ? combatants[activeCombatantIndex]
            : null;

    private void Awake()
    {
        if (map == null)
        {
            map = GetComponent<Dungeon_1_Boss_Map>();
        }
    }

    private void Start()
    {
        RegisterSceneCombatants();
        if (beginCombatOnStart && combatants.Count > 0)
        {
            BeginCombat();
        }
    }

    public void RegisterSceneCombatants()
    {
        combatants.Clear();
        Dungeon_1_Boss_Combatant[] sceneCombatants =
            FindObjectsByType<Dungeon_1_Boss_Combatant>(
                FindObjectsInactive.Exclude);

        foreach (Dungeon_1_Boss_Combatant combatant in sceneCombatants)
        {
            RegisterCombatant(combatant);
        }
    }

    public void RegisterCombatant(Dungeon_1_Boss_Combatant combatant)
    {
        if (combatant == null || combatants.Contains(combatant))
        {
            return;
        }

        int playerSpawnIndex = 0;
        foreach (Dungeon_1_Boss_Combatant registered in combatants)
        {
            if (registered.PlayerControllable)
            {
                playerSpawnIndex++;
            }
        }

        combatants.Add(combatant);
        combatant.DefeatedOnCliff -= HandleCombatantDefeatedOnCliff;
        combatant.DefeatedOnCliff += HandleCombatantDefeatedOnCliff;
        if (combatant.PlayerControllable &&
            playerSpawnIndex < Dungeon_1_Boss_Map.PlayerSpawnCoordinates.Length)
        {
            combatant.ForcePlaceOnMap(
                Dungeon_1_Boss_Map.PlayerSpawnCoordinates[playerSpawnIndex],
                map);
        }
        else
        {
            combatant.PlaceOnMap(map);
        }
    }

    public void BeginCombat()
    {
        if (combatants.Count == 0)
        {
            return;
        }

        BuildInitiativeOrder();

        foreach (Dungeon_1_Boss_Combatant combatant in combatants)
        {
            combatant.EndTurn();
        }

        activeCombatantIndex = FindNextLivingCombatantIndex(-1);
        ProcessEnemyAwarenessAtRoundStart();
        ActiveCombatant?.BeginTurn();
        StartAutomaticTurnIfNeeded();
    }

    private void BuildInitiativeOrder()
    {
        // Shuffle first so equal-Agility combatants receive a random order.
        for (int i = combatants.Count - 1; i > 0; i--)
        {
            int randomIndex = Random.Range(0, i + 1);
            Dungeon_1_Boss_Combatant value = combatants[i];
            combatants[i] = combatants[randomIndex];
            combatants[randomIndex] = value;
        }

        // Stable insertion sort preserves the shuffled order for Initiative ties.
        for (int i = 1; i < combatants.Count; i++)
        {
            Dungeon_1_Boss_Combatant value = combatants[i];
            int valueInitiative = value.Character.Agility;
            int insertIndex = i - 1;

            while (insertIndex >= 0 &&
                   combatants[insertIndex].Character.Agility < valueInitiative)
            {
                combatants[insertIndex + 1] = combatants[insertIndex];
                insertIndex--;
            }

            combatants[insertIndex + 1] = value;
        }
    }

    public bool TrySelectActiveCombatant(Dungeon_1_Boss_Combatant combatant)
    {
        return combatant != null &&
               combatant == ActiveCombatant &&
               !combatant.TurnEnded;
    }

    public IReadOnlyList<Dungeon_1_Boss_Combatant>
        GetSelectablePlayerCombatantsInCurrentGroup()
    {
        List<Dungeon_1_Boss_Combatant> selectableCombatants =
            new List<Dungeon_1_Boss_Combatant>();
        Dungeon_1_Boss_Combatant active = ActiveCombatant;

        if (active == null || !active.PlayerControllable)
        {
            return selectableCombatants;
        }

        for (int index = activeCombatantIndex;
             index < combatants.Count;
             index++)
        {
            Dungeon_1_Boss_Combatant candidate = combatants[index];
            if (!candidate.PlayerControllable)
            {
                break;
            }

            if (!candidate.Character.IsDefeated)
            {
                selectableCombatants.Add(candidate);
            }
        }

        return selectableCombatants;
    }

    public bool TryChoosePlayerCombatantToActNext(
        Dungeon_1_Boss_Combatant selectedCombatant)
    {
        Dungeon_1_Boss_Combatant active = ActiveCombatant;
        if (active == null ||
            selectedCombatant == null ||
            !active.PlayerControllable ||
            !selectedCombatant.PlayerControllable ||
            active.HasAttacked ||
            active.RemainingActionPoints !=
                Dungeon_1_Boss_Combatant.DefaultActionPointsPerRound ||
            active.RemainingMovementBlocks !=
                active.MaximumMovementBlocksThisTurn)
        {
            return false;
        }

        int selectedIndex = FindSelectablePlayerCombatantIndex(selectedCombatant);
        if (selectedIndex < 0)
        {
            return false;
        }

        if (selectedIndex == activeCombatantIndex)
        {
            return true;
        }

        active.EndTurn();
        combatants[selectedIndex] = active;
        combatants[activeCombatantIndex] = selectedCombatant;
        selectedCombatant.BeginTurn();
        return true;
    }

    public bool TryMoveActiveCombatant(Vector2Int destination)
    {
        Dungeon_1_Boss_Combatant active = ActiveCombatant;
        if (active == null ||
            IsOccupied(destination, active) ||
            map.GetTile(destination) == null)
        {
            return false;
        }

        HashSet<Vector2Int> occupiedCoordinates =
            GetOccupiedCoordinates(active);

        List<Vector2Int> path = map.FindPath(
            active.GridCoordinates,
            destination,
            occupiedCoordinates);
        if (path.Count == 0 && destination != active.GridCoordinates)
        {
            return false;
        }

        Vector2Int previousStep = path.Count >= 2
            ? path[path.Count - 2]
            : active.GridCoordinates;
        bool moved = active.TryMoveTo(
            destination,
            map.GetPathMovementCost(path),
            map,
            destination - previousStep);
        if (moved && path.Count > 0)
        {
            EmitHostileNoise(
                active,
                destination,
                walkingNoiseRadiusBlocks,
                walkingNoiseAlertIncrease,
                active.WalkingNoiseRadiusReductionBlocks);
        }

        return moved;
    }

    public bool TryEnterStealthModeForActiveCombatant()
    {
        Dungeon_1_Boss_Combatant active = ActiveCombatant;
        return active != null &&
               active.PlayerControllable &&
               active.TryEnterStealthMode();
    }

    public PhysicalAttackResult TryAttackWithActiveCombatant(
        Dungeon_1_Boss_Combatant target,
        bool isRangedAttack = false,
        int actionPointCost = 1)
    {
        Dungeon_1_Boss_Combatant attacker = ActiveCombatant;
        if (!CanAttackTarget(attacker, target, isRangedAttack))
        {
            return new PhysicalAttackResult(false, false, false, 0);
        }

        if (!attacker.TrySpendActionPointsForAttack(actionPointCost))
        {
            return new PhysicalAttackResult(false, false, false, 0);
        }

        attacker.FaceTowards(target.GridCoordinates);
        CombatantAlertState targetAlertStateAtAttackStart = target.AlertState;
        bool targetImmuneToStealthBonusAtAttackStart =
            target.IsImmuneToStealthStrikeBonus;

        bool silentStealthMelee =
            attacker.IsInStealthMode && !isRangedAttack;
        if (!silentStealthMelee)
        {
            EmitHostileNoise(
                attacker,
                attacker.GridCoordinates,
                attacker.AttackNoiseRadiusBlocks,
                attackNoiseAlertIncrease);
        }

        float targetEvasion = target.Character.EvasionChancePercent +
            map.GetTargetEvasionModifierPercent(
                attacker.GridCoordinates,
                target.GridCoordinates);
        targetEvasion = Mathf.Clamp(targetEvasion, 0f, 100f);

        // A stealth strike against a still-Normal target cannot be evaded.
        // Use the state captured before attack noise so the attack itself cannot
        // retroactively grant the target an evasion roll.
        bool bypassesEvasion =
            attacker.IsInStealthMode &&
            targetAlertStateAtAttackStart == CombatantAlertState.Normal;
        bool evaded = !bypassesEvasion &&
            Random.Range(0f, 100f) < targetEvasion;
        if (evaded)
        {
            return new PhysicalAttackResult(true, true, false, 0);
        }

        bool critical = Random.Range(0f, 100f) <
                        attacker.Character.CriticalChancePercent;
        int rawDamage = attacker.Character.UnarmedAttackDamage;
        if (attacker.IsInStealthMode &&
            !targetImmuneToStealthBonusAtAttackStart)
        {
            rawDamage = Mathf.RoundToInt(
                rawDamage *
                attacker.GetStealthAttackDamageMultiplier(
                    isRangedAttack,
                    targetAlertStateAtAttackStart));
        }
        if (critical)
        {
            rawDamage = Mathf.RoundToInt(
                rawDamage * attacker.Character.CriticalDamageMultiplier);
        }

        int finalDamage = target.Character.ApplyArmorToPhysicalDamage(rawDamage);
        target.Character.ReceiveDamage(finalDamage);
        if (finalDamage > 0 && attacker.IsInStealthMode)
        {
            attacker.ExitStealthModeAfterDamage();
        }
        return new PhysicalAttackResult(true, false, critical, finalDamage);
    }

    public bool CanActiveCombatantAttack(Dungeon_1_Boss_Combatant target)
    {
        Dungeon_1_Boss_Combatant active = ActiveCombatant;
        return CanAttackTarget(
            active,
            target,
            active != null && active.AttackStyle == CombatAttackStyle.Ranged);
    }

    public void EndActiveTurn()
    {
        Dungeon_1_Boss_Combatant active = ActiveCombatant;
        if (active == null)
        {
            return;
        }

        active.EndTurn();
        int previousIndex = activeCombatantIndex;
        activeCombatantIndex = FindNextLivingCombatantIndex(activeCombatantIndex);
        if (activeCombatantIndex >= 0 && activeCombatantIndex <= previousIndex)
        {
            map.AdvanceTorchRound();
            ProcessEnemyAwarenessAtRoundStart();
        }
        ActiveCombatant?.BeginTurn();
        StartAutomaticTurnIfNeeded();
    }

    /// <summary>
    /// Emits noise for data-driven actions such as using an item, changing
    /// equipment, casting magic, or interacting with a scene object. A radius
    /// of zero is intentionally silent.
    /// </summary>
    public void EmitConfiguredActionNoise(
        Dungeon_1_Boss_Combatant source,
        int noiseRadiusBlocks)
    {
        EmitConfiguredActionNoise(
            source,
            noiseRadiusBlocks,
            attackNoiseAlertIncrease);
    }

    public void EmitConfiguredActionNoise(
        Dungeon_1_Boss_Combatant source,
        int noiseRadiusBlocks,
        int alertIncrease)
    {
        if (source == null || noiseRadiusBlocks <= 0 || alertIncrease <= 0)
        {
            return;
        }

        EmitHostileNoise(
            source,
            source.GridCoordinates,
            noiseRadiusBlocks,
            alertIncrease);
    }

    public void EmitTorchActionNoise(
        Dungeon_1_Boss_Combatant source,
        bool breakingTorch)
    {
        EmitConfiguredActionNoise(
            source,
            breakingTorch
                ? Dungeon_1_Boss_Torch.BreakNoiseRadiusBlocks
                : Dungeon_1_Boss_Torch.LightNoiseRadiusBlocks,
            attackNoiseAlertIncrease);
    }

    public PhysicalAttackResult TryUseEarthMagicSkill(
        EarthMagicSkillData skill,
        Dungeon_1_Boss_Combatant target)
    {
        Dungeon_1_Boss_Combatant caster = ActiveCombatant;
        if (!CanUseEarthMagicSkill(caster, skill, target))
        {
            return new PhysicalAttackResult(false, false, false, 0);
        }

        if (!caster.TryCommitEarthMagicSkill(skill))
        {
            return new PhysicalAttackResult(false, false, false, 0);
        }

        caster.FaceTowards(target.GridCoordinates);
        EmitConfiguredActionNoise(caster, skill.NoiseRadiusBlocks);

        int finalDamage = 0;
        bool evaded = false;
        if (skill.PhysicalDamage > 0)
        {
            float evasion = target.Character.EvasionChancePercent +
                map.GetTargetEvasionModifierPercent(
                    caster.GridCoordinates,
                    target.GridCoordinates);
            evaded = Random.Range(0f, 100f) < Mathf.Clamp(evasion, 0f, 100f);
            if (!evaded)
            {
                finalDamage = target.Character.ApplyArmorToPhysicalDamage(
                    skill.PhysicalDamage);
                target.Character.ReceiveDamage(finalDamage);
            }
        }

        if (skill.Effect == EarthMagicSkillEffect.PermanentMudSwamp)
        {
            map.CreatePermanentMudSwamp(
                target.GridCoordinates,
                skill.AreaWidth,
                skill.AreaHeight);
        }

        return new PhysicalAttackResult(true, evaded, false, finalDamage);
    }

    private bool CanUseEarthMagicSkill(
        Dungeon_1_Boss_Combatant caster,
        EarthMagicSkillData skill,
        Dungeon_1_Boss_Combatant target)
    {
        if (caster == null ||
            skill == null ||
            target == null ||
            caster.Team == target.Team ||
            target.Character.IsDefeated ||
            caster.Character.CurrentMP < skill.ManaCost ||
            !caster.CanUseEarthMagicSkill(skill) ||
            !IsSkillGrantedByEquippedDirtRod(caster.Character, skill) ||
            GridDistanceBlocks(caster.GridCoordinates, target.GridCoordinates) >
                skill.RangeBlocks)
        {
            return false;
        }

        return !skill.RequiresLineOfSight ||
               map.HasLineOfSight(
                   caster.GridCoordinates,
                   target.GridCoordinates,
                   GetOccupiedCoordinates(caster, target));
    }

    private static bool IsSkillGrantedByEquippedDirtRod(
        Character character,
        EarthMagicSkillData skill)
    {
        EarthMagicWeaponData weapon =
            character.MainhandWeapon as EarthMagicWeaponData;
        if (weapon == null || !weapon.RangedWeapon || !weapon.TwoHanded)
        {
            return false;
        }

        foreach (EarthMagicSkillData grantedSkill in weapon.Skills)
        {
            if (grantedSkill == skill)
            {
                return true;
            }
        }

        return false;
    }

    private bool CanAttackTarget(
        Dungeon_1_Boss_Combatant attacker,
        Dungeon_1_Boss_Combatant target,
        bool isRangedAttack)
    {
        if (attacker == null ||
            target == null ||
            attacker == target ||
            attacker.Team == target.Team ||
            target.Character.IsDefeated ||
            !attacker.CanUseAction)
        {
            return false;
        }

        int attackRange = attacker.AttackRange;
        if (isRangedAttack)
        {
            attackRange = map.GetModifiedRangedAttackRange(
                attackRange,
                attacker.GridCoordinates,
                target.GridCoordinates);

            if (!map.HasLineOfSight(
                    attacker.GridCoordinates,
                    target.GridCoordinates,
                    GetOccupiedCoordinates(attacker, target)))
            {
                return false;
            }
        }

        return ManhattanDistance(
            attacker.GridCoordinates,
            target.GridCoordinates) <= attackRange;
    }

    private bool IsOccupied(
        Vector2Int coordinates,
        Dungeon_1_Boss_Combatant ignoredCombatant)
    {
        foreach (Dungeon_1_Boss_Combatant combatant in combatants)
        {
            if (combatant != ignoredCombatant &&
                !combatant.Character.IsDefeated &&
                combatant.GridCoordinates == coordinates)
            {
                return true;
            }
        }

        return false;
    }

    private int FindSelectablePlayerCombatantIndex(
        Dungeon_1_Boss_Combatant selectedCombatant)
    {
        for (int index = activeCombatantIndex;
             index < combatants.Count;
             index++)
        {
            Dungeon_1_Boss_Combatant candidate = combatants[index];
            if (!candidate.PlayerControllable)
            {
                break;
            }

            if (candidate == selectedCombatant &&
                !candidate.Character.IsDefeated)
            {
                return index;
            }
        }

        return -1;
    }

    public IReadOnlyList<Vector2Int> GetActiveCombatantReachableCoordinates()
    {
        Dungeon_1_Boss_Combatant active = ActiveCombatant;
        if (active == null || !active.CanMove)
        {
            return new List<Vector2Int>();
        }

        return map.GetReachableCoordinates(
            active.GridCoordinates,
            active.RemainingMovementBlocks,
            GetOccupiedCoordinates(active));
    }

    private void StartAutomaticTurnIfNeeded()
    {
        if (!automaticTurnRunning &&
            ActiveCombatant != null &&
            !ActiveCombatant.PlayerControllable)
        {
            StartCoroutine(ProcessAutomaticTurns());
        }
    }

    private IEnumerator ProcessAutomaticTurns()
    {
        automaticTurnRunning = true;

        while (ActiveCombatant != null &&
               !ActiveCombatant.PlayerControllable)
        {
            yield return new WaitForSeconds(0.25f);
            if (!ExecuteActiveNonPlayerTurn())
            {
                ActiveCombatant?.EndTurn();
                activeCombatantIndex = -1;
                break;
            }

            Dungeon_1_Boss_Combatant finished = ActiveCombatant;
            finished.EndTurn();
            int previousIndex = activeCombatantIndex;
            activeCombatantIndex = FindNextLivingCombatantIndex(activeCombatantIndex);
            if (activeCombatantIndex >= 0 && activeCombatantIndex <= previousIndex)
            {
                map.AdvanceTorchRound();
                ProcessEnemyAwarenessAtRoundStart();
            }
            ActiveCombatant?.BeginTurn();
        }

        automaticTurnRunning = false;
    }

    private bool ExecuteActiveNonPlayerTurn()
    {
        Dungeon_1_Boss_Combatant active = ActiveCombatant;
        if (active == null)
        {
            return false;
        }

        if (active.ConsumePendingCombatShout())
        {
            BroadcastShout(active);
            return true;
        }

        if (active.AlertState == CombatantAlertState.Normal)
        {
            return true;
        }

        if (active.AlertState == CombatantAlertState.Alerted)
        {
            PatrolClockwise(active);
            return true;
        }

        Dungeon_1_Boss_Combatant target = FindNearestEnemy(active);
        if (target == null)
        {
            return false;
        }

        if (active.Character.MainhandWeapon is EarthMagicWeaponData)
        {
            ExecuteAutomaticMagicUserTurn(active, target);
            return true;
        }

        bool ranged = active.AttackStyle == CombatAttackStyle.Ranged;
        if (CanAttackTarget(active, target, ranged))
        {
            TryAttackWithActiveCombatant(target, ranged);
            return true;
        }

        if (ranged)
        {
            MoveRangedCombatant(active, target);
        }
        else
        {
            MoveMeleeCombatant(active, target);
        }

        if (CanAttackTarget(active, target, ranged))
        {
            TryAttackWithActiveCombatant(target, ranged);
        }

        return true;
    }

    private void ExecuteAutomaticMagicUserTurn(
        Dungeon_1_Boss_Combatant caster,
        Dungeon_1_Boss_Combatant target)
    {
        EarthMagicWeaponData weapon =
            caster.Character.MainhandWeapon as EarthMagicWeaponData;
        if (weapon == null)
        {
            return;
        }

        if (TryUseLowManaRecoveryItem(caster, target))
        {
            return;
        }

        List<EarthMagicSkillData> orderedSkills =
            new List<EarthMagicSkillData>();
        foreach (EarthMagicSkillData skill in weapon.Skills)
        {
            if (skill != null)
            {
                orderedSkills.Add(skill);
            }
        }
        orderedSkills.Sort((first, second) =>
            second.CooldownTurns.CompareTo(first.CooldownTurns));

        EarthMagicSkillData preferredMobileSkill = null;
        foreach (EarthMagicSkillData skill in orderedSkills)
        {
            if (!CanUseEarthMagicSkill(caster, skill, target))
            {
                continue;
            }

            if (skill.RequiresNoMovementThisTurn)
            {
                TryUseEarthMagicSkill(skill, target);
                return;
            }

            preferredMobileSkill = skill;
            break;
        }

        MoveMagicUserAwayWhileKeepingSight(
            caster,
            target,
            preferredMobileSkill != null
                ? preferredMobileSkill.RangeBlocks
                : int.MaxValue);

        // Moving invalidates stationary spells; try the remaining usable
        // spells again in the same longest-cooldown-first order.
        foreach (EarthMagicSkillData skill in orderedSkills)
        {
            if (CanUseEarthMagicSkill(caster, skill, target) &&
                TryUseEarthMagicSkill(skill, target).AttackPerformed)
            {
                return;
            }
        }
    }

    private bool TryUseLowManaRecoveryItem(
        Dungeon_1_Boss_Combatant caster,
        Dungeon_1_Boss_Combatant nearestEnemy)
    {
        bool enemyIsSafelyDistant = GridDistanceBlocks(
            caster.GridCoordinates,
            nearestEnemy.GridCoordinates) >= 4;
        bool manaIsHalfOrLower =
            caster.Character.CurrentMP * 2 <= caster.Character.MaximumMP;
        if (!enemyIsSafelyDistant ||
            !manaIsHalfOrLower ||
            !caster.CanUseAction)
        {
            return false;
        }

        RecoveryItemData item = caster.Character.FindRecoveryItem(
            preferMana: true);
        if (item == null || !caster.Character.TryConsumeRecoveryItem(item))
        {
            return false;
        }

        caster.TrySpendActionPointForItem();

        EmitConfiguredActionNoise(caster, item.NoiseRadiusBlocks);
        return true;
    }

    private void MoveMagicUserAwayWhileKeepingSight(
        Dungeon_1_Boss_Combatant caster,
        Dungeon_1_Boss_Combatant nearestEnemy,
        int maximumCastingRange)
    {
        if (!caster.CanMove)
        {
            return;
        }

        HashSet<Vector2Int> occupied = GetOccupiedCoordinates(caster);
        List<Vector2Int> reachable = map.GetReachableCoordinates(
            caster.GridCoordinates,
            caster.RemainingMovementBlocks,
            occupied);
        reachable.Add(caster.GridCoordinates);

        Vector2Int best = caster.GridCoordinates;
        int bestEnemyDistance = GridDistanceBlocks(
            best,
            nearestEnemy.GridCoordinates);
        bool bestWithinCastingRange =
            bestEnemyDistance <= maximumCastingRange;
        int bestCliffSafety = Mathf.Min(2, map.GetDistanceToNearestCliff(best));

        foreach (Vector2Int candidate in reachable)
        {
            if (!map.HasLineOfSight(
                    candidate,
                    nearestEnemy.GridCoordinates,
                    GetOccupiedCoordinates(caster, nearestEnemy)))
            {
                continue;
            }

            int enemyDistance = GridDistanceBlocks(
                candidate,
                nearestEnemy.GridCoordinates);
            if (enemyDistance > maximumCastingRange)
            {
                continue;
            }
            int cliffSafety = Mathf.Min(
                2,
                map.GetDistanceToNearestCliff(candidate));
            if (!bestWithinCastingRange ||
                enemyDistance > bestEnemyDistance ||
                (enemyDistance == bestEnemyDistance &&
                 cliffSafety > bestCliffSafety))
            {
                best = candidate;
                bestEnemyDistance = enemyDistance;
                bestCliffSafety = cliffSafety;
                bestWithinCastingRange = true;
            }
        }

        if (best == caster.GridCoordinates)
        {
            return;
        }

        MoveAlongPath(
            caster,
            map.FindPath(caster.GridCoordinates, best, occupied));
    }

    private Dungeon_1_Boss_Combatant FindNearestEnemy(
        Dungeon_1_Boss_Combatant active)
    {
        Dungeon_1_Boss_Combatant nearest = null;
        int nearestDistance = int.MaxValue;

        foreach (Dungeon_1_Boss_Combatant candidate in combatants)
        {
            if (candidate == active ||
                candidate.Team == active.Team ||
                candidate.Character.IsDefeated)
            {
                continue;
            }

            int distance = ManhattanDistance(
                active.GridCoordinates,
                candidate.GridCoordinates);
            if (distance < nearestDistance)
            {
                nearest = candidate;
                nearestDistance = distance;
            }
        }

        return nearest;
    }

    private void MoveMeleeCombatant(
        Dungeon_1_Boss_Combatant active,
        Dungeon_1_Boss_Combatant target)
    {
        HashSet<Vector2Int> occupied = GetOccupiedCoordinates(active);
        List<Vector2Int> bestPath = null;
        int bestPathCost = int.MaxValue;
        int bestCliffSafety = -1;
        Vector2Int[] adjacentCoordinates =
        {
            target.GridCoordinates + Vector2Int.up,
            target.GridCoordinates + Vector2Int.down,
            target.GridCoordinates + Vector2Int.left,
            target.GridCoordinates + Vector2Int.right
        };

        foreach (Vector2Int destination in adjacentCoordinates)
        {
            List<Vector2Int> path = map.FindPath(
                active.GridCoordinates,
                destination,
                occupied);
            int pathCost = map.GetPathMovementCost(path);
            int cliffSafety = Mathf.Min(
                2,
                map.GetDistanceToNearestCliff(destination));
            if (path.Count > 0 &&
                (bestPath == null ||
                 pathCost < bestPathCost ||
                 (pathCost == bestPathCost && cliffSafety > bestCliffSafety)))
            {
                bestPath = path;
                bestPathCost = pathCost;
                bestCliffSafety = cliffSafety;
            }
        }

        MoveAlongPath(active, bestPath);
    }

    private void MoveRangedCombatant(
        Dungeon_1_Boss_Combatant active,
        Dungeon_1_Boss_Combatant target)
    {
        HashSet<Vector2Int> occupied = GetOccupiedCoordinates(active);
        List<Vector2Int> reachable = map.GetReachableCoordinates(
            active.GridCoordinates,
            active.RemainingMovementBlocks,
            occupied);
        reachable.Add(active.GridCoordinates);

        Vector2Int bestCoordinates = active.GridCoordinates;
        TerrainHeight bestHeight = map.GetTile(bestCoordinates).Height;
        int bestDistance = ManhattanDistance(bestCoordinates, target.GridCoordinates);
        int bestCliffSafety = Mathf.Min(
            2,
            map.GetDistanceToNearestCliff(bestCoordinates));

        foreach (Vector2Int candidate in reachable)
        {
            if (!map.HasLineOfSight(
                    candidate,
                    target.GridCoordinates,
                    GetOccupiedCoordinates(active, target)))
            {
                continue;
            }

            TerrainHeight candidateHeight = map.GetTile(candidate).Height;
            int candidateDistance = ManhattanDistance(
                candidate,
                target.GridCoordinates);
            int candidateCliffSafety = Mathf.Min(
                2,
                map.GetDistanceToNearestCliff(candidate));
            if (candidateHeight > bestHeight ||
                (candidateHeight == bestHeight &&
                 (candidateDistance < bestDistance ||
                  (candidateDistance == bestDistance &&
                   candidateCliffSafety > bestCliffSafety))))
            {
                bestCoordinates = candidate;
                bestHeight = candidateHeight;
                bestDistance = candidateDistance;
                bestCliffSafety = candidateCliffSafety;
            }
        }

        if (bestCoordinates != active.GridCoordinates)
        {
            List<Vector2Int> path = map.FindPath(
                active.GridCoordinates,
                bestCoordinates,
                occupied);
            MoveAlongPath(active, path);
        }
        else
        {
            MoveMeleeCombatant(active, target);
        }
    }

    private void MoveAlongPath(
        Dungeon_1_Boss_Combatant active,
        List<Vector2Int> path)
    {
        if (path == null || path.Count == 0 || !active.CanMove)
        {
            return;
        }

        int movementCost = 0;
        int destinationIndex = -1;
        for (int index = 0; index < path.Count; index++)
        {
            int stepCost = map.GetMovementCostForTile(path[index]);
            if (movementCost + stepCost > active.RemainingMovementBlocks)
            {
                break;
            }

            movementCost += stepCost;
            destinationIndex = index;
        }
        if (destinationIndex < 0)
        {
            return;
        }

        Vector2Int destination = path[destinationIndex];
        Vector2Int previousStep = destinationIndex >= 1
            ? path[destinationIndex - 1]
            : active.GridCoordinates;
        if (active.TryMoveTo(
                destination,
                movementCost,
                map,
                destination - previousStep))
        {
            EmitHostileNoise(
                active,
                destination,
                walkingNoiseRadiusBlocks,
                walkingNoiseAlertIncrease,
                active.WalkingNoiseRadiusReductionBlocks);
        }
    }

    private void PatrolClockwise(Dungeon_1_Boss_Combatant active)
    {
        Vector2Int forward = GetFacingVector(active.Facing);
        Vector2Int right = new Vector2Int(forward.y, -forward.x);
        Vector2Int left = -right;
        Vector2Int[] choices = { forward, right, left, -forward };
        HashSet<Vector2Int> occupied = GetOccupiedCoordinates(active);

        Vector2Int selectedDirection = Vector2Int.zero;
        int selectedSafety = -1;
        foreach (Vector2Int direction in choices)
        {
            Vector2Int destination = active.GridCoordinates + direction;
            if (!map.IsWalkable(destination, occupied) ||
                map.GetMovementCostForTile(destination) >
                    active.RemainingMovementBlocks)
            {
                continue;
            }

            int safety = Mathf.Min(
                2,
                map.GetDistanceToNearestCliff(destination));
            if (safety > selectedSafety)
            {
                selectedDirection = direction;
                selectedSafety = safety;
            }
        }

        if (selectedDirection != Vector2Int.zero)
        {
            Vector2Int destination = active.GridCoordinates + selectedDirection;
            if (active.TryMoveTo(
                    destination,
                    map.GetMovementCostForTile(destination),
                    map,
                    selectedDirection))
            {
                EmitHostileNoise(
                    active,
                    destination,
                    walkingNoiseRadiusBlocks,
                    walkingNoiseAlertIncrease,
                    active.WalkingNoiseRadiusReductionBlocks);
            }
        }
    }

    private void ProcessEnemyAwarenessAtRoundStart()
    {
        foreach (Dungeon_1_Boss_Combatant observer in combatants)
        {
            if (observer.Team != CombatTeam.Enemy || observer.Character.IsDefeated)
            {
                continue;
            }

            bool hasVisualContact = false;
            int strongestSightStimulus = 0;
            foreach (Dungeon_1_Boss_Combatant target in combatants)
            {
                if (target.Team == observer.Team || target.Character.IsDefeated)
                {
                    continue;
                }

                if (observer.CanSee(
                        target.GridCoordinates,
                        map,
                        GetOccupiedCoordinates(observer, target)))
                {
                    hasVisualContact = true;
                    strongestSightStimulus = Mathf.Max(
                        strongestSightStimulus,
                        CalculateSightAlertStimulus(observer, target));
                }
            }

            observer.ResolveAwarenessAtRoundStart(
                strongestSightStimulus,
                hasVisualContact);
        }
    }

    private int CalculateSightAlertStimulus(
        Dungeon_1_Boss_Combatant observer,
        Dungeon_1_Boss_Combatant target)
    {
        int distanceBlocks = GridDistanceBlocks(
            observer.GridCoordinates,
            target.GridCoordinates);
        int extraDistance = Mathf.Max(
            0,
            distanceBlocks - CloseSightDistanceBlocks);
        float distanceMultiplier = Mathf.Max(
            0f,
            1f - extraDistance * SightReductionPerExtraBlock);

        int lightLevel = map.GetTorchLightLevel(target.GridCoordinates);
        float lightMultiplier = 1f +
            lightLevel *
            Dungeon_1_Boss_Map.StealthPenaltyPerLightLevelPercent /
            100f;

        return Mathf.RoundToInt(
            CloseSightAlertStimulus * distanceMultiplier * lightMultiplier);
    }

    private void EmitHostileNoise(
        Dungeon_1_Boss_Combatant source,
        Vector2Int origin,
        int radiusBlocks,
        int alertIncrease,
        int radiusReductionBlocks = 0)
    {
        foreach (Dungeon_1_Boss_Combatant listener in combatants)
        {
            if (listener == source ||
                listener.Team == source.Team ||
                listener.Team != CombatTeam.Enemy ||
                listener.Character.IsDefeated)
            {
                continue;
            }

            int enhancedHearingBonus = Mathf.Max(
                0,
                listener.HearingRangeBlocks -
                Dungeon_1_Boss_Combatant.BaseHearingRangeBlocks);
            int effectiveNoiseRadius = Mathf.Max(
                0,
                radiusBlocks - Mathf.Max(0, radiusReductionBlocks) +
                enhancedHearingBonus);
            int audibleRadius = Mathf.Min(
                effectiveNoiseRadius,
                listener.HearingRangeBlocks);
            if (audibleRadius <= 0)
            {
                continue;
            }

            if (map.IsSoundAudible(
                    origin,
                    listener.GridCoordinates,
                    audibleRadius))
            {
                listener.RegisterHeardHostileNoise(alertIncrease);
            }
        }
    }

    private void BroadcastShout(Dungeon_1_Boss_Combatant source)
    {
        foreach (Dungeon_1_Boss_Combatant listener in combatants)
        {
            if (listener == source ||
                listener.Team != source.Team ||
                listener.Character.IsDefeated)
            {
                continue;
            }

            int audibleRadius = Mathf.Min(
                shoutRadiusBlocks,
                listener.HearingRangeBlocks);
            if (map.IsSoundAudible(
                    source.GridCoordinates,
                    listener.GridCoordinates,
                    audibleRadius))
            {
                listener.RegisterHeardHostileNoise(shoutAlertIncrease);
            }
        }
    }

    private void HandleCombatantDefeatedOnCliff(
        Dungeon_1_Boss_Combatant defeated)
    {
        if (defeated == ActiveCombatant)
        {
            EndActiveTurn();
        }
    }

    private static Vector2Int GetFacingVector(FacingDirection facing)
    {
        switch (facing)
        {
            case FacingDirection.Right:
                return Vector2Int.right;
            case FacingDirection.Down:
                return Vector2Int.down;
            case FacingDirection.Left:
                return Vector2Int.left;
            default:
                return Vector2Int.up;
        }
    }

    private HashSet<Vector2Int> GetOccupiedCoordinates(
        params Dungeon_1_Boss_Combatant[] ignoredCombatants)
    {
        HashSet<Vector2Int> occupied = new HashSet<Vector2Int>();
        foreach (Dungeon_1_Boss_Combatant combatant in combatants)
        {
            if (combatant.Character.IsDefeated ||
                System.Array.IndexOf(ignoredCombatants, combatant) >= 0)
            {
                continue;
            }

            occupied.Add(combatant.GridCoordinates);
        }

        return occupied;
    }

    private int FindNextLivingCombatantIndex(int currentIndex)
    {
        if (combatants.Count == 0)
        {
            return -1;
        }

        for (int offset = 1; offset <= combatants.Count; offset++)
        {
            int candidateIndex = (currentIndex + offset) % combatants.Count;
            if (!combatants[candidateIndex].Character.IsDefeated)
            {
                return candidateIndex;
            }
        }

        return -1;
    }

    private static int ManhattanDistance(Vector2Int first, Vector2Int second)
    {
        return Mathf.Abs(first.x - second.x) +
               Mathf.Abs(first.y - second.y);
    }

    private static int GridDistanceBlocks(Vector2Int first, Vector2Int second)
    {
        return Mathf.CeilToInt(Vector2Int.Distance(first, second));
    }
}
