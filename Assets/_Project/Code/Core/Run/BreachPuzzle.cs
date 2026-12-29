using System;
using System.Collections.Generic;

namespace ColdShutdown.Core
{
    public enum Difficulty
    {
        Easy,
        Normal,
        Hard,
    }

    /// <summary>The sizes of one upload puzzle (see <see cref="RunTuning.BreachFor"/>).</summary>
    public readonly struct BreachSize
    {
        public BreachSize(int grid, int buffer, int kill, int throttle)
        {
            Grid = grid;
            Buffer = buffer;
            Kill = kill;
            Throttle = throttle;
        }

        /// <summary>Rows and columns of the grid.</summary>
        public int Grid { get; }

        /// <summary>Picks the buffer holds.</summary>
        public int Buffer { get; }

        /// <summary>Bytes of the kill program.</summary>
        public int Kill { get; }

        /// <summary>Bytes of the optional throttle sequence.</summary>
        public int Throttle { get; }

        public void Validate()
        {
            if (Grid < 2) throw new ArgumentException("The grid needs at least two rows.");
            if (Kill < 1 || Throttle < 1) throw new ArgumentException("A sequence cannot be empty.");
            if (Buffer < Kill + Throttle) throw new ArgumentException("The buffer must hold both sequences.");
            if (Buffer > Grid * Grid) throw new ArgumentException("The buffer is longer than the grid has cells.");
        }
    }

    /// <summary>A cell of the grid; row 0 is the top one.</summary>
    public readonly struct BreachCell : IEquatable<BreachCell>
    {
        public BreachCell(int row, int column)
        {
            Row = row;
            Column = column;
        }

        public int Row { get; }

        public int Column { get; }

        public bool Equals(BreachCell other) => Row == other.Row && Column == other.Column;

        public override bool Equals(object obj) => obj is BreachCell other && Equals(other);

        public override int GetHashCode() => Row * 397 ^ Column;

        public override string ToString() => $"r{Row}c{Column}";
    }

    public enum BreachState
    {
        Playing,
        Won,
        Lost,
    }

    /// <summary>
    /// The upload at a rack's management port: a square grid of hex bytes. The first pick is in the top row; after it the picks alternate
    /// between the column and the row of the last one, and a cell is used once. Picks fill the buffer. The kill program has to appear in it
    /// as consecutive picks; the throttle sequence is optional and may share bytes with it. The upload is won when both are in, or the kill
    /// program is in and the throttle cannot fit any more (or the player uploads without it); it is lost when the buffer is full (or no cell
    /// can be picked) without the kill program. Pure C#; the same seed and size give the same puzzle.
    /// </summary>
    public sealed class BreachPuzzle
    {
        /// <summary>The bytes the grid is made of.</summary>
        public static readonly IReadOnlyList<string> Alphabet = new[] { "1C", "55", "BD", "E9", "7A", "FF" };

        private readonly string[,] grid;
        private readonly bool[,] used;
        private readonly string[] kill;
        private readonly string[] throttle;
        private readonly List<string> buffer = new List<string>();
        private BreachCell last;

        /// <summary>A puzzle that can always be solved, with both sequences.</summary>
        public BreachPuzzle(BreachSize size, int seed)
        {
            size.Validate();
            Size = size.Grid;
            BufferSize = size.Buffer;
            used = new bool[Size, Size];
            var random = new Random(seed);

            // First a legal path as long as the buffer, then the sequences along it, then everything else.
            var path = RandomPath(random, Size, BufferSize);
            kill = RandomSequence(random, size.Kill);
            do
            {
                throttle = RandomSequence(random, size.Throttle);
            }
            while (Contains(kill, throttle));

            var along = new string[BufferSize];
            var first = random.Next(2) == 0 ? kill : throttle;
            var second = first == kill ? throttle : kill;
            int spare = BufferSize - kill.Length - throttle.Length;
            int lead = random.Next(spare + 1);
            int gap = random.Next(spare - lead + 1);
            first.CopyTo(along, lead);
            second.CopyTo(along, lead + first.Length + gap);

            grid = new string[Size, Size];
            for (int i = 0; i < path.Count; i++) grid[path[i].Row, path[i].Column] = along[i] ?? RandomByte(random);
            for (int row = 0; row < Size; row++)
            {
                for (int column = 0; column < Size; column++)
                {
                    if (grid[row, column] == null) grid[row, column] = RandomByte(random);
                }
            }
        }

