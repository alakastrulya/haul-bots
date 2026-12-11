using System.Collections.Generic;
using UnityEngine;

namespace HaulBots.Gameplay
{
    public sealed class FacilityLayout
    {
        public int RoomColumns { get; }
        public int RoomRows { get; }
        public const int RoomStride = 10;
        public int Width => RoomColumns * RoomStride + 1;
        public int Height => RoomRows * RoomStride + 1;
        public const float CellSize = 1.5f;
        public const float RoomSize = RoomStride * CellSize;

        private static readonly Vector2Int[] Directions =
        {
            Vector2Int.right, Vector2Int.up, Vector2Int.left, Vector2Int.down
        };

        private readonly bool[,] doors;
        private readonly bool[,] crates;
        private readonly bool[,] pits;
        private readonly Vector2Int[,] parents;
        private readonly int[,] visited;
        private readonly Queue<Vector2Int> search = new Queue<Vector2Int>();
        private int searchId;

        public FacilityLayout(int seed, int columns, int rows, int pitPatternInterval, float extraDoorChance)
        {
            RoomColumns = Mathf.Max(2, columns);
            RoomRows = Mathf.Max(2, rows);
            doors = new bool[Width, Height];
            crates = new bool[Width, Height];
            pits = new bool[Width, Height];
            parents = new Vector2Int[Width, Height];
            visited = new int[Width, Height];
            var random = new System.Random(seed);
            var rooms = new bool[RoomColumns, RoomRows];
            var frontier = new Stack<Vector2Int>();
            frontier.Push(Vector2Int.zero);
            rooms[0, 0] = true;

            // A randomized spanning tree guarantees every room is reachable.
            var neighbors = new List<Vector2Int>(4);
            while (frontier.Count > 0)
            {
                Vector2Int room = frontier.Peek();
                neighbors.Clear();
                foreach (Vector2Int direction in Directions)
                {
                    Vector2Int next = room + direction;
                    if (InsideRooms(next) && !rooms[next.x, next.y])
                        neighbors.Add(next);
                }

                if (neighbors.Count == 0)
                {
                    frontier.Pop();
                    continue;
                }

                Vector2Int neighbor = neighbors[random.Next(neighbors.Count)];
                OpenDoor(room, neighbor);
                rooms[neighbor.x, neighbor.y] = true;
                frontier.Push(neighbor);
            }

            // Extra doors create alternate routes.
            for (int x = 0; x < RoomColumns; x++)
            for (int y = 0; y < RoomRows; y++)
            {
                var room = new Vector2Int(x, y);
                for (int i = 0; i < 2; i++)
                {
                    Vector2Int neighbor = room + Directions[i];
                    if (InsideRooms(neighbor) && random.NextDouble() < extraDoorChance)
                        OpenDoor(room, neighbor);
                }

                // Keep a continuous escape route around the outside of the facility.
                if ((y == 0 || y == RoomRows - 1) && x < RoomColumns - 1)
                    OpenDoor(room, room + Vector2Int.right);
                if ((x == 0 || x == RoomColumns - 1) && y < RoomRows - 1)
                    OpenDoor(room, room + Vector2Int.up);

                if (room == Vector2Int.zero)
                    continue;
                Vector2Int center = RoomCenter(x, y);
                int side = random.Next(2) == 0 ? -1 : 1;
                crates[center.x + 3 * side, center.y + 4] = true;
                crates[center.x - 3 * side, center.y + 4] = true;
                if (pitPatternInterval == 1 ||
                    (pitPatternInterval > 1 && (x + 2 * y) % pitPatternInterval != 0))
                    pits[center.x + side * 3, center.y - 2] = true;
            }

            for (int x = 1; x < RoomColumns - 1; x++)
            for (int y = 1; y < RoomRows - 1; y++)
            {
                var room = new Vector2Int(x, y);
                int exits = 0;
                Vector2Int closedNeighbor = room;
                foreach (Vector2Int direction in Directions)
                {
                    Vector2Int neighbor = room + direction;
                    Vector2Int door = DoorCenter(room, neighbor);
                    if (doors[door.x, door.y])
                        exits++;
                    else
                        closedNeighbor = neighbor;
                }

                if (exits < 2)
                    OpenDoor(room, closedNeighbor);
            }
        }

