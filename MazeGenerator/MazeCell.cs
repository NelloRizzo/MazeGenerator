namespace MazeGenerator
{
    public class MazeCell
    {
        public int X { get; }
        public int Y { get; }
        public bool[] Wall = { true, true, true, true };
        public bool Visited = false;

        public MazeCell(int x, int y) {
            X = x; Y = y;
        }
    }
}