        private BreachPuzzle(string[,] bytes, string[] killProgram, string[] throttleSequence, int bufferSize)
        {
            grid = bytes;
            Size = bytes.GetLength(0);
            used = new bool[Size, Size];
            kill = killProgram;
            throttle = throttleSequence;
            BufferSize = bufferSize;
        }

        /// <summary>A puzzle laid out by hand (the tests): <paramref name="rows"/> are lines of bytes separated by spaces, top row first.</summary>
        public static BreachPuzzle FromRows(string[] rows, string killProgram, string throttleSequence, int bufferSize)
        {
            var bytes = new string[rows.Length, rows.Length];
            for (int row = 0; row < rows.Length; row++)
            {
                var cells = rows[row].Split(' ');
                if (cells.Length != rows.Length) throw new ArgumentException("The grid must be square.", nameof(rows));
                for (int column = 0; column < cells.Length; column++) bytes[row, column] = cells[column];
            }
            return new BreachPuzzle(bytes, killProgram.Split(' '), throttleSequence.Split(' '), bufferSize);
        }

        public int Size { get; }

        public int BufferSize { get; }

        public IReadOnlyList<string> Kill => kill;

        public IReadOnlyList<string> Throttle => throttle;

        /// <summary>The bytes picked so far, in order.</summary>
        public IReadOnlyList<string> Buffer => buffer;

        public BreachState State { get; private set; }

        public bool KillDone { get; private set; }

        public bool ThrottleDone { get; private set; }

        /// <summary>True when the next pick is in a row (the first one, and every other after it), false when in a column.</summary>
        public bool NextInRow => buffer.Count % 2 == 0;

        /// <summary>The row or column the next pick is in: the top row at first, then the column or row of the last pick.</summary>
        public int ActiveLine => buffer.Count == 0 ? 0 : NextInRow ? last.Row : last.Column;

        public string Value(int row, int column) => grid[row, column];

        public bool IsUsed(int row, int column) => used[row, column];

        public bool CanPick(int row, int column) =>
            State == BreachState.Playing && row >= 0 && column >= 0 && row < Size && column < Size && buffer.Count < BufferSize
            && !used[row, column] && (NextInRow ? row : column) == ActiveLine;

        /// <summary>Takes a byte into the buffer. False, and nothing happens, if the rules do not allow that cell now.</summary>
        public bool Pick(int row, int column)
        {
            if (!CanPick(row, column)) return false;

            used[row, column] = true;
            buffer.Add(grid[row, column]);
            last = new BreachCell(row, column);
            KillDone |= EndsWith(kill);
            ThrottleDone |= EndsWith(throttle);
            Judge();
            return true;
        }

        /// <summary>The kill program is in: upload it now and give up the throttle. False if it is not in yet or the upload is over.</summary>
        public bool UploadNow()
        {
            if (State != BreachState.Playing || !KillDone) return false;
            State = BreachState.Won;
            return true;
        }

        /// <summary>Ends the upload as the debug menu or a test wants it.</summary>
        public void Force(bool won)
        {
            if (State == BreachState.Playing) State = won ? BreachState.Won : BreachState.Lost;
        }

        /// <summary>
        /// How many bytes of a sequence are already at the end of the buffer (the next picks can complete it); its length once it has been
        /// completed.
        /// </summary>
        public int Progress(IReadOnlyList<string> sequence)
        {
            if ((sequence == Kill && KillDone) || (sequence == Throttle && ThrottleDone)) return sequence.Count;

            for (int length = Math.Min(sequence.Count - 1, buffer.Count); length > 0; length--)
            {
                bool same = true;
                for (int i = 0; i < length && same; i++) same = buffer[buffer.Count - length + i] == sequence[i];
                if (same) return length;
            }
            return 0;
        }

