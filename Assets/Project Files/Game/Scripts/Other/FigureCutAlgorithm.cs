using System.Collections.Generic;
using UnityEngine;

namespace Watermelon
{
    public class FigureCutAlgorithm
    {
        private BlocksVisualsData blocksData;
        private LevelBlockBehavior levelBlockBehavior;

        private LevelFigure currentFigure;
        private Vector2Int cutPosition;

        private Vector2Int inputFigureSize;
        private LevelFigure rawResult;

        public FigureCutAlgorithm(LevelBlockBehavior levelBlockBehavior, Vector2Int cutPosition)
        {
            this.levelBlockBehavior = levelBlockBehavior;
            this.cutPosition = cutPosition;

            currentFigure = levelBlockBehavior.Figure;
            blocksData = LevelController.GetBlocksVisualsData();
        }

        public List<FigureSplitResult> CutFigure()
        {
            if (levelBlockBehavior == null)
            {
                Debug.LogError("assign figure");
                return null;
            }

            inputFigureSize = currentFigure.Size;

            if (!IsPositionInRange(cutPosition))
            {
                Debug.LogError("Provided cut position " + cutPosition + " is outside bounds " + inputFigureSize);
                return null;
            }

            // 1) Clone the figure and "cut" the target cell
            rawResult = currentFigure.Clone();
            int cutIdx = GetPointIndex(cutPosition, inputFigureSize);
            PointData p = rawResult.Points[cutIdx];
            rawResult.Points[cutIdx] = new PointData(false, p.UseInHorizontalCenteredBounds, p.UseInVerticalCenteredBounds);

            // 2) Build a boolean occupancy grid
            bool[,] filled = new bool[inputFigureSize.x, inputFigureSize.y];
            for (int y = 0; y < inputFigureSize.y; y++)
            {
                for (int x = 0; x < inputFigureSize.x; x++)
                {
                    filled[x, y] = rawResult.Points[GetPointIndex(new Vector2Int(x, y), inputFigureSize)].IsFilled;
                }
            }

            // 3) Extract 4-connected components (each will be tiled independently)
            List<Component> components = GetConnectedComponents(filled, inputFigureSize);

            List<FigureSplitResult> allResults = new List<FigureSplitResult>();

            foreach (Component comp in components)
            {
                // 4) Generate all candidate placements of base blocks inside this component
                List<Placement> candidates = GeneratePlacements(comp.filled, comp.min, comp.max);

                // 5) Exact cover via DFS: select a subset of placements that exactly covers all true cells
                List<Placement> solution = SolveExactCover(comp.filled, candidates);

                if (solution == null)
                {
                    Debug.LogWarning("No tiling found for component; falling back to bounding-box figure (may fail to match).");
                    // Fallback: return as one blob to avoid returning nothing
                    allResults.Add(BuildFigureFromCells(comp.filled));
                }
                else
                {
                    // 6) Convert each chosen placement into a FigureSplitResult
                    foreach (Placement pick in solution)
                    {
                        allResults.Add(BuildFigureFromPlacement(pick));
                    }
                }
            }

            return allResults;
        }

        // Returns all connected components (4-neighborhood) of filled cells as global boolean masks
        private List<Component> GetConnectedComponents(bool[,] globalFilled, Vector2Int size)
        {
            bool[,] visited = new bool[size.x, size.y];
            List<Component> list = new List<Component>();

            Vector2Int[] dirs = new Vector2Int[]
            {
                new Vector2Int(1, 0), new Vector2Int(-1, 0),
                new Vector2Int(0, 1), new Vector2Int(0, -1)
            };

            for (int y = 0; y < size.y; y++)
            {
                for (int x = 0; x < size.x; x++)
                {
                    if (!globalFilled[x, y] || visited[x, y]) continue;

                    // BFS over a component
                    Queue<Vector2Int> q = new Queue<Vector2Int>();
                    q.Enqueue(new Vector2Int(x, y));
                    visited[x, y] = true;

                    List<Vector2Int> cells = new List<Vector2Int>();
                    Vector2Int min = new Vector2Int(x, y);
                    Vector2Int max = new Vector2Int(x, y);

                    while (q.Count > 0)
                    {
                        Vector2Int c = q.Dequeue();
                        cells.Add(c);
                        if (c.x < min.x) min.x = c.x;
                        if (c.y < min.y) min.y = c.y;
                        if (c.x > max.x) max.x = c.x;
                        if (c.y > max.y) max.y = c.y;

                        for (int d = 0; d < dirs.Length; d++)
                        {
                            Vector2Int n = c + dirs[d];
                            if (n.x < 0 || n.y < 0 || n.x >= size.x || n.y >= size.y) continue;
                            if (visited[n.x, n.y]) continue;
                            if (!globalFilled[n.x, n.y]) continue;
                            visited[n.x, n.y] = true;
                            q.Enqueue(n);
                        }
                    }

                    // Build a global mask bounded by [min..max]
                    bool[,] componentMask = new bool[inputFigureSize.x, inputFigureSize.y];
                    for (int i = 0; i < cells.Count; i++)
                    {
                        Vector2Int c = cells[i];
                        componentMask[c.x, c.y] = true;
                    }

                    Component comp = new Component();
                    comp.filled = componentMask;
                    comp.min = min;
                    comp.max = max;

                    list.Add(comp);
                }
            }

            return list;
        }