        public static Vector2Int RoomCenter(int x, int y) =>
            new Vector2Int(x * RoomStride + RoomStride / 2, y * RoomStride + RoomStride / 2);

        public static Vector2 World(Vector2Int cell) => (Vector2)cell * CellSize;
        public static Vector2Int Cell(Vector2 position) => Vector2Int.RoundToInt(position / CellSize);
        public Vector2Int RoomAt(Vector2 position) => new Vector2Int(
            Mathf.Clamp(Mathf.FloorToInt(position.x / RoomSize), 0, RoomColumns - 1),
            Mathf.Clamp(Mathf.FloorToInt(position.y / RoomSize), 0, RoomRows - 1));

        public bool HasCrate(Vector2Int cell) => crates[cell.x, cell.y];
        public bool HasPit(Vector2Int cell) => cell.x >= 0 && cell.x < Width &&
            cell.y >= 0 && cell.y < Height && pits[cell.x, cell.y];

        public bool TryGetPitExit(Vector2 position, out Vector2 exit)
        {
            Vector2Int cell = Cell(position);
            Vector2 offset = position - World(cell);
            exit = position;
            if (!HasPit(cell) || Mathf.Max(Mathf.Abs(offset.x), Mathf.Abs(offset.y)) > 0.56f)
                return false;

            float nearest = float.PositiveInfinity;
            foreach (Vector2Int direction in Directions)
            {
                Vector2Int neighbor = cell + direction;
                if (!IsOpen(neighbor))
                    continue;

                Vector2 point = World(neighbor);
                float distance = (point - position).sqrMagnitude;
                if (distance >= nearest)
                    continue;

                nearest = distance;
                exit = point;
            }

            return nearest < float.PositiveInfinity;
        }

        public bool HasDoor(Vector2Int room, Vector2Int direction)
        {
            Vector2Int neighbor = room + direction;
            if (!InsideRooms(room) || !InsideRooms(neighbor))
                return false;

            Vector2Int door = DoorCenter(room, neighbor);
            return doors[door.x, door.y];
        }

        public bool IsOpen(Vector2Int cell)
        {
            if (cell.x <= 0 || cell.x >= Width - 1 || cell.y <= 0 || cell.y >= Height - 1)
                return false;

            return !HasCrate(cell) && !HasPit(cell) && (doors[cell.x, cell.y] ||
                (cell.x % RoomStride != 0 && cell.y % RoomStride != 0));
        }

        public void FindPath(Vector2Int from, Vector2Int to, List<Vector2Int> path)
        {
            path.Clear();
            if (!IsOpen(from) || !IsOpen(to) || from == to)
                return;

            search.Clear();
            searchId++;
            search.Enqueue(from);
            visited[from.x, from.y] = searchId;
            while (search.Count > 0)
            {
                Vector2Int current = search.Dequeue();
                if (current == to)
                {
                    for (Vector2Int step = to; step != from; step = parents[step.x, step.y])
                        path.Add(step);

                    path.Reverse();
                    return;
                }

                foreach (Vector2Int direction in Directions)
                {
                    Vector2Int next = current + direction;
                    if (!IsOpen(next) || visited[next.x, next.y] == searchId)
                        continue;

                    parents[next.x, next.y] = current;
                    visited[next.x, next.y] = searchId;
                    search.Enqueue(next);
                }
            }
        }

        private bool InsideRooms(Vector2Int room) =>
            room.x >= 0 && room.x < RoomColumns && room.y >= 0 && room.y < RoomRows;

        private void OpenDoor(Vector2Int first, Vector2Int second)
        {
            Vector2Int center = DoorCenter(first, second);
            Vector2Int across = first.x == second.x ? Vector2Int.right : Vector2Int.up;
            for (int i = -1; i <= 1; i++)
            {
                Vector2Int cell = center + across * i;
                doors[cell.x, cell.y] = true;
            }
        }

        private static Vector2Int DoorCenter(Vector2Int first, Vector2Int second) =>
            (RoomCenter(first.x, first.y) + RoomCenter(second.x, second.y)) / 2;
    }
}
