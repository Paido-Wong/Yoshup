using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

public enum TerrainHeight
{
    Low,
    Medium,
    High,
    Cliff
}

public enum TileHighlight
{
    None,
    Movable,
    Attackable,
    Selected
}

public sealed class Dungeon_1_Boss_Map_Tile : MonoBehaviour
{
    private SpriteRenderer spriteRenderer;
    private Color baseColor;

    public Vector2Int Coordinates { get; private set; }
    public TerrainHeight Height { get; private set; }

    public void Initialize(Vector2Int coordinates, TerrainHeight height)
    {
        Coordinates = coordinates;
        Height = height;
        spriteRenderer = GetComponent<SpriteRenderer>();
        baseColor = spriteRenderer != null ? spriteRenderer.color : Color.white;
    }

    public void SetHighlight(TileHighlight highlight)
    {
        if (spriteRenderer == null)
        {
            return;
        }

        switch (highlight)
        {
            case TileHighlight.Movable:
                spriteRenderer.color = Color.Lerp(baseColor, Color.cyan, 0.45f);
                break;
            case TileHighlight.Attackable:
                spriteRenderer.color = Color.Lerp(baseColor, Color.red, 0.55f);
                break;
            case TileHighlight.Selected:
                spriteRenderer.color = Color.Lerp(baseColor, Color.yellow, 0.55f);
                break;
            default:
                spriteRenderer.color = baseColor;
                break;
        }
    }
}

public sealed class Dungeon_1_Boss_Cliff_Hazard : MonoBehaviour
{
    private void OnTriggerEnter2D(Collider2D other)
    {
        Dungeon_1_Boss_Combatant combatant =
            other.GetComponentInParent<Dungeon_1_Boss_Combatant>();
        combatant?.DefeatFromCliff();
    }
}

public sealed class Dungeon_1_Boss_Visual_Occluder : MonoBehaviour
{
    private const float OccludedAlpha = 0.32f;
    private const float FadeSpeedPerSecond = 4f;

    private readonly HashSet<Vector2Int> coveredCoordinates =
        new HashSet<Vector2Int>();
    private SpriteRenderer spriteRenderer;
    private float originalAlpha = 1f;
    private bool shouldFade;

    public void Initialize(
        SpriteRenderer targetRenderer,
        IEnumerable<Vector2Int> coordinatesCoveredByVisual)
    {
        spriteRenderer = targetRenderer;
        coveredCoordinates.Clear();
        foreach (Vector2Int coordinates in coordinatesCoveredByVisual)
        {
            coveredCoordinates.Add(coordinates);
        }

        if (spriteRenderer != null)
        {
            originalAlpha = spriteRenderer.color.a;
        }
    }

    public bool Covers(Vector2Int coordinates)
    {
        return coveredCoordinates.Contains(coordinates);
    }

    public void SetOccludingCharacter(bool value)
    {
        shouldFade = value;
    }

    private void Update()
    {
        if (spriteRenderer == null)
        {
            return;
        }

        Color color = spriteRenderer.color;
        float targetAlpha = shouldFade ? OccludedAlpha : originalAlpha;
        color.a = Mathf.MoveTowards(
            color.a,
            targetAlpha,
            FadeSpeedPerSecond * Time.deltaTime);
        spriteRenderer.color = color;
    }
}

public sealed class Dungeon_1_Boss_Map : MonoBehaviour
{
    public const int MinimumX = -5;
    public const int MaximumX = 12;
    public const int Width = MaximumX - MinimumX + 1;
    public const int Height = 9;
    public const float EvasionModifierPerHeightLevelPercent = 10f;
    public const int RangedAttackRangePerHeightLevel = 1;
    public const int TorchMaximumLightLevel = 7;
    public const int TorchLightRadiusBlocks = 7;
    public const float StealthPenaltyPerLightLevelPercent = 5f;
    public static readonly Vector2Int BossSpawnCoordinate = new Vector2Int(4, 7);
    public static readonly Vector2Int[] BossGuardSpawnCoordinates =
    {
        new Vector2Int(2, 6),
        new Vector2Int(6, 6)
    };
    public static readonly Vector2Int[] PlayerSpawnCoordinates =
    {
        new Vector2Int(-4, 0),
        new Vector2Int(-3, 0),
        new Vector2Int(-2, 0),
        new Vector2Int(-1, 0)
    };

    [Header("Grid")]
    [SerializeField, Min(0.1f)] private float blockSize = 1f;
    [SerializeField, Range(0f, 0.2f)] private float blockGap = 0.04f;

    [Header("Cave Lighting")]
    [SerializeField, Range(0f, 1f)] private float ambientIntensity = 0.18f;
    [SerializeField, Min(0f)] private float throneLightIntensity = 1.2f;
    [SerializeField, Min(0f)] private float torchLightIntensity = 0.8f;