        // Generate all placements of base blocks (with all rotations/mirrors present in blocksData)
        // that fit inside the component mask [compMin..compMax] and only cover true cells
        private List<Placement> GeneratePlacements(bool[,] compFilled, Vector2Int compMin, Vector2Int compMax)
        {
            List<Placement> placements = new List<Placement>();

            for (int b = 0; b < blocksData.Blocks.Length; b++)
            {
                LevelFigure fig = blocksData.Blocks[b].Figure;
                List<Vector2Int> filledOffsets = GetFilledOffsets(fig);

                for (int oy = compMin.y; oy <= compMax.y; oy++)
                {
                    for (int ox = compMin.x; ox <= compMax.x; ox++)
                    {
                        bool fits = true;
                        List<Vector2Int> absCells = new List<Vector2Int>();

                        for (int k = 0; k < filledOffsets.Count; k++)
                        {
                            Vector2Int off = filledOffsets[k];
                            int cx = ox + off.x;
                            int cy = oy + off.y;

                            if (cx < compMin.x || cy < compMin.y || cx > compMax.x || cy > compMax.y)
                            {
                                fits = false;
                                break;
                            }
                            if (!compFilled[cx, cy])
                            {
                                fits = false;
                                break;
                            }

                            absCells.Add(new Vector2Int(cx, cy));
                        }

                        if (fits)
                        {
                            Placement placement = new Placement();
                            placement.blockIndex = b;
                            placement.type = blocksData.Blocks[b].Type;
                            placement.cells = absCells;
                            placement.pivotOffset = fig.PivotPoint;

                            placements.Add(placement);
                        }
                    }
                }
            }

            // Sort by area descending, then by block index for stable results
            placements.Sort((Placement a, Placement b) =>
            {
                int cmp = b.cells.Count.CompareTo(a.cells.Count);
                if (cmp != 0) return cmp;
                return a.blockIndex.CompareTo(b.blockIndex);
            });

            return placements;
        }

        // Returns local offsets (x,y) of all filled points within a figure
        private List<Vector2Int> GetFilledOffsets(LevelFigure fig)
        {
            List<Vector2Int> res = new List<Vector2Int>();
            for (int y = 0; y < fig.Size.y; y++)
            {
                for (int x = 0; x < fig.Size.x; x++)
                {
                    int idx = x + y * fig.Size.x;
                    if (fig.Points[idx].IsFilled)
                        res.Add(new Vector2Int(x, y));
                }
            }
            return res;
        }

        // Exact cover via DFS: pick placements that cover all target cells exactly once
        private List<Placement> SolveExactCover(bool[,] compFilled, List<Placement> placements)
        {
            // Build the set of target cells to cover
            HashSet<Vector2Int> targetCells = new HashSet<Vector2Int>();
            for (int y = 0; y < inputFigureSize.y; y++)
            {
                for (int x = 0; x < inputFigureSize.x; x++)
                {
                    if (compFilled[x, y]) targetCells.Add(new Vector2Int(x, y));
                }
            }

            HashSet<Vector2Int> used = new HashSet<Vector2Int>();
            List<Placement> solution = new List<Placement>();

            // Inverted index: for each cell, which placement indices can cover it
            Dictionary<Vector2Int, List<int>> indexByCell = new Dictionary<Vector2Int, List<int>>();
            foreach (Vector2Int c in targetCells)
                indexByCell[c] = new List<int>();

            for (int i = 0; i < placements.Count; i++)
            {
                List<Vector2Int> cells = placements[i].cells;
                for (int k = 0; k < cells.Count; k++)
                {
                    Vector2Int cc = cells[k];
                    if (indexByCell.ContainsKey(cc))
                        indexByCell[cc].Add(i);
                }
            }

            bool Dfs()
            {
                // If everything is covered — success
                if (used.Count == targetCells.Count) return true;

                // Choose the uncovered cell with the fewest candidate placements (heuristic)
                Vector2Int? pivotNullable = null;
                int best = int.MaxValue;

                foreach (Vector2Int c in targetCells)
                {
                    if (used.Contains(c)) continue;

                    int candCount = 0;
                    List<int> list;
                    if (!indexByCell.TryGetValue(c, out list))
                        return false;

                    for (int idx = 0; idx < list.Count; idx++)
                    {
                        int placementIdx = list[idx];
                        Placement pl = placements[placementIdx];

                        bool ok = true;
                        for (int j = 0; j < pl.cells.Count; j++)
                        {
                            if (used.Contains(pl.cells[j])) { ok = false; break; }
                        }

                        if (ok) candCount++;
                    }

                    if (candCount == 0) return false;
                    if (candCount < best)
                    {
                        best = candCount;
                        pivotNullable = c;
                        if (best == 1) break;
                    }
                }

                if (!pivotNullable.HasValue) return false; // Should not happen; safety

                Vector2Int pivotCell = pivotNullable.Value;

                // Try all placements that cover the pivot cell (already sorted by size)
                List<int> candidates;
                if (!indexByCell.TryGetValue(pivotCell, out candidates)) return false;

                for (int i = 0; i < candidates.Count; i++)
                {
                    int placementIdx = candidates[i];
                    Placement pl = placements[placementIdx];

                    bool ok = true;
                    for (int j = 0; j < pl.cells.Count; j++)
                    {
                        if (used.Contains(pl.cells[j])) { ok = false; break; }
                    }
                    if (!ok) continue;

                    // Take placement
                    for (int j = 0; j < pl.cells.Count; j++) used.Add(pl.cells[j]);
                    solution.Add(pl);

                    if (Dfs()) return true;

                    // Backtrack
                    solution.RemoveAt(solution.Count - 1);
                    for (int j = 0; j < pl.cells.Count; j++) used.Remove(pl.cells[j]);
                }

                return false;
            }

            return Dfs() ? solution : null;
        }

