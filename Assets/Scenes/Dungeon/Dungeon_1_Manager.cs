using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class Dungeon_1_Manager : MonoBehaviour
{
    [Header("Main Path Room Count")]
    [SerializeField, Min(1)] private int minRoomCount = 2;
    [SerializeField, Min(1)] private int maxRoomCount = 6;

    [Header("Branch Probability")]
    [SerializeField, Range(0f, 100f)] private float oneBranchChance = 80f;
    [SerializeField, Range(0f, 100f)] private float twoBranchChance = 15f;
    [SerializeField, Range(0f, 100f)] private float threeBranchChance = 5f;

    [Header("Extra Room Probability")]
    [SerializeField, Range(0f, 100f)] private float oneExtraRoomChance = 80f;
    [SerializeField, Range(0f, 100f)] private float twoExtraRoomChance = 15f;
    [SerializeField, Range(0f, 100f)] private float threeExtraRoomChance = 5f;

    [Header("Map Settings")]
    [SerializeField, Min(1f)] private float roomSpacing = 180f;
    [SerializeField, Min(1)] private int generationAttempts = 100;

    [Header("Map Auto Fit")]
    [SerializeField, Min(0f)] private float mapPadding = 60f;
    [SerializeField, Range(0.05f, 1f)] private float minimumMapScale = 0.10f;

    [Header("Map Connections")]
    [SerializeField, Min(1f)] private float connectionThickness = 8f;
    [SerializeField] private Color connectionColor = new Color(0.75f, 0.75f, 0.75f, 1f);

    [Header("Room Navigation Colors")]
    [SerializeField] private Color currentRoomColor = Color.white;
    [SerializeField] private Color availableRoomColor = new Color(0.45f, 0.85f, 1f, 1f);
    [SerializeField] private Color visitedRoomColor = new Color(0.72f, 0.72f, 0.72f, 1f);
    [SerializeField] private Color revealedRoomColor = new Color(1f, 0.88f, 0.45f, 1f);
    [SerializeField] private Color lockedRoomColor = new Color(0.35f, 0.35f, 0.35f, 1f);

    [Header("Room Reveal")]
    [SerializeField, Range(0, 2)] private int revealDistance = 0;
    [SerializeField] private string hiddenRoomText = "?";

    [Header("Available Room Pulse")]
    [SerializeField, Range(0.01f, 0.2f)] private float pulseAmount = 0.06f;
    [SerializeField, Range(0.1f, 5f)] private float pulseSpeed = 2f;

    [Header("Map UI")]
    [SerializeField] private RectTransform roomContainer;
    [SerializeField] private GameObject roomNodePrefab;

    [Header("Continuous Dungeon View")]
    [SerializeField, Min(2f)] private float dungeonCellSize = 18f;
    [SerializeField] private Color floorCellColor = new Color(0.35f, 0.34f, 0.32f, 1f);
    [SerializeField] private Color corridorCellColor = new Color(0.42f, 0.38f, 0.31f, 1f);
    [SerializeField] private Color wallCellColor = new Color(0.16f, 0.17f, 0.18f, 1f);

    private class RoomData
    {
        public Vector2Int gridPosition;
        public DungeonRoomPurpose roomType;
        public RoomData parent;
        public readonly List<RoomData> children = new List<RoomData>();
        public GameObject uiObject;
        public Button button;
        public Image backgroundImage;
        public TMP_Text typeText;
        public bool visited;
        public bool revealed;
        public Vector3 baseNodeScale = Vector3.one;

        // The direction used to reach this room from its parent.
        public Vector2Int incomingDirection;

        public RoomData(Vector2Int position, DungeonRoomPurpose type)
        {
            gridPosition = position;
            roomType = type;
        }
    }

    private readonly Vector2Int[] directions =
    {
        Vector2Int.up,
        Vector2Int.down,
        Vector2Int.left,
        Vector2Int.right
    };

    private readonly List<RoomData> rooms = new List<RoomData>();
    private readonly Dictionary<Vector2Int, RoomData> occupiedPositions =
        new Dictionary<Vector2Int, RoomData>();
    private readonly Dungeon_1_Continuous_Layout continuousLayout =
        new Dungeon_1_Continuous_Layout();

    private RoomData startRoom;
    private RoomData currentRoom;

    private void Start()
    {
        GenerateDungeon();
    }

    private void Update()
    {
        AnimateAvailableRooms();
    }

    public void GenerateDungeon()
    {
        if (!SettingsAreValid())
        {
            return;
        }

        ClearMapUI();

        for (int attempt = 0; attempt < generationAttempts; attempt++)
        {
            if (!TryGenerateDungeon())
            {
                continue;
            }

            BuildContinuousLayout();
            InitializeNavigation();
            BuildContinuousMapUI();
            Debug.Log(
                $"Dungeon 1 generated successfully with {rooms.Count} total rooms.");
            return;
        }

        ClearDungeonData();
        Debug.LogError(
            $"Dungeon 1 generation failed after {generationAttempts} attempts.");
    }

    private bool TryGenerateDungeon()
    {
        ClearDungeonData();

        startRoom = new RoomData(Vector2Int.zero, DungeonRoomPurpose.Gate);
        AddRoom(startRoom);

        int mainPathRoomCount = Random.Range(minRoomCount, maxRoomCount + 1);
        List<RoomData> mainPathRooms;

        if (!GenerateMainPath(mainPathRoomCount, out mainPathRooms))
        {
            return false;
        }

        // All branch rooms are completed before any extra room is generated.
        List<RoomData> branchRooms = GenerateBranches(mainPathRooms);
        GenerateAllExtraRooms(branchRooms);

        // This must remain the final AddRoom call.
        if (!CreateBossRoom())
        {
            return false;
        }

        return ValidateDungeon(mainPathRoomCount);
    }

    private bool GenerateMainPath(
        int mainPathRoomCount,
        out List<RoomData> mainPathRooms)
    {
        mainPathRooms = new List<RoomData>(mainPathRoomCount);
        RoomData currentRoom = startRoom;

        // The first direction is exactly 25% for each cardinal direction.
        Vector2Int currentDirection = directions[Random.Range(0, directions.Length)];

        for (int i = 0; i < mainPathRoomCount; i++)
        {
            List<Vector2Int> validDirections = GetValidDirections(currentRoom);
            if (validDirections.Count == 0)
            {
                return false;
            }

            Vector2Int selectedDirection;

            if (i == 0)
            {
                // START must use the already-selected first direction.
                if (!validDirections.Contains(currentDirection))
                {
                    return false;
                }

                selectedDirection = currentDirection;
            }
            else
            {
                selectedDirection = SelectPathDirection(
                    validDirections,
                    currentDirection);
            }

            RoomData newRoom = CreateChildRoom(
                currentRoom,
                selectedDirection,
                GetRandomNormalRoomType());

            if (newRoom == null)
            {
                return false;
            }

            mainPathRooms.Add(newRoom);
            currentRoom = newRoom;
            currentDirection = selectedDirection;
        }

        return true;
    }

    private List<RoomData> GenerateBranches(List<RoomData> mainPathRooms)
    {
        int requestedBranches = GetBranchCount();
        List<RoomData> branchRooms = new List<RoomData>(requestedBranches);

        while (branchRooms.Count < requestedBranches)
        {
            List<RoomData> availableParents = new List<RoomData>();

            foreach (RoomData parent in mainPathRooms)
            {
                if (GetValidDirections(parent).Count > 0)
                {
                    availableParents.Add(parent);
                }
            }

            if (availableParents.Count == 0)
            {
                break;
            }

            RoomData selectedParent =
                availableParents[Random.Range(0, availableParents.Count)];
            List<Vector2Int> validDirections = GetValidDirections(selectedParent);
            Vector2Int selectedDirection =
                validDirections[Random.Range(0, validDirections.Count)];

            RoomData branchRoom = CreateChildRoom(
                selectedParent,
                selectedDirection,
                GetRandomNormalRoomType());

            if (branchRoom != null)
            {
                branchRooms.Add(branchRoom);
            }
        }

        return branchRooms;
    }

    private void GenerateAllExtraRooms(List<RoomData> branchRooms)
    {
        foreach (RoomData branchRoom in branchRooms)
        {
            GenerateExtraRooms(branchRoom, GetExtraRoomCount());
        }
    }

    private void GenerateExtraRooms(RoomData branchRoom, int extraRoomCount)
    {
        RoomData currentRoom = branchRoom;
        Vector2Int currentDirection = branchRoom.incomingDirection;

        for (int i = 0; i < extraRoomCount; i++)
        {
            List<Vector2Int> validDirections = GetValidDirections(currentRoom);
            if (validDirections.Count == 0)
            {
                return;
            }

            Vector2Int selectedDirection = SelectPathDirection(
                validDirections,
                currentDirection);

            RoomData extraRoom = CreateChildRoom(
                currentRoom,
                selectedDirection,
                GetRandomNormalRoomType());

            if (extraRoom == null)
            {
                return;
            }

            currentRoom = extraRoom;
            currentDirection = selectedDirection;
        }
    }

    private Vector2Int SelectPathDirection(
        List<Vector2Int> validDirections,
        Vector2Int currentDirection)
    {
        bool canContinue = validDirections.Contains(currentDirection);
        List<Vector2Int> turnDirections = new List<Vector2Int>();

        foreach (Vector2Int direction in validDirections)
        {
            if (direction != currentDirection)
            {
                turnDirections.Add(direction);
            }
        }

        // If both choices exist, this is a true 75% continue / 25% turn split.
        if (canContinue && (turnDirections.Count == 0 || Random.value < 0.75f))
        {
            return currentDirection;
        }

        if (turnDirections.Count > 0)
        {
            return turnDirections[Random.Range(0, turnDirections.Count)];
        }

        return validDirections[Random.Range(0, validDirections.Count)];
    }

    private bool CreateBossRoom()
    {
        List<RoomData> possibleParents = new List<RoomData>();

        foreach (RoomData room in rooms)
        {
            if (room != startRoom &&
                room.roomType != DungeonRoomPurpose.BossRoom &&
                room.children.Count == 0 &&
                GetValidDirections(room).Count > 0)
            {
                possibleParents.Add(room);
            }
        }

        if (possibleParents.Count == 0)
        {
            return false;
        }

        Shuffle(possibleParents);

        foreach (RoomData parent in possibleParents)
        {
            List<Vector2Int> validDirections = GetValidDirections(parent);
            Shuffle(validDirections);

            foreach (Vector2Int direction in validDirections)
            {
                if (CreateChildRoom(parent, direction, DungeonRoomPurpose.BossRoom) != null)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private RoomData CreateChildRoom(
        RoomData parent,
        Vector2Int direction,
        DungeonRoomPurpose type)
    {
        Vector2Int position = parent.gridPosition + direction;

        if (!CanPlaceRoom(position, parent))
        {
            return null;
        }

        RoomData room = new RoomData(position, type)
        {
            parent = parent,
            incomingDirection = direction
        };

        parent.children.Add(room);
        AddRoom(room);
        return room;
    }

    private DungeonRoomPurpose GetRandomNormalRoomType()
    {
        DungeonRoomPurpose[] optionalPurposes =
        {
            DungeonRoomPurpose.LivingRoom,
            DungeonRoomPurpose.StorageRoom,
            DungeonRoomPurpose.Farm,
            DungeonRoomPurpose.AnimalFarm,
            DungeonRoomPurpose.GuardPost,
            DungeonRoomPurpose.Workshop
        };

        return optionalPurposes[Random.Range(0, optionalPurposes.Length)];
    }

    private int GetBranchCount()
    {
        return GetWeightedCount(
            oneBranchChance,
            twoBranchChance,
            threeBranchChance);
    }

    private int GetExtraRoomCount()
    {
        return GetWeightedCount(
            oneExtraRoomChance,
            twoExtraRoomChance,
            threeExtraRoomChance);
    }

    private int GetWeightedCount(float oneChance, float twoChance, float threeChance)
    {
        float roll = Random.Range(0f, oneChance + twoChance + threeChance);

        if (roll < oneChance)
        {
            return 1;
        }

        if (roll < oneChance + twoChance)
        {
            return 2;
        }

        return 3;
    }

    private List<Vector2Int> GetValidDirections(RoomData parent)
    {
        List<Vector2Int> validDirections = new List<Vector2Int>();

        foreach (Vector2Int direction in directions)
        {
            if (CanPlaceRoom(parent.gridPosition + direction, parent))
            {
                validDirections.Add(direction);
            }
        }

        return validDirections;
    }

    private bool CanPlaceRoom(Vector2Int position, RoomData intendedParent)
    {
        if (occupiedPositions.ContainsKey(position))
        {
            return false;
        }

        // Prevent accidental map connections to rooms other than the intended parent.
        foreach (Vector2Int direction in directions)
        {
            RoomData adjacentRoom;
            if (occupiedPositions.TryGetValue(position + direction, out adjacentRoom) &&
                adjacentRoom != intendedParent)
            {
                return false;
            }
        }

        return true;
    }

    private void AddRoom(RoomData room)
    {
        rooms.Add(room);
        occupiedPositions.Add(room.gridPosition, room);
    }

    private bool ValidateDungeon(int expectedMainPathRoomCount)
    {
        if (startRoom == null || startRoom.parent != null || startRoom.children.Count != 1)
        {
            return false;
        }

        if (rooms.Count == 0 ||
            rooms[rooms.Count - 1].roomType != DungeonRoomPurpose.BossRoom)
        {
            return false;
        }

        int bossCount = 0;
        HashSet<Vector2Int> positions = new HashSet<Vector2Int>();

        foreach (RoomData room in rooms)
        {
            if (!positions.Add(room.gridPosition))
            {
                return false;
            }

            if (room.roomType == DungeonRoomPurpose.BossRoom)
            {
                bossCount++;
            }

            if (room != startRoom)
            {
                if (room.parent == null || !room.parent.children.Contains(room))
                {
                    return false;
                }

                Vector2Int difference = room.gridPosition - room.parent.gridPosition;
                if (Mathf.Abs(difference.x) + Mathf.Abs(difference.y) != 1)
                {
                    return false;
                }
            }
        }

        if (bossCount != 1 || !AllRoomsReachable())
        {
            return false;
        }

        // Follow the unique START chain to verify the requested main-path length.
        int countedMainPathRooms = 0;
        RoomData current = startRoom;
        while (countedMainPathRooms < expectedMainPathRoomCount)
        {
            if (current.children.Count == 0)
            {
                return false;
            }

            current = current.children[0];
            countedMainPathRooms++;
        }

        return countedMainPathRooms == expectedMainPathRoomCount;
    }

    private bool AllRoomsReachable()
    {
        HashSet<RoomData> visited = new HashSet<RoomData>();
        Queue<RoomData> queue = new Queue<RoomData>();
        queue.Enqueue(startRoom);
        visited.Add(startRoom);

        while (queue.Count > 0)
        {
            RoomData current = queue.Dequeue();

            foreach (RoomData child in current.children)
            {
                if (visited.Add(child))
                {
                    queue.Enqueue(child);
                }
            }
        }

        return visited.Count == rooms.Count;
    }

    private bool SettingsAreValid()
    {
        if (roomContainer == null)
        {
            Debug.LogError("Room Container must be assigned.");
            return false;
        }

        if (minRoomCount < 1 || maxRoomCount < minRoomCount || generationAttempts < 1)
        {
            Debug.LogError("Dungeon room-count or generation-attempt settings are invalid.");
            return false;
        }

        if (!ProbabilityTotalIsValid(oneBranchChance, twoBranchChance, threeBranchChance) ||
            !ProbabilityTotalIsValid(oneExtraRoomChance, twoExtraRoomChance, threeExtraRoomChance))
        {
            Debug.LogError("Every probability group must total 100%.");
            return false;
        }

        return true;
    }

    private bool ProbabilityTotalIsValid(float first, float second, float third)
    {
        return Mathf.Abs(first + second + third - 100f) < 0.01f;
    }

    private void ClearDungeonData()
    {
        rooms.Clear();
        occupiedPositions.Clear();
        startRoom = null;
        currentRoom = null;
    }

    private void BuildContinuousLayout()
    {
        List<DungeonRoomPlacement> placements =
            new List<DungeonRoomPlacement>(rooms.Count);
        Dictionary<RoomData, int> roomIds = new Dictionary<RoomData, int>();

        for (int i = 0; i < rooms.Count; i++)
        {
            roomIds.Add(rooms[i], i);
        }

        for (int i = 0; i < rooms.Count; i++)
        {
            RoomData room = rooms[i];
            placements.Add(new DungeonRoomPlacement
            {
                id = i,
                parentId = room.parent == null ? -1 : roomIds[room.parent],
                structurePosition = room.gridPosition,
                purpose = room.roomType
            });
        }

        continuousLayout.Generate(placements);
    }

    public bool IsContinuousMapCellWalkable(Vector2Int position)
    {
        return continuousLayout.IsWalkable(position);
    }

    public DungeonCellType GetContinuousMapCell(Vector2Int position)
    {
        DungeonCellType cellType;
        return continuousLayout.Cells.TryGetValue(position, out cellType)
            ? cellType
            : DungeonCellType.Empty;
    }

    public IReadOnlyDictionary<Vector2Int, DungeonCellType> GetContinuousMapCells()
    {
        return continuousLayout.Cells;
    }

    public bool TryFindContinuousMapPath(
        Vector2Int start,
        Vector2Int destination,
        out List<Vector2Int> path)
    {
        return continuousLayout.TryFindPath(start, destination, out path);
    }

    private void ClearMapUI()
    {
        if (roomContainer == null)
        {
            return;
        }

        for (int i = roomContainer.childCount - 1; i >= 0; i--)
        {
            Destroy(roomContainer.GetChild(i).gameObject);
        }
    }

    private void BuildContinuousMapUI()
    {
        if (continuousLayout.Cells.Count == 0)
        {
            return;
        }

        int minX = int.MaxValue;
        int maxX = int.MinValue;
        int minY = int.MaxValue;
        int maxY = int.MinValue;

        foreach (KeyValuePair<Vector2Int, DungeonCellType> cell in continuousLayout.Cells)
        {
            minX = Mathf.Min(minX, cell.Key.x);
            maxX = Mathf.Max(maxX, cell.Key.x);
            minY = Mathf.Min(minY, cell.Key.y);
            maxY = Mathf.Max(maxY, cell.Key.y);
        }

        Vector2 mapCenter = new Vector2(
            (minX + maxX) * 0.5f,
            (minY + maxY) * 0.5f);

        foreach (KeyValuePair<Vector2Int, DungeonCellType> cell in continuousLayout.Cells)
        {
            GameObject tile = new GameObject(
                $"{cell.Value}_{cell.Key.x}_{cell.Key.y}",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image));
            tile.transform.SetParent(roomContainer, false);

            RectTransform rect = tile.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = Vector2.one * dungeonCellSize;
            rect.anchoredPosition = new Vector2(
                (cell.Key.x - mapCenter.x) * dungeonCellSize,
                (cell.Key.y - mapCenter.y) * dungeonCellSize);

            Image image = tile.GetComponent<Image>();
            image.color = GetContinuousCellColor(cell.Value);
            image.raycastTarget = false;
        }

        for (int roomId = 0; roomId < rooms.Count; roomId++)
        {
            RectInt bounds = continuousLayout.RoomBounds[roomId];
            Vector2Int center = new Vector2Int(
                bounds.xMin + bounds.width / 2,
                bounds.yMin + bounds.height / 2);
            CreateContinuousRoomLabel(rooms[roomId], center, mapCenter);
        }

        float contentWidth = (maxX - minX + 1) * dungeonCellSize;
        float contentHeight = (maxY - minY + 1) * dungeonCellSize;
        float availableWidth = Mathf.Max(1f, roomContainer.rect.width - mapPadding * 2f);
        float availableHeight = Mathf.Max(1f, roomContainer.rect.height - mapPadding * 2f);
        float fitScale = Mathf.Min(1f, availableWidth / contentWidth,
            availableHeight / contentHeight);
        fitScale = Mathf.Max(minimumMapScale, fitScale);
        roomContainer.localScale = new Vector3(fitScale, fitScale, 1f);
    }

    private Color GetContinuousCellColor(DungeonCellType type)
    {
        switch (type)
        {
            case DungeonCellType.Floor:
                return floorCellColor;
            case DungeonCellType.Corridor:
                return corridorCellColor;
            case DungeonCellType.Wall:
                return wallCellColor;
            default:
                return Color.clear;
        }
    }

    private void CreateContinuousRoomLabel(
        RoomData room,
        Vector2Int center,
        Vector2 mapCenter)
    {
        GameObject labelObject = new GameObject(
            $"RoomLabel_{GetRoomTypeLabel(room.roomType)}",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(TextMeshProUGUI));
        labelObject.transform.SetParent(roomContainer, false);

        RectTransform rect = labelObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(dungeonCellSize * 6f, dungeonCellSize * 2f);
        rect.anchoredPosition = new Vector2(
            (center.x - mapCenter.x) * dungeonCellSize,
            (center.y - mapCenter.y) * dungeonCellSize);

        TextMeshProUGUI text = labelObject.GetComponent<TextMeshProUGUI>();
        text.text = GetRoomTypeLabel(room.roomType);
        text.alignment = TextAlignmentOptions.Center;
        text.fontSize = dungeonCellSize * 0.65f;
        text.color = Color.white;
        text.raycastTarget = false;
    }

    private void BuildMapUI()
    {
        Vector2 mapCenter = GetMapGridCenter();

        // Lines are created first so every room node is rendered above them.
        foreach (RoomData room in rooms)
        {
            if (room.parent != null)
            {
                CreateConnectionLine(room.parent, room, mapCenter);
            }
        }

        foreach (RoomData room in rooms)
        {
            GameObject node = Instantiate(roomNodePrefab, roomContainer);
            room.uiObject = node;

            RectTransform rect = node.GetComponent<RectTransform>();
            if (rect != null)
            {
                rect.anchoredPosition = GridToMapPosition(room.gridPosition, mapCenter);
            }

            SetRoomText(node, room.roomType);
            ConfigureRoomButton(room);
        }

        ApplyMapScale();
        RefreshRoomNavigationUI();
    }

    private void InitializeNavigation()
    {
        foreach (RoomData room in rooms)
        {
            room.visited = false;
            room.revealed = false;
        }

        currentRoom = startRoom;
        currentRoom.visited = true;
    }

    private void ConfigureRoomButton(RoomData room)
    {
        Button button = room.uiObject.GetComponent<Button>();
        if (button == null)
        {
            button = room.uiObject.AddComponent<Button>();
        }

        Image background = room.uiObject.GetComponent<Image>();
        if (background == null)
        {
            background = room.uiObject.GetComponentInChildren<Image>();
        }

        room.button = button;
        room.backgroundImage = background;
        room.typeText = room.uiObject.GetComponentInChildren<TMP_Text>();
        room.baseNodeScale = room.uiObject.transform.localScale;
        button.transition = Selectable.Transition.None;

        if (button.targetGraphic == null && background != null)
        {
            button.targetGraphic = background;
        }

        button.onClick.AddListener(() => TryMoveToRoom(room));
    }

    private void TryMoveToRoom(RoomData destination)
    {
        if (currentRoom == null || destination == currentRoom)
        {
            return;
        }

        if (!AreDirectlyConnected(currentRoom, destination))
        {
            Debug.LogWarning("That room is not directly connected to the current room.");
            return;
        }

        currentRoom = destination;
        currentRoom.visited = true;
        RefreshRoomNavigationUI();
        EnterCurrentRoomGameplay();
    }

    private bool AreDirectlyConnected(RoomData first, RoomData second)
    {
        return first.parent == second ||
               second.parent == first ||
               first.children.Contains(second) ||
               second.children.Contains(first);
    }

    private void RefreshRoomNavigationUI()
    {
        Dictionary<RoomData, int> roomDistances = GetRoomDistancesFromCurrent();

        foreach (RoomData room in rooms)
        {
            bool isCurrent = room == currentRoom;
            bool isAvailable = !isCurrent && AreDirectlyConnected(currentRoom, room);
            int distance;
            bool isInsideRevealRange = revealDistance > 0 &&
                                       roomDistances.TryGetValue(room, out distance) &&
                                       distance > 0 &&
                                       distance <= revealDistance;

            if (isInsideRevealRange)
            {
                room.revealed = true;
            }

            bool isRevealed = room.revealed;

            if (room.button != null)
            {
                room.button.interactable = isAvailable;
            }

            if (room.uiObject != null)
            {
                room.uiObject.transform.localScale = room.baseNodeScale;
            }

            UpdateRoomTypeVisibility(room, isCurrent, isRevealed);

            if (room.backgroundImage == null)
            {
                continue;
            }

            if (isCurrent)
            {
                room.backgroundImage.color = currentRoomColor;
            }
            else if (room.visited)
            {
                room.backgroundImage.color = visitedRoomColor;
            }
            else if (isRevealed)
            {
                room.backgroundImage.color = revealedRoomColor;
            }
            else if (isAvailable)
            {
                room.backgroundImage.color = availableRoomColor;
            }
            else
            {
                room.backgroundImage.color = lockedRoomColor;
            }
        }
    }

    private Dictionary<RoomData, int> GetRoomDistancesFromCurrent()
    {
        Dictionary<RoomData, int> distances = new Dictionary<RoomData, int>();

        if (currentRoom == null)
        {
            return distances;
        }

        Queue<RoomData> queue = new Queue<RoomData>();
        distances[currentRoom] = 0;
        queue.Enqueue(currentRoom);

        while (queue.Count > 0)
        {
            RoomData room = queue.Dequeue();
            int nextDistance = distances[room] + 1;

            if (room.parent != null && !distances.ContainsKey(room.parent))
            {
                distances[room.parent] = nextDistance;
                queue.Enqueue(room.parent);
            }

            foreach (RoomData child in room.children)
            {
                if (!distances.ContainsKey(child))
                {
                    distances[child] = nextDistance;
                    queue.Enqueue(child);
                }
            }
        }

        return distances;
    }

    private void UpdateRoomTypeVisibility(
        RoomData room,
        bool isCurrent,
        bool isRevealed)
    {
        if (room.typeText == null)
        {
            return;
        }

        bool showRoomType = isCurrent || room.visited || isRevealed;
        room.typeText.text = showRoomType
            ? GetRoomTypeLabel(room.roomType)
            : hiddenRoomText;
    }

    public void SetRevealDistance(int distance)
    {
        revealDistance = Mathf.Clamp(distance, 0, 2);
        RefreshRoomNavigationUI();
    }

    public int GetRevealDistance()
    {
        return revealDistance;
    }

    public void RevealRoomsWithinDistance(int distance)
    {
        int safeDistance = Mathf.Max(0, distance);
        Dictionary<RoomData, int> roomDistances = GetRoomDistancesFromCurrent();

        foreach (RoomData room in rooms)
        {
            int roomDistance;
            if (roomDistances.TryGetValue(room, out roomDistance) &&
                roomDistance > 0 &&
                roomDistance <= safeDistance)
            {
                room.revealed = true;
            }
        }

        RefreshRoomNavigationUI();
    }

    private void AnimateAvailableRooms()
    {
        if (currentRoom == null)
        {
            return;
        }

        float pulse = 1f + Mathf.Sin(Time.unscaledTime * pulseSpeed) * pulseAmount;

        foreach (RoomData room in rooms)
        {
            if (room.uiObject == null)
            {
                continue;
            }

            bool isAvailable = room != currentRoom &&
                               AreDirectlyConnected(currentRoom, room);

            room.uiObject.transform.localScale = isAvailable
                ? room.baseNodeScale * pulse
                : room.baseNodeScale;
        }
    }

    private void EnterCurrentRoomGameplay()
    {
        switch (currentRoom.roomType)
        {
            case DungeonRoomPurpose.Gate:
                Debug.Log("Returned to the dungeon GATE.");
                break;
            case DungeonRoomPurpose.LivingRoom:
                Debug.Log("Entered LIVING ROOM.");
                break;
            case DungeonRoomPurpose.StorageRoom:
                Debug.Log("Entered STORAGE ROOM.");
                break;
            case DungeonRoomPurpose.Farm:
                Debug.Log("Entered FARM.");
                break;
            case DungeonRoomPurpose.AnimalFarm:
                Debug.Log("Entered ANIMAL FARM.");
                break;
            case DungeonRoomPurpose.GuardPost:
                Debug.Log("Entered GUARD POST.");
                break;
            case DungeonRoomPurpose.Workshop:
                Debug.Log("Entered WORKSHOP.");
                break;
            case DungeonRoomPurpose.BossRoom:
                Debug.Log("Entered BOSS ROOM.");
                break;
        }
    }

    private Vector2 GetMapGridCenter()
    {
        int minX = rooms[0].gridPosition.x;
        int maxX = minX;
        int minY = rooms[0].gridPosition.y;
        int maxY = minY;

        foreach (RoomData room in rooms)
        {
            minX = Mathf.Min(minX, room.gridPosition.x);
            maxX = Mathf.Max(maxX, room.gridPosition.x);
            minY = Mathf.Min(minY, room.gridPosition.y);
            maxY = Mathf.Max(maxY, room.gridPosition.y);
        }

        return new Vector2(
            (minX + maxX) * 0.5f,
            (minY + maxY) * 0.5f);
    }

    private Vector2 GridToMapPosition(Vector2Int gridPosition, Vector2 mapCenter)
    {
        return new Vector2(
            (gridPosition.x - mapCenter.x) * roomSpacing,
            (gridPosition.y - mapCenter.y) * roomSpacing);
    }

    private void CreateConnectionLine(
        RoomData parent,
        RoomData child,
        Vector2 mapCenter)
    {
        Vector2 parentPosition = GridToMapPosition(parent.gridPosition, mapCenter);
        Vector2 childPosition = GridToMapPosition(child.gridPosition, mapCenter);
        Vector2 difference = childPosition - parentPosition;

        GameObject lineObject = new GameObject(
            $"Connection_{parent.gridPosition.x}_{parent.gridPosition.y}_to_" +
            $"{child.gridPosition.x}_{child.gridPosition.y}",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image));

        lineObject.transform.SetParent(roomContainer, false);

        RectTransform lineRect = lineObject.GetComponent<RectTransform>();
        lineRect.anchorMin = new Vector2(0.5f, 0.5f);
        lineRect.anchorMax = new Vector2(0.5f, 0.5f);
        lineRect.pivot = new Vector2(0.5f, 0.5f);
        lineRect.anchoredPosition = (parentPosition + childPosition) * 0.5f;

        if (Mathf.Abs(difference.x) > 0f)
        {
            lineRect.sizeDelta = new Vector2(Mathf.Abs(difference.x), connectionThickness);
        }
        else
        {
            lineRect.sizeDelta = new Vector2(connectionThickness, Mathf.Abs(difference.y));
        }

        Image lineImage = lineObject.GetComponent<Image>();
        lineImage.color = connectionColor;
        lineImage.raycastTarget = false;
    }

    private void ApplyMapScale()
    {
        RectTransform prefabRect = roomNodePrefab.GetComponent<RectTransform>();
        float nodeWidth = prefabRect != null ? prefabRect.rect.width : 160f;
        float nodeHeight = prefabRect != null ? prefabRect.rect.height : 60f;

        float minX = float.MaxValue;
        float maxX = float.MinValue;
        float minY = float.MaxValue;
        float maxY = float.MinValue;

        foreach (RoomData room in rooms)
        {
            Vector2 position = room.uiObject.GetComponent<RectTransform>().anchoredPosition;
            minX = Mathf.Min(minX, position.x - nodeWidth * 0.5f);
            maxX = Mathf.Max(maxX, position.x + nodeWidth * 0.5f);
            minY = Mathf.Min(minY, position.y - nodeHeight * 0.5f);
            maxY = Mathf.Max(maxY, position.y + nodeHeight * 0.5f);
        }

        float contentWidth = Mathf.Max(1f, maxX - minX);
        float contentHeight = Mathf.Max(1f, maxY - minY);
        float availableWidth = Mathf.Max(1f, roomContainer.rect.width - mapPadding * 2f);
        float availableHeight = Mathf.Max(1f, roomContainer.rect.height - mapPadding * 2f);

        float fitScale = Mathf.Min(
            1f,
            availableWidth / contentWidth,
            availableHeight / contentHeight);

        fitScale = Mathf.Max(minimumMapScale, fitScale);
        roomContainer.localScale = new Vector3(fitScale, fitScale, 1f);
    }

    private void SetRoomText(GameObject node, DungeonRoomPurpose type)
    {
        TMP_Text text = node.GetComponentInChildren<TMP_Text>();
        if (text == null)
        {
            return;
        }

        text.text = GetRoomTypeLabel(type);
    }

    private string GetRoomTypeLabel(DungeonRoomPurpose type)
    {

        switch (type)
        {
            case DungeonRoomPurpose.Gate:
                return "GATE";
            case DungeonRoomPurpose.LivingRoom:
                return "LIVING";
            case DungeonRoomPurpose.StorageRoom:
                return "STORAGE";
            case DungeonRoomPurpose.Farm:
                return "FARM";
            case DungeonRoomPurpose.AnimalFarm:
                return "ANIMAL FARM";
            case DungeonRoomPurpose.GuardPost:
                return "GUARD POST";
            case DungeonRoomPurpose.Workshop:
                return "WORKSHOP";
            case DungeonRoomPurpose.BossRoom:
                return "BOSS";
            default:
                return hiddenRoomText;
        }
    }

    private void Shuffle<T>(List<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int randomIndex = Random.Range(0, i + 1);
            T value = list[i];
            list[i] = list[randomIndex];
            list[randomIndex] = value;
        }
    }

}
