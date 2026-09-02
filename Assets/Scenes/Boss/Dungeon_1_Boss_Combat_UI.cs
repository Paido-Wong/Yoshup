using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

public sealed class Dungeon_1_Boss_Combat_UI : MonoBehaviour
{
    [SerializeField] private Dungeon_1_Boss_Map map;
    [SerializeField] private Dungeon_1_Boss_Combat_Controller combatController;

    private Font runtimeFont;
    private Text statusText;
    private Button stealthButton;
    private Button splashMudButton;
    private Button mudSwampButton;
    private EarthMagicSkillData selectedEarthSkill;
    private RectTransform turnOrderContainer;
    private Dungeon_1_Boss_Combatant lastActiveCombatant;
    private int lastCombatantCount = -1;

    private void Awake()
    {
        if (map == null)
        {
            map = GetComponent<Dungeon_1_Boss_Map>();
        }
        if (combatController == null)
        {
            combatController = GetComponent<Dungeon_1_Boss_Combat_Controller>();
        }

        runtimeFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        BuildInterface();
    }

    private void Update()
    {
        RefreshInterface();
        HandleWorldClick();
    }

    private void HandleWorldClick()
    {
        if (Mouse.current == null ||
            !Mouse.current.leftButton.wasPressedThisFrame ||
            (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()))
        {
            return;
        }

        Dungeon_1_Boss_Combatant active = combatController.ActiveCombatant;
        if (active == null || !active.PlayerControllable)
        {
            return;
        }

        Vector2 screenPosition = Mouse.current.position.ReadValue();
        Vector3 worldPosition = Camera.main.ScreenToWorldPoint(screenPosition);
        Collider2D[] hits = Physics2D.OverlapPointAll(worldPosition);
        if (hits.Length == 0)
        {
            return;
        }

        Dungeon_1_Boss_Combatant clickedCombatant = null;
        Dungeon_1_Boss_Map_Tile clickedTile = null;
        foreach (Collider2D hit in hits)
        {
            clickedCombatant ??= hit.GetComponent<Dungeon_1_Boss_Combatant>();
            clickedTile ??= hit.GetComponent<Dungeon_1_Boss_Map_Tile>();
        }

        if (clickedCombatant != null)
        {
            if (clickedCombatant.PlayerControllable)
            {
                combatController.TryChoosePlayerCombatantToActNext(clickedCombatant);
            }
            else
            {
                if (selectedEarthSkill != null)
                {
                    PhysicalAttackResult result =
                        combatController.TryUseEarthMagicSkill(
                            selectedEarthSkill,
                            clickedCombatant);
                    if (result.AttackPerformed)
                    {
                        selectedEarthSkill = null;
                    }
                }
                else
                {
                    combatController.TryAttackWithActiveCombatant(
                        clickedCombatant,
                        active.AttackStyle == CombatAttackStyle.Ranged);
                }
            }
            return;
        }

        if (clickedTile != null)
        {
            combatController.TryMoveActiveCombatant(clickedTile.Coordinates);
        }
    }

    private void RefreshInterface()
    {
        Dungeon_1_Boss_Combatant active = combatController.ActiveCombatant;
        if (active != lastActiveCombatant ||
            combatController.Combatants.Count != lastCombatantCount)
        {
            RebuildTurnOrder();
            lastActiveCombatant = active;
            lastCombatantCount = combatController.Combatants.Count;
            selectedEarthSkill = null;
        }

        map.ClearHighlights();
        if (active == null)
        {
            statusText.text = "Waiting for combatants";
            if (stealthButton != null)
            {
                stealthButton.interactable = false;
            }
            SetEarthSkillButtons(null);
            return;
        }

        Dungeon_1_Boss_Map_Tile activeTile = map.GetTile(active.GridCoordinates);
        activeTile?.SetHighlight(TileHighlight.Selected);

        if (active.PlayerControllable)
        {
            IReadOnlyList<Vector2Int> reachable =
                combatController.GetActiveCombatantReachableCoordinates();
            foreach (Vector2Int coordinates in reachable)
            {
                map.GetTile(coordinates)?.SetHighlight(TileHighlight.Movable);
            }

            foreach (Dungeon_1_Boss_Combatant combatant in combatController.Combatants)
            {
                if (combatController.CanActiveCombatantAttack(combatant))
                {
                    map.GetTile(combatant.GridCoordinates)?.SetHighlight(
                        TileHighlight.Attackable);
                }
            }
        }

        statusText.text =
            $"{active.name}  |  AP {active.RemainingActionPoints}  |  " +
            $"Move {active.RemainingMovementBlocks}" +
            (active.IsInStealthMode ? "  |  STEALTH" : string.Empty) +
            (selectedEarthSkill != null
                ? $"  |  TARGET: {selectedEarthSkill.name}"
                : string.Empty);

        if (stealthButton != null)
        {
            stealthButton.interactable =
                active.PlayerControllable &&
                !active.IsInStealthMode &&
                active.CanUseAction;
        }
        SetEarthSkillButtons(active);
    }