    private readonly Dictionary<Vector2Int, Dungeon_1_Boss_Map_Tile> tiles =
        new Dictionary<Vector2Int, Dungeon_1_Boss_Map_Tile>();
    private readonly HashSet<Vector2Int> blockedCoordinates =
        new HashSet<Vector2Int>();
    private readonly HashSet<Vector2Int> mudSwampCoordinates =
        new HashSet<Vector2Int>();
    private readonly List<Dungeon_1_Boss_Torch> torches =
        new List<Dungeon_1_Boss_Torch>();
    private readonly List<Dungeon_1_Boss_Visual_Occluder> visualOccluders =
        new List<Dungeon_1_Boss_Visual_Occluder>();
    private Sprite blockSprite;
    private Material litSpriteMaterial;
    private float nextOcclusionScanTime;

    private static readonly Vector2Int[] TorchCoordinates =
    {
        new Vector2Int(3, 4),
        new Vector2Int(8, 4)
    };

    private static readonly Vector2Int[] ColumnCoordinates =
    {
        new Vector2Int(3, 4),
        new Vector2Int(8, 4)
    };

    private static readonly HashSet<Vector2Int> WallCoordinates =
        new HashSet<Vector2Int>
        {
            new Vector2Int(0, 3),
            new Vector2Int(1, 3),
            new Vector2Int(1, 2),
            new Vector2Int(2, 2),
            new Vector2Int(3, 2)
        };

    private static readonly HashSet<Vector2Int> StairCoordinates =
        new HashSet<Vector2Int>
        {
            new Vector2Int(1, 6),
            new Vector2Int(5, 1),
            new Vector2Int(6, 1),
            new Vector2Int(7, 1)
        };

    private static readonly bool[,] PlayableLayout =
    {
        { true,  true, true, true, true, true, true, true, true, true, true, true, true  },
        { false, true, true, true, true, true, true, true, true, true, true, true, true  },
        { false, true, true, true, true, true, true, true, true, true, true, true, false },
        { true,  true, true, true, true, true, true, true, true, true, true, true, false },
        { false, true, true, true, true, true, true, true, true, true, true, false, false },
        { true,  true, true, true, true, true, true, true, true, true, false, false, false },
        { true,  true, true, true, true, true, true, true, true, true, false, false, false },
        { false, true, true, true, true, true, true, true, true, false, false, false, false },
        { false, true, true, true, true, true, true, true, true, false, false, false, false }
    };

    private static readonly TerrainHeight[,] HeightLayout =
    {
        { TerrainHeight.Low, TerrainHeight.Low, TerrainHeight.Low, TerrainHeight.Low, TerrainHeight.Low, TerrainHeight.Low, TerrainHeight.Low, TerrainHeight.Low, TerrainHeight.Low, TerrainHeight.Low, TerrainHeight.Cliff, TerrainHeight.Cliff, TerrainHeight.Cliff },
        { TerrainHeight.Low, TerrainHeight.Low, TerrainHeight.Low, TerrainHeight.Low, TerrainHeight.Low, TerrainHeight.Low, TerrainHeight.Low, TerrainHeight.Low, TerrainHeight.Low, TerrainHeight.Low, TerrainHeight.Cliff, TerrainHeight.Cliff, TerrainHeight.Cliff },
        { TerrainHeight.Low, TerrainHeight.Low, TerrainHeight.Low, TerrainHeight.Low, TerrainHeight.Medium, TerrainHeight.Medium, TerrainHeight.Medium, TerrainHeight.Medium, TerrainHeight.Medium, TerrainHeight.Low, TerrainHeight.Low, TerrainHeight.Low, TerrainHeight.Low },
        { TerrainHeight.Low, TerrainHeight.Low, TerrainHeight.Medium, TerrainHeight.Medium, TerrainHeight.Medium, TerrainHeight.Medium, TerrainHeight.Medium, TerrainHeight.Medium, TerrainHeight.Medium, TerrainHeight.Medium, TerrainHeight.Low, TerrainHeight.Low, TerrainHeight.Low },
        { TerrainHeight.Low, TerrainHeight.Medium, TerrainHeight.Medium, TerrainHeight.Medium, TerrainHeight.Medium, TerrainHeight.Medium, TerrainHeight.Medium, TerrainHeight.Medium, TerrainHeight.Medium, TerrainHeight.Medium, TerrainHeight.Medium, TerrainHeight.Low, TerrainHeight.Low },
        { TerrainHeight.Medium, TerrainHeight.Medium, TerrainHeight.Medium, TerrainHeight.Medium, TerrainHeight.High, TerrainHeight.High, TerrainHeight.High, TerrainHeight.High, TerrainHeight.Medium, TerrainHeight.Medium, TerrainHeight.Low, TerrainHeight.Low, TerrainHeight.Low },
        { TerrainHeight.Medium, TerrainHeight.Medium, TerrainHeight.Medium, TerrainHeight.High, TerrainHeight.High, TerrainHeight.High, TerrainHeight.High, TerrainHeight.High, TerrainHeight.High, TerrainHeight.Medium, TerrainHeight.Low, TerrainHeight.Low, TerrainHeight.Low },
        { TerrainHeight.Medium, TerrainHeight.High, TerrainHeight.High, TerrainHeight.High, TerrainHeight.High, TerrainHeight.High, TerrainHeight.High, TerrainHeight.High, TerrainHeight.High, TerrainHeight.Medium, TerrainHeight.Low, TerrainHeight.Low, TerrainHeight.Low },
        { TerrainHeight.Medium, TerrainHeight.High, TerrainHeight.High, TerrainHeight.High, TerrainHeight.High, TerrainHeight.High, TerrainHeight.High, TerrainHeight.High, TerrainHeight.High, TerrainHeight.Medium, TerrainHeight.Low, TerrainHeight.Low, TerrainHeight.Low }
    };