        /// <summary>A sequence that is completed, or that the picks left can still complete.</summary>
        public bool CanStillComplete(IReadOnlyList<string> sequence) => sequence.Count - Progress(sequence) <= BufferSize - buffer.Count;

        /// <summary>
        /// A way to finish from here: the picks that get the kill program in, and the throttle too if <paramref name="withThrottle"/>. Null if
        /// there is none. Tries every path.
        /// </summary>
        public List<BreachCell> FindSolution(bool withThrottle)
        {
            var path = new List<BreachCell>();
            var bytes = new List<string>(buffer);
            var taken = (bool[,])used.Clone();
            return Search(path, bytes, taken, last, KillDone, ThrottleDone, withThrottle) ? path : null;
        }

        private bool Search(List<BreachCell> path, List<string> bytes, bool[,] taken, BreachCell from, bool killIn, bool throttleIn, bool wantsThrottle)
        {
            if (killIn && (throttleIn || !wantsThrottle)) return true;
            if (bytes.Count >= BufferSize) return false;

            bool inRow = bytes.Count % 2 == 0;
            int line = bytes.Count == 0 ? 0 : inRow ? from.Row : from.Column;
            for (int i = 0; i < Size; i++)
            {
                var cell = inRow ? new BreachCell(line, i) : new BreachCell(i, line);
                if (taken[cell.Row, cell.Column]) continue;

                taken[cell.Row, cell.Column] = true;
                bytes.Add(grid[cell.Row, cell.Column]);
                path.Add(cell);
                if (Search(path, bytes, taken, cell, killIn || Ends(bytes, kill), throttleIn || Ends(bytes, throttle), wantsThrottle)) return true;
                path.RemoveAt(path.Count - 1);
                bytes.RemoveAt(bytes.Count - 1);
                taken[cell.Row, cell.Column] = false;
            }
            return false;
        }

        private void Judge()
        {
            bool full = buffer.Count >= BufferSize || !AnyMove();
            if (KillDone && (ThrottleDone || full || !CanStillComplete(Throttle))) State = BreachState.Won;
            else if (!KillDone && full) State = BreachState.Lost;
        }

        private bool AnyMove()
        {
            for (int i = 0; i < Size; i++)
            {
                if (!(NextInRow ? used[ActiveLine, i] : used[i, ActiveLine])) return true;
            }
            return false;
        }

        private bool EndsWith(string[] sequence) => Ends(buffer, sequence);

        private static bool Ends(List<string> bytes, string[] sequence)
        {
            if (bytes.Count < sequence.Length) return false;
            for (int i = 0; i < sequence.Length; i++)
            {
                if (bytes[bytes.Count - sequence.Length + i] != sequence[i]) return false;
            }
            return true;
        }

        private static bool Contains(string[] whole, string[] part)
        {
            for (int start = 0; start + part.Length <= whole.Length; start++)
            {
                int i = 0;
                while (i < part.Length && whole[start + i] == part[i]) i++;
                if (i == part.Length) return true;
            }
            return false;
        }

        private static string RandomByte(Random random) => Alphabet[random.Next(Alphabet.Count)];

        private static string[] RandomSequence(Random random, int length)
        {
            var sequence = new string[length];
            for (int i = 0; i < length; i++) sequence[i] = RandomByte(random);
            return sequence;
        }

        // Top row first, then column and row in turn, no cell twice. A walk that runs into a used-up line starts over.
        private static List<BreachCell> RandomPath(Random random, int size, int length)
        {
            var path = new List<BreachCell>();
            var free = new List<BreachCell>();
            while (true)
            {
                path.Clear();
                while (path.Count < length)
                {
                    bool inRow = path.Count % 2 == 0;
                    int line = path.Count == 0 ? 0 : inRow ? path[path.Count - 1].Row : path[path.Count - 1].Column;
                    free.Clear();
                    for (int i = 0; i < size; i++)
                    {
                        var cell = inRow ? new BreachCell(line, i) : new BreachCell(i, line);
                        if (!path.Contains(cell)) free.Add(cell);
                    }
                    if (free.Count == 0) break;
                    path.Add(free[random.Next(free.Count)]);
                }
                if (path.Count == length) return path;
            }
        }
    }
}