        // Build FigureSplitResult from a chosen placement
        private FigureCutAlgorithm.FigureSplitResult BuildFigureFromPlacement(Placement pick)
        {
            // Compute bounding box of the placement
            Vector2Int min = new Vector2Int(int.MaxValue, int.MaxValue);
            Vector2Int max = new Vector2Int(int.MinValue, int.MinValue);
            for (int i = 0; i < pick.cells.Count; i++)
            {
                Vector2Int c = pick.cells[i];
                if (c.x < min.x) min.x = c.x;
                if (c.y < min.y) min.y = c.y;
                if (c.x > max.x) max.x = c.x;
                if (c.y > max.y) max.y = c.y;
            }

            Vector2Int size = new Vector2Int(max.x - min.x + 1, max.y - min.y + 1);
            PointData[] pts = new PointData[size.x * size.y];
            for (int i = 0; i < pts.Length; i++) pts[i] = new PointData(false, false, false);

            for (int i = 0; i < pick.cells.Count; i++)
            {
                Vector2Int c = pick.cells[i];
                Vector2Int local = c - min;
                int idx = local.x + local.y * size.x;
                pts[idx] = new PointData(true, false, false);
            }

            FigureSplitResult result = new FigureSplitResult();
            result.Size = size;
            result.Points = pts;
            result.BlockType = pick.type;
            result.IndexInBlocksDataList = pick.blockIndex;
            result.OffestFromOriginalFigure = min + blocksData.Blocks[pick.blockIndex].Figure.PivotPoint;

            return result;
        }

        // Fallback: build a single blob from all true cells of the component (not intended for matching)
        private FigureCutAlgorithm.FigureSplitResult BuildFigureFromCells(bool[,] compFilled)
        {
            Vector2Int min = new Vector2Int(int.MaxValue, int.MaxValue);
            Vector2Int max = new Vector2Int(int.MinValue, int.MinValue);

            for (int y = 0; y < inputFigureSize.y; y++)
            {
                for (int x = 0; x < inputFigureSize.x; x++)
                {
                    if (!compFilled[x, y]) continue;
                    if (x < min.x) min.x = x;
                    if (y < min.y) min.y = y;
                    if (x > max.x) max.x = x;
                    if (y > max.y) max.y = y;
                }
            }

            Vector2Int size = new Vector2Int(max.x - min.x + 1, max.y - min.y + 1);
            PointData[] pts = new PointData[size.x * size.y];
            for (int i = 0; i < pts.Length; i++) pts[i] = new PointData(false, false, false);

            for (int y = min.y; y <= max.y; y++)
            {
                for (int x = min.x; x <= max.x; x++)
                {
                    if (compFilled[x, y])
                    {
                        int lx = x - min.x;
                        int ly = y - min.y;
                        pts[lx + ly * size.x] = new PointData(true, false, false);
                    }
                }
            }

            FigureSplitResult result = new FigureSplitResult();
            result.Size = size;
            result.Points = pts;
            result.BlockType = default(BlockType);
            result.IndexInBlocksDataList = -1;
            result.OffestFromOriginalFigure = min;

            return result;
        }

        private bool IsPositionInRange(Vector2Int position)
        {
            return !(position.x < 0 || position.x >= inputFigureSize.x || position.y < 0 || position.y >= inputFigureSize.y);
        }

        private int GetPointIndex(Vector2Int position, Vector2Int size)
        {
            return position.x + position.y * size.x;
        }

        private struct Placement
        {
            public int blockIndex;
            public BlockType type;
            public List<Vector2Int> cells;
            public Vector2Int pivotOffset;
        }

        private class Component
        {
            public bool[,] filled;
            public Vector2Int min;
            public Vector2Int max;
        }

        public class FigureSplitResult
        {
            public Vector2Int Size { get; set; }
            public PointData[] Points { get; set; }

            public BlockType BlockType { get; set; }
            public int IndexInBlocksDataList { get; set; }

            public Vector2Int OffestFromOriginalFigure { get; set; }
        }
    }
}
