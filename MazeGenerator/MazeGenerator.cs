using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;

namespace MazeGenerator
{

    public class MazeGenerator
    {
        private readonly int width;
        private readonly int height;
        private readonly MazeCell[,] grid;
        private readonly Random rnd;

        public double LoopProbability { get; set; } = 0.0;
        public CarvingStrategy Strategy { get; set; } = CarvingStrategy.GrowingTreeRandom;
        public MazeCell? Entrance { get; private set; }
        public MazeCell? Exit { get; private set; }
        public bool UseLongestPathForEntrances { get; set; } = true;

        public MazeGenerator(int width, int height, int? seed = null) {
            if (width <= 0 || height <= 0) throw new ArgumentException("Width and Height must be > 0");
            this.width = width;
            this.height = height;
            grid = new MazeCell[width, height];
            for (int x = 0; x < width; x++)
                for (int y = 0; y < height; y++)
                    grid[x, y] = new MazeCell(x, y);
            rnd = seed.HasValue ? new Random(seed.Value) : new Random();
        }

        private (MazeCell?, int) GetRandomUnvisitedNeighbor(MazeCell c) {
            var candidates = new List<(MazeCell, int)>();
            int x = c.X, y = c.Y;
            if (y > 0 && !grid[x, y - 1].Visited) candidates.Add((grid[x, y - 1], 0));
            if (x < width - 1 && !grid[x + 1, y].Visited) candidates.Add((grid[x + 1, y], 1));
            if (y < height - 1 && !grid[x, y + 1].Visited) candidates.Add((grid[x, y + 1], 2));
            if (x > 0 && !grid[x - 1, y].Visited) candidates.Add((grid[x - 1, y], 3));
            if (candidates.Count == 0) return (null, -1);
            return candidates[rnd.Next(candidates.Count)];
        }

        private static void RemoveWallBetween(MazeCell a, MazeCell b) {
            int dx = b.X - a.X;
            int dy = b.Y - a.Y;
            if (dx == 1) { a.Wall[1] = false; b.Wall[3] = false; }
            else if (dx == -1) { a.Wall[3] = false; b.Wall[1] = false; }
            else if (dy == 1) { a.Wall[2] = false; b.Wall[0] = false; }
            else if (dy == -1) { a.Wall[0] = false; b.Wall[2] = false; }
        }

        public void Generate() {
            foreach (var c in grid) { c.Visited = false; c.Wall = new bool[] { true, true, true, true }; }

            var active = new List<MazeCell>();
            var start = grid[rnd.Next(width), rnd.Next(height)];
            start.Visited = true;
            active.Add(start);

            while (active.Count > 0) {
                MazeCell current;
                switch (Strategy) {
                    case CarvingStrategy.RecursiveBacktracker:
                        current = active[active.Count - 1];
                        break;
                    case CarvingStrategy.PrimLike:
                        current = active[rnd.Next(active.Count)];
                        break;
                    default:
                        current = rnd.NextDouble() < 0.7 ? active[active.Count - 1] : active[rnd.Next(active.Count)];
                        break;
                }

                var (neighbor, dir) = GetRandomUnvisitedNeighbor(current);
                if (neighbor != null) {
                    RemoveWallBetween(current, neighbor);
                    neighbor.Visited = true;
                    active.Add(neighbor);
                }
                else {
                    active.Remove(current);
                }
            }

            if (LoopProbability > 0.0)
                AddRandomLoops(LoopProbability);

            if (UseLongestPathForEntrances)
                DefineEntranceAndExitLongestPath();
            else
                DefineEntranceAndExitRandom();
        }

        private void AddRandomLoops(double prob) {
            for (int x = 0; x < width; x++)
                for (int y = 0; y < height; y++) {
                    var c = grid[x, y];
                    var directions = new List<(MazeCell, int)>();
                    if (y > 0) directions.Add((grid[x, y - 1], 0));
                    if (x < width - 1) directions.Add((grid[x + 1, y], 1));
                    if (y < height - 1) directions.Add((grid[x, y + 1], 2));
                    if (x > 0) directions.Add((grid[x - 1, y], 3));

                    foreach (var (n, dir) in directions) {
                        if (rnd.NextDouble() < prob)
                            RemoveWallBetween(c, n);
                    }
                }
        }

        private void DefineEntranceAndExitRandom() {
            Entrance = grid[0, rnd.Next(height)];
            Exit = grid[width - 1, rnd.Next(height)];
            Entrance.Wall[3] = false;
            Exit.Wall[1] = false;
        }

        private void DefineEntranceAndExitLongestPath() {
            var first = grid[0, 0];
            var farthest = BFSFindFarthest(first, out _);
            Entrance = farthest;
            var exitParent = new Dictionary<MazeCell, MazeCell>();
            Exit = BFSFindFarthest(Entrance, out exitParent);
            Entrance.Wall[3] = false;
            Exit.Wall[1] = false;
            _lastPath = ReconstructPath(exitParent, Entrance, Exit);
        }

        private List<MazeCell> _lastPath = [];
        public IReadOnlyList<MazeCell> PathEntranceToExit => _lastPath.AsReadOnly();