    private void Awake()
    {
        BuildMap();
    }

    private void LateUpdate()
    {
        if (Time.unscaledTime < nextOcclusionScanTime)
        {
            return;
        }

        nextOcclusionScanTime = Time.unscaledTime + 0.1f;
        Dungeon_1_Boss_Combatant[] combatants =
            FindObjectsByType<Dungeon_1_Boss_Combatant>(
                FindObjectsInactive.Exclude,
                FindObjectsSortMode.None);

        foreach (Dungeon_1_Boss_Visual_Occluder occluder in visualOccluders)
        {
            bool coversCharacter = false;
            foreach (Dungeon_1_Boss_Combatant combatant in combatants)
            {
                if (!combatant.Character.IsDefeated &&
                    occluder.Covers(combatant.GridCoordinates))
                {
                    coversCharacter = true;
                    break;
                }
            }

            occluder.SetOccludingCharacter(coversCharacter);
        }
    }

    public Dungeon_1_Boss_Map_Tile GetTile(Vector2Int coordinates)
    {
        tiles.TryGetValue(coordinates, out Dungeon_1_Boss_Map_Tile tile);
        return tile;
    }

    public Vector3 GetWorldPosition(Vector2Int coordinates)
    {
        return transform.TransformPoint(
            GridToLocalPosition(coordinates.x, coordinates.y));
    }

    public bool IsWalkable(
        Vector2Int coordinates,
        ISet<Vector2Int> occupiedCoordinates = null)
    {
        return GetTile(coordinates) != null &&
               !IsCliff(coordinates) &&
               !blockedCoordinates.Contains(coordinates) &&
               (occupiedCoordinates == null ||
                !occupiedCoordinates.Contains(coordinates));
    }

    public bool IsMudSwamp(Vector2Int coordinates)
    {
        return mudSwampCoordinates.Contains(coordinates);
    }

    public int GetMovementCostForTile(Vector2Int coordinates)
    {
        return IsMudSwamp(coordinates) ? 2 : 1;
    }

    public int GetPathMovementCost(IReadOnlyList<Vector2Int> path)
    {
        int total = 0;
        if (path == null)
        {
            return total;
        }

        foreach (Vector2Int coordinates in path)
        {
            total += GetMovementCostForTile(coordinates);
        }

        return total;
    }

    public int CreatePermanentMudSwamp(
        Vector2Int center,
        int width,
        int height)
    {
        int safeWidth = Mathf.Max(1, width);
        int safeHeight = Mathf.Max(1, height);
        int minimumX = center.x - safeWidth / 2;
        int minimumY = center.y - safeHeight / 2;
        int createdCount = 0;

        for (int y = 0; y < safeHeight; y++)
        {
            for (int x = 0; x < safeWidth; x++)
            {
                Vector2Int coordinates = new Vector2Int(
                    minimumX + x,
                    minimumY + y);
                Dungeon_1_Boss_Map_Tile tile = GetTile(coordinates);
                if (tile == null ||
                    tile.Height == TerrainHeight.Cliff ||
                    blockedCoordinates.Contains(coordinates) ||
                    StairCoordinates.Contains(coordinates) ||
                    !mudSwampCoordinates.Add(coordinates))
                {
                    continue;
                }

                CreateMudSwampVisual(coordinates);
                createdCount++;
            }
        }

        return createdCount;
    }

