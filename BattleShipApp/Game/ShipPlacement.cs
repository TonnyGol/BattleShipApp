namespace BattleShipApp.Game
{
    // Turns the occupied block ids into ships (sizes 5,4,3,3,2); ids run down a column, +5 moves one column right.
    internal static class ShipPlacement
    {
        public static List<List<int>> Group(HashSet<int> occupiedPositions)
        {
            // Smart Parsing: Attempt to find exact ship sizes (5, 4, 3, 3, 2) even if they touch.
            int[] expectedSizes = Fleet.ShipSizes;
            List<List<int>> foundShips = new List<List<int>>();
            HashSet<int> remaining = new HashSet<int>(occupiedPositions);

            if (occupiedPositions.Count == Fleet.TotalParts && TryFindShips(expectedSizes, remaining, foundShips))
            {
                return foundShips; // Success! Smart parsing worked.
            }

            // FALLBACK: Use flood-fill to find connected groups (old logic)
            // Neighbors: +1 (down in same col), -1 (up in same col), +5 (right col), -5 (left col)
            HashSet<int> visited = new HashSet<int>();
            List<List<int>> groups = new List<List<int>>();

            foreach (int pos in occupiedPositions)
            {
                if (visited.Contains(pos)) continue;

                // BFS to find all connected positions
                List<int> group = new List<int>();
                Queue<int> queue = new Queue<int>();
                queue.Enqueue(pos);
                visited.Add(pos);

                while (queue.Count > 0)
                {
                    int current = queue.Dequeue();
                    group.Add(current);

                    int currentCol = current / 5;
                    int currentRow = current % 5;

                    // Check vertical neighbors (same column: +1 and -1)
                    int up = current - 1;
                    if (up >= 0 && (up / 5) == currentCol && occupiedPositions.Contains(up) && !visited.Contains(up))
                    {
                        visited.Add(up);
                        queue.Enqueue(up);
                    }

                    int down = current + 1;
                    if ((down / 5) == currentCol && occupiedPositions.Contains(down) && !visited.Contains(down))
                    {
                        visited.Add(down);
                        queue.Enqueue(down);
                    }

                    // Check horizontal neighbors (adjacent columns: +5 and -5)
                    int left = current - 5;
                    if (left >= 0 && occupiedPositions.Contains(left) && !visited.Contains(left))
                    {
                        visited.Add(left);
                        queue.Enqueue(left);
                    }

                    int right = current + 5;
                    if (right < 50 && occupiedPositions.Contains(right) && !visited.Contains(right))
                    {
                        visited.Add(right);
                        queue.Enqueue(right);
                    }
                }

                group.Sort();
                groups.Add(group);
            }

            // Sort groups by size descending to match expected ship sizes (5,4,3,3,2)
            groups.Sort((a, b) => b.Count.CompareTo(a.Count));

            return groups;
        }

        private static bool TryFindShips(int[] shipSizesToFind, HashSet<int> remainingPositions, List<List<int>> foundShips)
        {
            if (shipSizesToFind.Length == 0)
            {
                return remainingPositions.Count == 0;
            }

            int currentSize = shipSizesToFind[0];
            int[] nextSizes = shipSizesToFind.Skip(1).ToArray();

            List<List<int>> possibleSegments = GetAllValidSegments(currentSize, remainingPositions);

            foreach (var segment in possibleSegments)
            {
                // Remove segment from remaining
                foreach (int pos in segment) remainingPositions.Remove(pos);
                foundShips.Add(segment);

                // Recursively find the rest
                if (TryFindShips(nextSizes, remainingPositions, foundShips))
                {
                    return true;
                }

                // Backtrack
                foundShips.RemoveAt(foundShips.Count - 1);
                foreach (int pos in segment) remainingPositions.Add(pos);
            }

            return false;
        }

        private static List<List<int>> GetAllValidSegments(int size, HashSet<int> positions)
        {
            List<List<int>> segments = new List<List<int>>();

            foreach (int startPos in positions)
            {
                int startCol = startPos / 5;
                int startRow = startPos % 5;

                // Try horizontal segment (increasing columns -> +5)
                if (startCol + size <= 10)
                {
                    List<int> seg = new List<int>();
                    bool valid = true;
                    for (int i = 0; i < size; i++)
                    {
                        int p = startPos + (i * 5);
                        if (!positions.Contains(p)) { valid = false; break; }
                        seg.Add(p);
                    }
                    if (valid) segments.Add(seg);
                }

                // Try vertical segment (increasing rows -> +1)
                // Avoid duplicating segments of size 1 (though sizes are >= 2 here)
                if (size > 1 && startRow + size <= 5)
                {
                    List<int> seg = new List<int>();
                    bool valid = true;
                    for (int i = 0; i < size; i++)
                    {
                        int p = startPos + i;
                        if (!positions.Contains(p)) { valid = false; break; }
                        seg.Add(p);
                    }
                    if (valid) segments.Add(seg);
                }
            }

            return segments;
        }
    }
}