    private void BuildInterface()
    {
        EnsureEventSystem();

        GameObject canvasObject = new GameObject(
            "Dungeon 1 Boss Combat UI",
            typeof(Canvas),
            typeof(CanvasScaler),
            typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(transform, false);

        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        statusText = CreateText(
            "Active Character Status",
            canvasObject.transform,
            new Vector2(20f, -20f),
            new Vector2(700f, 48f),
            TextAnchor.MiddleLeft,
            24);
        RectTransform statusRect = statusText.rectTransform;
        statusRect.anchorMin = new Vector2(0f, 1f);
        statusRect.anchorMax = new Vector2(0f, 1f);
        statusRect.pivot = new Vector2(0f, 1f);

        Button endTurnButton = CreateButton(
            "End Turn",
            canvasObject.transform,
            new Vector2(20f, 20f),
            new Vector2(180f, 56f));
        RectTransform endTurnRect = endTurnButton.GetComponent<RectTransform>();
        endTurnRect.anchorMin = Vector2.zero;
        endTurnRect.anchorMax = Vector2.zero;
        endTurnRect.pivot = Vector2.zero;
        endTurnButton.onClick.AddListener(combatController.EndActiveTurn);

        stealthButton = CreateButton(
            "Enter Stealth",
            canvasObject.transform,
            new Vector2(220f, 20f),
            new Vector2(200f, 56f));
        RectTransform stealthRect = stealthButton.GetComponent<RectTransform>();
        stealthRect.anchorMin = Vector2.zero;
        stealthRect.anchorMax = Vector2.zero;
        stealthRect.pivot = Vector2.zero;
        stealthButton.onClick.AddListener(
            () => combatController.TryEnterStealthModeForActiveCombatant());

        splashMudButton = CreateButton(
            "Splash Mud",
            canvasObject.transform,
            new Vector2(440f, 20f),
            new Vector2(190f, 56f));
        ConfigureBottomButton(splashMudButton);
        splashMudButton.onClick.AddListener(() => SelectEarthSkill(0));

        mudSwampButton = CreateButton(
            "Mud Swamp",
            canvasObject.transform,
            new Vector2(650f, 20f),
            new Vector2(190f, 56f));
        ConfigureBottomButton(mudSwampButton);
        mudSwampButton.onClick.AddListener(() => SelectEarthSkill(1));

        GameObject silk = new GameObject(
            "Red Silk Turn Order",
            typeof(RectTransform),
            typeof(Image));
        silk.transform.SetParent(canvasObject.transform, false);
        RectTransform silkRect = silk.GetComponent<RectTransform>();
        silkRect.anchorMin = new Vector2(1f, 0.08f);
        silkRect.anchorMax = new Vector2(1f, 0.92f);
        silkRect.pivot = new Vector2(1f, 0.5f);
        silkRect.anchoredPosition = new Vector2(-22f, 0f);
        silkRect.sizeDelta = new Vector2(190f, 0f);
        silk.GetComponent<Image>().color = new Color(0.36f, 0.015f, 0.025f, 0.94f);

        VerticalLayoutGroup layout = silk.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(14, 14, 18, 18);
        layout.spacing = 10f;
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.childControlHeight = false;
        layout.childControlWidth = true;
        layout.childForceExpandHeight = false;

        Text title = CreateText(
            "Turn Order Title",
            silk.transform,
            Vector2.zero,
            new Vector2(0f, 42f),
            TextAnchor.MiddleCenter,
            22);
        title.text = "TURN ORDER";

        GameObject orderObject = new GameObject(
            "Chess Badge Order",
            typeof(RectTransform),
            typeof(VerticalLayoutGroup));
        orderObject.transform.SetParent(silk.transform, false);
        turnOrderContainer = orderObject.GetComponent<RectTransform>();
        turnOrderContainer.sizeDelta = new Vector2(0f, 650f);
        VerticalLayoutGroup orderLayout = orderObject.GetComponent<VerticalLayoutGroup>();
        orderLayout.spacing = 8f;
        orderLayout.childControlHeight = false;
        orderLayout.childControlWidth = true;
        orderLayout.childForceExpandHeight = false;
    }

    private void ConfigureBottomButton(Button button)
    {
        RectTransform rect = button.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.zero;
        rect.pivot = Vector2.zero;
    }

    private void SelectEarthSkill(int skillIndex)
    {
        Dungeon_1_Boss_Combatant active = combatController.ActiveCombatant;
        EarthMagicWeaponData weapon = active != null
            ? active.Character.MainhandWeapon as EarthMagicWeaponData
            : null;
        if (weapon == null ||
            skillIndex < 0 ||
            skillIndex >= weapon.Skills.Count)
        {
            selectedEarthSkill = null;
            return;
        }

        EarthMagicSkillData skill = weapon.Skills[skillIndex];
        selectedEarthSkill = active.CanUseEarthMagicSkill(skill) &&
                             active.Character.CurrentMP >= skill.ManaCost
            ? skill
            : null;
    }

    private void SetEarthSkillButtons(Dungeon_1_Boss_Combatant active)
    {
        EarthMagicWeaponData weapon = active != null
            ? active.Character.MainhandWeapon as EarthMagicWeaponData
            : null;
        SetEarthSkillButtonState(splashMudButton, active, weapon, 0);
        SetEarthSkillButtonState(mudSwampButton, active, weapon, 1);
    }

    private static void SetEarthSkillButtonState(
        Button button,
        Dungeon_1_Boss_Combatant active,
        EarthMagicWeaponData weapon,
        int skillIndex)
    {
        if (button == null)
        {
            return;
        }

        if (active == null ||
            !active.PlayerControllable ||
            weapon == null ||
            skillIndex >= weapon.Skills.Count)
        {
            button.interactable = false;
            return;
        }

        EarthMagicSkillData skill = weapon.Skills[skillIndex];
        button.interactable = active.CanUseEarthMagicSkill(skill) &&
                              active.Character.CurrentMP >= skill.ManaCost;
    }

    private void RebuildTurnOrder()
    {
        if (turnOrderContainer == null)
        {
            return;
        }

        for (int i = turnOrderContainer.childCount - 1; i >= 0; i--)
        {
            Destroy(turnOrderContainer.GetChild(i).gameObject);
        }

        foreach (Dungeon_1_Boss_Combatant combatant in combatController.Combatants)
        {
            GameObject badge = new GameObject(
                $"{combatant.name} Chess Badge",
                typeof(RectTransform),
                typeof(Image),
                typeof(LayoutElement));
            badge.transform.SetParent(turnOrderContainer, false);
            badge.GetComponent<RectTransform>().sizeDelta = new Vector2(0f, 52f);
            badge.GetComponent<LayoutElement>().preferredHeight = 52f;
            badge.GetComponent<Image>().color =
                combatant == combatController.ActiveCombatant
                    ? new Color(0.92f, 0.66f, 0.18f, 1f)
                    : new Color(0.16f, 0.025f, 0.03f, 0.95f);

            Text label = CreateText(
                "Badge Label",
                badge.transform,
                Vector2.zero,
                Vector2.zero,
                TextAnchor.MiddleCenter,
                18);
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = Vector2.zero;
            label.rectTransform.offsetMax = Vector2.zero;
            label.text = $"♟  {combatant.name}";
        }
    }

    private Text CreateText(
        string objectName,
        Transform parent,
        Vector2 anchoredPosition,
        Vector2 size,
        TextAnchor alignment,
        int fontSize)
    {
        GameObject textObject = new GameObject(
            objectName,
            typeof(RectTransform),
            typeof(Text));
        textObject.transform.SetParent(parent, false);
        RectTransform rect = textObject.GetComponent<RectTransform>();
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = size;

        Text text = textObject.GetComponent<Text>();
        text.font = runtimeFont;
        text.fontSize = fontSize;
        text.alignment = alignment;
        text.color = Color.white;
        text.raycastTarget = false;
        return text;
    }

    private Button CreateButton(
        string label,
        Transform parent,
        Vector2 anchoredPosition,
        Vector2 size)
    {
        GameObject buttonObject = new GameObject(
            label,
            typeof(RectTransform),
            typeof(Image),
            typeof(Button));
        buttonObject.transform.SetParent(parent, false);
        RectTransform rect = buttonObject.GetComponent<RectTransform>();
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = size;
        buttonObject.GetComponent<Image>().color =
            new Color(0.44f, 0.055f, 0.045f, 0.96f);

        Text text = CreateText(
            "Label",
            buttonObject.transform,
            Vector2.zero,
            Vector2.zero,
            TextAnchor.MiddleCenter,
            22);
        text.rectTransform.anchorMin = Vector2.zero;
        text.rectTransform.anchorMax = Vector2.one;
        text.rectTransform.offsetMin = Vector2.zero;
        text.rectTransform.offsetMax = Vector2.zero;
        text.text = label;
        return buttonObject.GetComponent<Button>();
    }

    private static void EnsureEventSystem()
    {
        if (EventSystem.current != null)
        {
            return;
        }

        GameObject eventSystemObject = new GameObject(
            "EventSystem",
            typeof(EventSystem),
            typeof(InputSystemUIInputModule));
        eventSystemObject.GetComponent<InputSystemUIInputModule>()
            .AssignDefaultActions();
    }
}
