using System;
using System.Collections.Generic;
using UnityEngine;

public enum DungeonRoomPurpose
{
    Gate,
    LivingRoom,
    StorageRoom,
    Farm,
    AnimalFarm,
    GuardPost,
    Workshop,
    BossRoom
}

public enum DungeonCellType
{
    Empty,
    Floor,
    Corridor,
    Wall
}

[Serializable]
public sealed class DungeonRoomPlacement
{
    public int id;
    public int parentId = -1;
    public Vector2Int structurePosition;
    public DungeonRoomPurpose purpose;
}

public sealed class Dungeon_1_Continuous_Layout
{
    public const int StructureSpacing = 14;
    public const int CorridorWidth = 3;

    private readonly Dictionary<Vector2Int, DungeonCellType> cells =
        new Dictionary<Vector2Int, DungeonCellType>();

    private readonly Dictionary<int, RectInt> roomBounds =
        new Dictionary<int, RectInt>();

    public IReadOnlyDictionary<Vector2Int, DungeonCellType> Cells => cells;
    public IReadOnlyDictionary<int, RectInt> RoomBounds => roomBounds;

    public bool IsWalkable(Vector2Int position)
    {
        DungeonCellType type;
        return cells.TryGetValue(position, out type) &&
               (type == DungeonCellType.Floor || type == DungeonCellType.Corridor);
    }

    public bool TryFindPath(
        Vector2Int start,
        Vector2Int destination,
        out List<Vector2Int> path)
    {
        path = new List<Vector2Int>();
        if (!IsWalkable(start) || !IsWalkable(destination))
        {
            return false;
        }

        Vector2Int[] directions =
        {
            Vector2Int.up,
            Vector2Int.down,
            Vector2Int.left,
            Vector2Int.right
        };
        Queue<Vector2Int> frontier = new Queue<Vector2Int>();
        Dictionary<Vector2Int, Vector2Int> previous =
            new Dictionary<Vector2Int, Vector2Int>();
        frontier.Enqueue(start);
        previous[start] = start;

        while (frontier.Count > 0)
        {
            Vector2Int current = frontier.Dequeue();
            if (current == destination)
            {
                break;
            }

            foreach (Vector2Int direction in directions)
            {
                Vector2Int next = current + direction;
                if (!IsWalkable(next) || previous.ContainsKey(next))
                {
                    continue;
                }

                previous[next] = current;
                frontier.Enqueue(next);
            }
        }

        if (!previous.ContainsKey(destination))
        {
            return false;
        }

        Vector2Int step = destination;
        while (step != start)
        {
            path.Add(step);
            step = previous[step];
        }

        path.Add(start);
        path.Reverse();
        return true;
    }

    public void Generate(IReadOnlyList<DungeonRoomPlacement> placements)
    {
        cells.Clear();
        roomBounds.Clear();

        Dictionary<int, DungeonRoomPlacement> byId =
            new Dictionary<int, DungeonRoomPlacement>();

        foreach (DungeonRoomPlacement placement in placements)
        {
            byId.Add(placement.id, placement);
            CreateRoom(placement);
        }

        foreach (DungeonRoomPlacement placement in placements)
        {
            if (placement.parentId < 0)
            {
                continue;
            }

            DungeonRoomPlacement parent;
            if (byId.TryGetValue(placement.parentId, out parent))
            {
                CreateCorridor(GetRoomCenter(parent.id), GetRoomCenter(placement.id));
            }
        }

        RebuildWalls();
    }

    private void CreateRoom(DungeonRoomPlacement placement)
    {
        Vector2Int center = placement.structurePosition * StructureSpacing;
        int width = GetRoomSize(placement.purpose);
        int height = GetRoomSize(placement.purpose);
        int left = center.x - width / 2;
        int bottom = center.y - height / 2;
        RectInt bounds = new RectInt(left, bottom, width, height);
        roomBounds.Add(placement.id, bounds);

        int clippedCorner = UnityEngine.Random.Range(0, 4);
        foreach (Vector2Int position in bounds.allPositionsWithin)
        {
            bool cornerVariation =
                width > 7 && height > 7 && IsSelectedCorner(position, bounds, clippedCorner);

            if (!cornerVariation)
            {
                cells[position] = DungeonCellType.Floor;
            }
        }
    }

    private int GetRoomSize(DungeonRoomPurpose purpose)
    {
        if (purpose == DungeonRoomPurpose.Gate)
        {
            return 7;
        }

        if (purpose == DungeonRoomPurpose.BossRoom)
        {
            return 11;
        }

        // Odd dimensions keep the room centred on a logical structure position.
        return UnityEngine.Random.value < 0.5f ? 7 : 9;
    }

    private bool IsSelectedCorner(Vector2Int position, RectInt bounds, int corner)
    {
        bool left = position.x == bounds.xMin;
        bool right = position.x == bounds.xMax - 1;
        bool bottom = position.y == bounds.yMin;
        bool top = position.y == bounds.yMax - 1;

        return (corner == 0 && left && bottom) ||
               (corner == 1 && left && top) ||
               (corner == 2 && right && top) ||
               (corner == 3 && right && bottom);
    }

    private Vector2Int GetRoomCenter(int id)
    {
        RectInt bounds = roomBounds[id];
        return new Vector2Int(bounds.xMin + bounds.width / 2,
            bounds.yMin + bounds.height / 2);
    }

    private void CreateCorridor(Vector2Int from, Vector2Int to)
    {
        Vector2Int cursor = from;
        while (cursor.x != to.x)
        {
            PaintCorridor(cursor);
            cursor.x += Math.Sign(to.x - cursor.x);
        }

        while (cursor.y != to.y)
        {
            PaintCorridor(cursor);
            cursor.y += Math.Sign(to.y - cursor.y);
        }

        PaintCorridor(cursor);
    }

    private void PaintCorridor(Vector2Int center)
    {
        int radius = CorridorWidth / 2;
        for (int x = -radius; x <= radius; x++)
        {
            for (int y = -radius; y <= radius; y++)
            {
                Vector2Int position = center + new Vector2Int(x, y);
                if (!cells.ContainsKey(position))
                {
                    cells[position] = DungeonCellType.Corridor;
                }
            }
        }
    }

    private void RebuildWalls()
    {
        List<Vector2Int> floorPositions = new List<Vector2Int>(cells.Keys);
        foreach (Vector2Int floor in floorPositions)
        {
            for (int x = -1; x <= 1; x++)
            {
                for (int y = -1; y <= 1; y++)
                {
                    Vector2Int neighbour = floor + new Vector2Int(x, y);
                    if (!cells.ContainsKey(neighbour))
                    {
                        cells[neighbour] = DungeonCellType.Wall;
                    }
                }
            }
        }
    }
}
