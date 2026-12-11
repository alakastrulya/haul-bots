using System;
using System.Collections.Generic;
using UnityEngine;

namespace HaulBots.Gameplay
{
    public sealed class FacilityLayout
    {
        public const int RoomColumns = 4;
        public const int RoomRows = 3;
        public const int RoomStride = 6;
        public const int Width = RoomColumns * RoomStride + 1;
        public const int Height = RoomRows * RoomStride + 1;
        public const float CellSize = 1.5f;

        private static readonly Vector2Int[] Directions =
        {
            Vector2Int.right, Vector2Int.up, Vector2Int.left, Vector2Int.down
        };

        private readonly bool[,] doors = new bool[Width, Height];
        private readonly Vector2Int[,] parents = new Vector2Int[Width, Height];
        private readonly int[,] visited = new int[Width, Height];
        private readonly Queue<Vector2Int> search = new Queue<Vector2Int>();
        private int searchId;

        public FacilityLayout(int seed)
        {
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
                    if (InsideRooms(neighbor) && random.NextDouble() < 0.24)
                        OpenDoor(room, neighbor);
                }
            }
        }

        public static Vector2Int RoomCenter(int x, int y) =>
            new Vector2Int(x * RoomStride + RoomStride / 2, y * RoomStride + RoomStride / 2);

        public static Vector2 World(Vector2Int cell) => (Vector2)cell * CellSize;
        public static Vector2Int Cell(Vector2 position) => Vector2Int.RoundToInt(position / CellSize);

        public bool IsOpen(Vector2Int cell)
        {
            if (cell.x <= 0 || cell.x >= Width - 1 || cell.y <= 0 || cell.y >= Height - 1)
                return false;

            return doors[cell.x, cell.y] || (cell.x % RoomStride != 0 && cell.y % RoomStride != 0);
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

        private static bool InsideRooms(Vector2Int room) =>
            room.x >= 0 && room.x < RoomColumns && room.y >= 0 && room.y < RoomRows;

        private void OpenDoor(Vector2Int first, Vector2Int second)
        {
            Vector2Int center = (RoomCenter(first.x, first.y) + RoomCenter(second.x, second.y)) / 2;
            Vector2Int across = first.x == second.x ? Vector2Int.right : Vector2Int.up;
            for (int i = -1; i <= 1; i++)
            {
                Vector2Int cell = center + across * i;
                doors[cell.x, cell.y] = true;
            }
        }
    }
}