    private void CreateMudSwampVisual(Vector2Int coordinates)
    {
        GameObject swamp = new GameObject($"MudSwamp_{coordinates.x}_{coordinates.y}");
        swamp.transform.SetParent(transform, false);
        swamp.transform.localPosition = GridToLocalPosition(
            coordinates.x,
            coordinates.y) + Vector3.back * 0.03f;
        swamp.transform.localScale = Vector3.one *
            blockSize * (1f - blockGap * 1.5f);

        SpriteRenderer renderer = swamp.AddComponent<SpriteRenderer>();
        renderer.sprite = blockSprite;
        renderer.sharedMaterial = litSpriteMaterial;
        renderer.sortingOrder = 3;
        renderer.color = new Color(0.29f, 0.24f, 0.12f, 0.82f);
    }

    public List<Vector2Int> FindPath(
        Vector2Int start,
        Vector2Int destination,
        ISet<Vector2Int> occupiedCoordinates)
    {
        List<Vector2Int> emptyPath = new List<Vector2Int>();
        if (GetTile(start) == null ||
            !IsWalkable(destination, occupiedCoordinates))
        {
            return emptyPath;
        }

        List<Vector2Int> frontier = new List<Vector2Int>();
        Dictionary<Vector2Int, Vector2Int> parents =
            new Dictionary<Vector2Int, Vector2Int>();
        Dictionary<Vector2Int, int> costs = new Dictionary<Vector2Int, int>();
        Dictionary<Vector2Int, int> cliffRisks =
            new Dictionary<Vector2Int, int>();
        frontier.Add(start);
        parents[start] = start;
        costs[start] = 0;
        cliffRisks[start] = GetCliffProximityPenalty(start);

        while (frontier.Count > 0)
        {
            int bestIndex = 0;
            for (int index = 1; index < frontier.Count; index++)
            {
                if (costs[frontier[index]] < costs[frontier[bestIndex]] ||
                    (costs[frontier[index]] == costs[frontier[bestIndex]] &&
                     cliffRisks[frontier[index]] <
                     cliffRisks[frontier[bestIndex]]))
                {
                    bestIndex = index;
                }
            }
            Vector2Int current = frontier[bestIndex];
            frontier.RemoveAt(bestIndex);
            if (current == destination)
            {
                break;
            }

            foreach (Vector2Int neighbor in GetCardinalNeighbors(current))
            {
                if (!IsWalkable(neighbor, occupiedCoordinates) ||
                    !CanTraverseTerrain(current, neighbor))
                {
                    continue;
                }

                int newCost = costs[current] + GetMovementCostForTile(neighbor);
                int newCliffRisk = cliffRisks[current] +
                    GetCliffProximityPenalty(neighbor);
                if (costs.TryGetValue(neighbor, out int previousCost) &&
                    (previousCost < newCost ||
                     (previousCost == newCost &&
                      cliffRisks[neighbor] <= newCliffRisk)))
                {
                    continue;
                }

                parents[neighbor] = current;
                costs[neighbor] = newCost;
                cliffRisks[neighbor] = newCliffRisk;
                if (!frontier.Contains(neighbor))
                {
                    frontier.Add(neighbor);
                }
            }
        }

        if (!parents.ContainsKey(destination))
        {
            return emptyPath;
        }

        List<Vector2Int> path = new List<Vector2Int>();
        Vector2Int step = destination;
        while (step != start)
        {
            path.Add(step);
            step = parents[step];
        }

        path.Reverse();
        return path;
    }

    public List<Vector2Int> GetReachableCoordinates(
        Vector2Int start,
        int movementRange,
        ISet<Vector2Int> occupiedCoordinates)
    {
        List<Vector2Int> reachable = new List<Vector2Int>();
        Queue<Vector2Int> frontier = new Queue<Vector2Int>();
        Dictionary<Vector2Int, int> distances = new Dictionary<Vector2Int, int>();
        frontier.Enqueue(start);
        distances[start] = 0;

        while (frontier.Count > 0)
        {
            Vector2Int current = frontier.Dequeue();
            foreach (Vector2Int neighbor in GetCardinalNeighbors(current))
            {
                if (!IsWalkable(neighbor, occupiedCoordinates) ||
                    !CanTraverseTerrain(current, neighbor))
                {
                    continue;
                }

                int nextDistance = distances[current] +
                    GetMovementCostForTile(neighbor);
                if (nextDistance > movementRange ||
                    (distances.TryGetValue(neighbor, out int knownDistance) &&
                     knownDistance <= nextDistance))
                {
                    continue;
                }

                distances[neighbor] = nextDistance;
                if (!reachable.Contains(neighbor))
                {
                    reachable.Add(neighbor);
                }
                frontier.Enqueue(neighbor);
            }
        }

        return reachable;
    }