        private MazeCell BFSFindFarthest(MazeCell start, out Dictionary<MazeCell, MazeCell> parent) {
            var queue = new Queue<MazeCell>();
            var visited = new HashSet<MazeCell>();
            parent = new Dictionary<MazeCell, MazeCell>();
            queue.Enqueue(start);
            visited.Add(start);
            MazeCell farthest = start;

            while (queue.Count > 0) {
                var c = queue.Dequeue();
                farthest = c;

                foreach (var (n, dir) in GetAccessibleNeighbors(c)) {
                    if (!visited.Contains(n)) {
                        visited.Add(n);
                        parent[n] = c;
                        queue.Enqueue(n);
                    }
                }
            }

            return farthest;
        }

        private IEnumerable<(MazeCell, int)> GetAccessibleNeighbors(MazeCell c) {
            int x = c.X, y = c.Y;
            if (y > 0 && !c.Wall[0]) yield return (grid[x, y - 1], 0);
            if (x < width - 1 && !c.Wall[1]) yield return (grid[x + 1, y], 1);
            if (y < height - 1 && !c.Wall[2]) yield return (grid[x, y + 1], 2);
            if (x > 0 && !c.Wall[3]) yield return (grid[x - 1, y], 3);
        }

        private static List<MazeCell> ReconstructPath(Dictionary<MazeCell, MazeCell> parent, MazeCell start, MazeCell end) {
            var path = new List<MazeCell>();
            var current = end;
            while (current != start && parent.ContainsKey(current)) {
                path.Add(current);
                current = parent[current];
            }
            path.Add(start);
            path.Reverse();
            return path;
        }

        public string ToAscii() {
            int w = width * 2 + 1;
            int h = height * 2 + 1;
            char[,] map = new char[w, h];
            for (int i = 0; i < w; i++) for (int j = 0; j < h; j++) map[i, j] = '#';

            for (int x = 0; x < width; x++)
                for (int y = 0; y < height; y++) {
                    int mx = x * 2 + 1;
                    int my = y * 2 + 1;
                    map[mx, my] = ' ';
                    var c = grid[x, y];
                    if (!c.Wall[0]) map[mx, my - 1] = ' ';
                    if (!c.Wall[1]) map[mx + 1, my] = ' ';
                    if (!c.Wall[2]) map[mx, my + 1] = ' ';
                    if (!c.Wall[3]) map[mx - 1, my] = ' ';
                }

            map[Entrance!.X * 2 + 1, Entrance.Y * 2 + 1] = 'E';
            map[Exit!.X * 2 + 1, Exit.Y * 2 + 1] = 'X';

            using var sw = new StringWriter();
            for (int y = 0; y < h; y++) {
                for (int x = 0; x < w; x++) sw.Write(map[x, y]);
                sw.WriteLine();
            }
            return sw.ToString();
        }

        public void SaveBitmap(string path, int cellSize = 10) {
            if (cellSize <= 0) cellSize = 10;
            int imgW = width * cellSize + 1;
            int imgH = height * cellSize + 1;
            using (var bmp = new Bitmap(imgW, imgH))
            using (var g = Graphics.FromImage(bmp)) {
                g.Clear(Color.White);
                var pen = Pens.Black;
                for (int x = 0; x < width; x++)
                    for (int y = 0; y < height; y++) {
                        int px = x * cellSize;
                        int py = y * cellSize;
                        var c = grid[x, y];
                        if (c.Wall[0]) g.DrawLine(pen, px, py, px + cellSize, py);
                        if (c.Wall[1]) g.DrawLine(pen, px + cellSize, py, px + cellSize, py + cellSize);
                        if (c.Wall[2]) g.DrawLine(pen, px, py + cellSize, px + cellSize, py + cellSize);
                        if (c.Wall[3]) g.DrawLine(pen, px, py, px, py + cellSize);
                    }

                using (var brushE = new SolidBrush(Color.Green))
                using (var brushX = new SolidBrush(Color.Red))
                using (var brushPath = new SolidBrush(Color.LightBlue)) {
                    foreach (var c in _lastPath) {
                        g.FillRectangle(brushPath, c.X * cellSize + cellSize / 4, c.Y * cellSize + cellSize / 4, cellSize / 2, cellSize / 2);
                    }
                    g.FillEllipse(brushE, Entrance!.X * cellSize + cellSize / 4, Entrance.Y * cellSize + cellSize / 4, cellSize / 2, cellSize / 2);
                    g.FillEllipse(brushX, Exit!.X * cellSize + cellSize / 4, Exit.Y * cellSize + cellSize / 4, cellSize / 2, cellSize / 2);
                }

                bmp.Save(path, ImageFormat.Png);
            }
        }
    }

    class Program
    {
        static void Main(string[] args) {
            var gen = new MazeGenerator(41, 25);
            gen.LoopProbability = 0.03;
            gen.UseLongestPathForEntrances = true;
            gen.Generate();

            Console.WriteLine(gen.ToAscii());

            Console.WriteLine("Percorso tra ingresso e uscita:");
            foreach (var c in gen.PathEntranceToExit)
                Console.WriteLine($"({c.X}, {c.Y})");

            var outPath = Path.Combine(Directory.GetCurrentDirectory(), "maze_with_path.png");
            gen.SaveBitmap(outPath, 8);
            Console.WriteLine($"Saved maze with path to {outPath}");
        }
    }
}