    public bool HasLineOfSight(
        Vector2Int start,
        Vector2Int target,
        ISet<Vector2Int> occupiedCoordinates)
    {
        int x = start.x;
        int y = start.y;
        int deltaX = Mathf.Abs(target.x - start.x);
        int deltaY = Mathf.Abs(target.y - start.y);
        int stepX = start.x < target.x ? 1 : -1;
        int stepY = start.y < target.y ? 1 : -1;
        int error = deltaX - deltaY;

        while (x != target.x || y != target.y)
        {
            int doubledError = error * 2;
            bool moveX = doubledError > -deltaY;
            bool moveY = doubledError < deltaX;

            if (moveX && moveY)
            {
                Vector2Int horizontalCorner = new Vector2Int(x + stepX, y);
                Vector2Int verticalCorner = new Vector2Int(x, y + stepY);
                if (IsVisionBlocker(horizontalCorner, occupiedCoordinates) ||
                    IsVisionBlocker(verticalCorner, occupiedCoordinates))
                {
                    return false;
                }
            }

            if (moveX)
            {
                error -= deltaY;
                x += stepX;
            }
            if (moveY)
            {
                error += deltaX;
                y += stepY;
            }

            Vector2Int current = new Vector2Int(x, y);
            if (current == target)
            {
                return true;
            }

            if (IsVisionBlocker(current, occupiedCoordinates))
            {
                return false;
            }
        }

        return true;
    }

    public int GetDistanceToNearestCliff(Vector2Int coordinates)
    {
        int nearestDistance = int.MaxValue;
        foreach (KeyValuePair<Vector2Int, Dungeon_1_Boss_Map_Tile> pair in tiles)
        {
            if (pair.Value.Height != TerrainHeight.Cliff)
            {
                continue;
            }

            int distance = Mathf.Abs(pair.Key.x - coordinates.x) +
                           Mathf.Abs(pair.Key.y - coordinates.y);
            nearestDistance = Mathf.Min(nearestDistance, distance);
        }

        return nearestDistance;
    }

    private int GetCliffProximityPenalty(Vector2Int coordinates)
    {
        int distance = GetDistanceToNearestCliff(coordinates);
        return distance == int.MaxValue ? 0 : Mathf.Max(0, 2 - distance);
    }

    public bool IsSoundAudible(
        Vector2Int origin,
        Vector2Int listener,
        int maximumTravelBlocks)
    {
        if (maximumTravelBlocks < 0 ||
            GetTile(origin) == null ||
            GetTile(listener) == null)
        {
            return false;
        }

        List<Vector2Int> frontier = new List<Vector2Int> { origin };
        Dictionary<Vector2Int, int> travelCosts =
            new Dictionary<Vector2Int, int> { [origin] = 0 };

        while (frontier.Count > 0)
        {
            int cheapestIndex = 0;
            for (int i = 1; i < frontier.Count; i++)
            {
                if (travelCosts[frontier[i]] <
                    travelCosts[frontier[cheapestIndex]])
                {
                    cheapestIndex = i;
                }
            }

            Vector2Int current = frontier[cheapestIndex];
            frontier.RemoveAt(cheapestIndex);
            int currentCost = travelCosts[current];
            if (current == listener)
            {
                return true;
            }

            foreach (Vector2Int neighbor in GetCardinalNeighbors(current))
            {
                if (GetTile(neighbor) == null)
                {
                    continue;
                }

                int nextCost = currentCost + 1;
                if (WallCoordinates.Contains(neighbor))
                {
                    nextCost += 1;
                }

                if (nextCost > maximumTravelBlocks ||
                    (travelCosts.TryGetValue(neighbor, out int knownCost) &&
                     knownCost <= nextCost))
                {
                    continue;
                }

                travelCosts[neighbor] = nextCost;
                if (!frontier.Contains(neighbor))
                {
                    frontier.Add(neighbor);
                }
            }
        }

        return false;
    }

    public bool IsWall(Vector2Int coordinates)
    {
        return WallCoordinates.Contains(coordinates);
    }

    public bool IsStair(Vector2Int coordinates)
    {
        return StairCoordinates.Contains(coordinates);
    }

    private bool CanTraverseTerrain(Vector2Int from, Vector2Int to)
    {
        Dungeon_1_Boss_Map_Tile fromTile = GetTile(from);
        Dungeon_1_Boss_Map_Tile toTile = GetTile(to);
        if (fromTile == null || toTile == null)
        {
            return false;
        }

        return fromTile.Height == toTile.Height ||
               IsStair(from) ||
               IsStair(to);
    }

    private bool IsVisionBlocker(
        Vector2Int coordinates,
        ISet<Vector2Int> occupiedCoordinates)
    {
        return blockedCoordinates.Contains(coordinates) ||
               (occupiedCoordinates != null &&
                occupiedCoordinates.Contains(coordinates));
    }

    public void ClearHighlights()
    {
        foreach (Dungeon_1_Boss_Map_Tile tile in tiles.Values)
        {
            tile?.SetHighlight(TileHighlight.None);
        }
    }

    public bool IsCliff(Vector2Int coordinates)
    {
        Dungeon_1_Boss_Map_Tile tile = GetTile(coordinates);
        return tile != null && tile.Height == TerrainHeight.Cliff;
    }

    public int GetHeightDifference(Vector2Int attacker, Vector2Int target)
    {
        Dungeon_1_Boss_Map_Tile attackerTile = GetTile(attacker);
        Dungeon_1_Boss_Map_Tile targetTile = GetTile(target);

        if (attackerTile == null || targetTile == null ||
            attackerTile.Height == TerrainHeight.Cliff ||
            targetTile.Height == TerrainHeight.Cliff)
        {
            return 0;
        }

        return (int)attackerTile.Height - (int)targetTile.Height;
    }

    public int GetModifiedRangedAttackRange(
        int baseAttackRange,
        Vector2Int attacker,
        Vector2Int target)
    {
        int heightDifference = GetHeightDifference(attacker, target);
        return Mathf.Max(
            1,
            baseAttackRange + heightDifference * RangedAttackRangePerHeightLevel);
    }

    public float GetTargetEvasionModifierPercent(
        Vector2Int attacker,
        Vector2Int target)
    {
        return -GetHeightDifference(attacker, target) *
               EvasionModifierPerHeightLevelPercent;
    }

    public int GetTorchLightLevel(Vector2Int coordinates)
    {
        if (GetTile(coordinates) == null)
        {
            return 0;
        }

        int strongestLightLevel = 0;
        foreach (Dungeon_1_Boss_Torch torch in torches)
        {
            int lightLevel = torch.GetLightLevelAt(coordinates);
            strongestLightLevel = Mathf.Max(strongestLightLevel, lightLevel);
        }

        return strongestLightLevel;
    }

    public float GetStealthAfterLightingPercent(
        float stealthBeforeLightingPercent,
        Vector2Int coordinates)
    {
        float lightPenalty = GetTorchLightLevel(coordinates) *
                             StealthPenaltyPerLightLevelPercent;
        return Mathf.Max(0f, stealthBeforeLightingPercent - lightPenalty);
    }

    public bool IsImmediatelySpottedByLighting(
        float stealthBeforeLightingPercent,
        Vector2Int coordinates)
    {
        return GetStealthAfterLightingPercent(
            stealthBeforeLightingPercent,
            coordinates) <= 0f;
    }

    public void AdvanceTorchRound()
    {
        foreach (Dungeon_1_Boss_Torch torch in torches)
        {
            torch.AdvanceRound();
        }
    }

    private void BuildMap()
    {
        CreateRuntimeVisualResources();

        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x <= MaximumX; x++)
            {
                if (PlayableLayout[y, x])
                {
                    CreateBlock(x, y, HeightLayout[y, x]);
                }
            }
        }

        for (int x = MinimumX; x < 0; x++)
        {
            CreateBlock(x, 0, TerrainHeight.Low);
        }

        CreateWallsAndStairs();
        CreateColumns();
        CreateThrone();
        CreateSpawnPoints();
        CreateLighting();
    }

    private void CreateRuntimeVisualResources()
    {
        Texture2D texture = new Texture2D(1, 1)
        {
            name = "Dungeon 1 Boss Map Block Texture",
            filterMode = FilterMode.Point,
            hideFlags = HideFlags.DontSave
        };
        texture.SetPixel(0, 0, Color.white);
        texture.Apply();
        blockSprite = Sprite.Create(texture, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), 1f);
        blockSprite.name = "Dungeon 1 Boss Map Block Sprite";
        blockSprite.hideFlags = HideFlags.DontSave;

        Shader litShader = Shader.Find("Universal Render Pipeline/2D/Sprite-Lit-Default");
        if (litShader != null)
        {
            litSpriteMaterial = new Material(litShader)
            {
                name = "Dungeon 1 Boss Map Lit Material",
                hideFlags = HideFlags.DontSave
            };
        }
    }

    private void CreateBlock(int x, int y, TerrainHeight terrainHeight)
    {
        GameObject block = new GameObject($"Block_{x}_{y}_{terrainHeight}");
        block.transform.SetParent(transform, false);
        block.transform.localPosition = GridToLocalPosition(x, y);
        block.transform.localScale = Vector3.one * (blockSize - blockGap);

        SpriteRenderer renderer = block.AddComponent<SpriteRenderer>();
        renderer.sprite = blockSprite;
        renderer.color = GetHeightColor(terrainHeight, (x + y) % 2 == 0);
        if (litSpriteMaterial != null)
        {
            renderer.sharedMaterial = litSpriteMaterial;
        }

        BoxCollider2D collider = block.AddComponent<BoxCollider2D>();
        collider.size = Vector2.one;

        if (terrainHeight == TerrainHeight.Cliff)
        {
            collider.isTrigger = true;
            Rigidbody2D body = block.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Static;
            block.AddComponent<Dungeon_1_Boss_Cliff_Hazard>();
        }

        Dungeon_1_Boss_Map_Tile tile =
            block.AddComponent<Dungeon_1_Boss_Map_Tile>();
        tile.Initialize(new Vector2Int(x, y), terrainHeight);
        tiles[new Vector2Int(x, y)] = tile;
    }

    private Vector3 GridToLocalPosition(int x, int y)
    {
        return new Vector3(
            (x - (MinimumX + MaximumX) * 0.5f) * blockSize,
            (y - (Height - 1) * 0.5f) * blockSize,
            0f);
    }

    private static Color GetHeightColor(TerrainHeight height, bool alternate)
    {
        float offset = alternate ? 0.035f : 0f;
        switch (height)
        {
            case TerrainHeight.Low:
                return new Color(0.18f + offset, 0.14f + offset, 0.11f + offset);
            case TerrainHeight.Medium:
                return new Color(0.31f + offset, 0.24f + offset, 0.16f + offset);
            case TerrainHeight.High:
                return new Color(0.46f + offset, 0.34f + offset, 0.18f + offset);
            case TerrainHeight.Cliff:
                return new Color(0.035f, 0.025f, 0.03f);
            default:
                return Color.gray;
        }
    }

    private void CreateColumns()
    {
        foreach (Vector2Int coordinates in ColumnCoordinates)
        {
            if (GetTile(coordinates) == null)
            {
                continue;
            }

            blockedCoordinates.Add(coordinates);
            GameObject column = new GameObject(
                $"Torch Column_{coordinates.x}_{coordinates.y}");
            column.transform.SetParent(transform, false);
            column.transform.localPosition =
                GridToLocalPosition(coordinates.x, coordinates.y) +
                new Vector3(0f, blockSize * 0.5f, -0.08f);
            float visualWidth = blockSize - blockGap;
            column.transform.localScale = new Vector3(
                visualWidth,
                visualWidth * 2f,
                1f);

            SpriteRenderer renderer = column.AddComponent<SpriteRenderer>();
            renderer.sprite = blockSprite;
            renderer.color = new Color(0.12f, 0.105f, 0.1f);
            renderer.sortingOrder = 4;
            if (litSpriteMaterial != null)
            {
                renderer.sharedMaterial = litSpriteMaterial;
            }

            RegisterVisualOccluder(
                column,
                renderer,
                coordinates + Vector2Int.up);
        }
    }

    private void CreateWallsAndStairs()
    {
        foreach (Vector2Int coordinates in WallCoordinates)
        {
            if (GetTile(coordinates) == null)
            {
                continue;
            }

            blockedCoordinates.Add(coordinates);
            GameObject wall = new GameObject(
                $"Wall_{coordinates.x}_{coordinates.y}");
            wall.transform.SetParent(transform, false);
            wall.transform.localPosition =
                GridToLocalPosition(coordinates.x, coordinates.y) +
                new Vector3(0f, 0f, -0.07f);
            wall.transform.localScale = new Vector3(0.92f, 0.92f, 1f);

            SpriteRenderer renderer = wall.AddComponent<SpriteRenderer>();
            renderer.sprite = blockSprite;
            renderer.color = new Color(0.075f, 0.085f, 0.1f);
            renderer.sortingOrder = 3;
            if (litSpriteMaterial != null)
            {
                renderer.sharedMaterial = litSpriteMaterial;
            }


            RegisterVisualOccluder(
                wall,
                renderer,
                coordinates + Vector2Int.up);
        }

        foreach (Vector2Int coordinates in StairCoordinates)
        {
            if (GetTile(coordinates) == null)
            {
                continue;
            }

            GameObject stairs = new GameObject(
                $"Stairs_{coordinates.x}_{coordinates.y}");
            stairs.transform.SetParent(transform, false);
            stairs.transform.localPosition =
                GridToLocalPosition(coordinates.x, coordinates.y) +
                new Vector3(0f, 0f, -0.06f);
            stairs.transform.localScale = new Vector3(0.78f, 0.34f, 1f);

            SpriteRenderer renderer = stairs.AddComponent<SpriteRenderer>();
            renderer.sprite = blockSprite;
            renderer.color = new Color(0.66f, 0.68f, 0.72f);
            renderer.sortingOrder = 2;
            if (litSpriteMaterial != null)
            {
                renderer.sharedMaterial = litSpriteMaterial;
            }
        }
    }

    private void CreateThrone()
    {
        Vector2Int throneCenter = new Vector2Int(4, Height - 1);
        Vector2Int[] throneFootprint =
        {
            throneCenter + Vector2Int.left,
            throneCenter,
            throneCenter + Vector2Int.right
        };

        GameObject throne = new GameObject("Goblin Boss Throne");
        throne.transform.SetParent(transform, false);
        throne.transform.localPosition =
            GridToLocalPosition(throneCenter.x, throneCenter.y) +
            new Vector3(0f, blockSize * 0.32f, -0.1f);
        throne.transform.localScale = new Vector3(
            blockSize * 2.88f,
            blockSize * 1.62f,
            1f);

        SpriteRenderer renderer = throne.AddComponent<SpriteRenderer>();
        renderer.sprite = blockSprite;
        renderer.color = new Color(0.42f, 0.16f, 0.07f);
        renderer.sortingOrder = 5;
        if (litSpriteMaterial != null)
        {
            renderer.sharedMaterial = litSpriteMaterial;
        }

        foreach (Vector2Int coordinates in throneFootprint)
        {
            if (GetTile(coordinates) != null)
            {
                blockedCoordinates.Add(coordinates);
            }
        }

    }

    private void RegisterVisualOccluder(
        GameObject owner,
        SpriteRenderer renderer,
        params Vector2Int[] coveredCoordinates)
    {
        Dungeon_1_Boss_Visual_Occluder occluder =
            owner.AddComponent<Dungeon_1_Boss_Visual_Occluder>();
        occluder.Initialize(renderer, coveredCoordinates);
        visualOccluders.Add(occluder);
    }

    private void CreateSpawnPoints()
    {
        CreateSpawnPoint("Goblin Boss Spawn", BossSpawnCoordinate);

        for (int i = 0; i < BossGuardSpawnCoordinates.Length; i++)
        {
            CreateSpawnPoint(
                $"Goblin Boss Guard Spawn {i + 1}",
                BossGuardSpawnCoordinates[i]);
        }

        for (int i = 0; i < PlayerSpawnCoordinates.Length; i++)
        {
            CreateSpawnPoint(
                $"Player Spawn {i + 1}",
                PlayerSpawnCoordinates[i]);
        }
    }

    private void CreateSpawnPoint(string pointName, Vector2Int coordinates)
    {
        GameObject spawnPoint = new GameObject(pointName);
        spawnPoint.transform.SetParent(transform, false);
        spawnPoint.transform.localPosition =
            GridToLocalPosition(coordinates.x, coordinates.y) +
            new Vector3(0f, 0f, -0.2f);
    }

    private void CreateLighting()
    {
        GameObject ambientObject = new GameObject("Cave Ambient Light");
        ambientObject.transform.SetParent(transform, false);
        Light2D ambientLight = ambientObject.AddComponent<Light2D>();
        ambientLight.lightType = Light2D.LightType.Global;
        ambientLight.intensity = ambientIntensity;
        ambientLight.color = new Color(0.28f, 0.34f, 0.46f);

        Vector3 throneLightPosition = GridToLocalPosition(4, Height - 1);
        throneLightPosition.z = -1f;
        CreatePointLight(
            "Throne Light",
            throneLightPosition,
            new Color(1f, 0.45f, 0.16f),
            throneLightIntensity,
            4.2f);
        for (int i = 0; i < TorchCoordinates.Length; i++)
        {
            CreateTorchLight($"Torch Column Light {i + 1}", TorchCoordinates[i]);
        }
    }

    private void CreateTorchLight(string lightName, Vector2Int coordinates)
    {
        Vector3 lightPosition = GridToLocalPosition(coordinates.x, coordinates.y);
        lightPosition.z = -1f;
        Light2D light = CreatePointLight(
            lightName,
            lightPosition,
            new Color(1f, 0.36f, 0.1f),
            torchLightIntensity,
            TorchLightRadiusBlocks * blockSize);
        Dungeon_1_Boss_Torch torch = light.gameObject.AddComponent<Dungeon_1_Boss_Torch>();
        torch.Initialize(coordinates, light, blockSize);
        torches.Add(torch);
    }

    private Light2D CreatePointLight(
        string lightName,
        Vector3 localPosition,
        Color color,
        float intensity,
        float outerRadius)
    {
        GameObject lightObject = new GameObject(lightName);
        lightObject.transform.SetParent(transform, false);
        lightObject.transform.localPosition = localPosition;

        Light2D pointLight = lightObject.AddComponent<Light2D>();
        pointLight.lightType = Light2D.LightType.Point;
        pointLight.color = color;
        pointLight.intensity = intensity;
        pointLight.pointLightInnerRadius = outerRadius * 0.25f;
        pointLight.pointLightOuterRadius = outerRadius;
        return pointLight;
    }

    private static IEnumerable<Vector2Int> GetCardinalNeighbors(Vector2Int origin)
    {
        yield return origin + Vector2Int.up;
        yield return origin + Vector2Int.down;
        yield return origin + Vector2Int.left;
        yield return origin + Vector2Int.right;
    }
}
