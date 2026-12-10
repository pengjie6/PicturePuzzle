using System.Collections.Generic;
using UnityEngine;

namespace Watermelon
{
    public sealed class PinnedEffectBehavior : BlockEffectBehavior
    {
        [SerializeField] GameObject graphicsPrefab;

        private CornerSpawner cornerSpawner;

        public override void OnCreated(LevelBlockBehavior blockBehavior)
        {
            cornerSpawner = new CornerSpawner(graphicsPrefab, transform);
            cornerSpawner.SpawnCorners(blockBehavior.GetOccupiedCells());
        }

        public override bool IsClickable()
        {
            return false;
        }

        public override bool IsCollectable()
        {
            return true;
        }

        public class CornerSpawner
        {
            // Reusable set of occupied cells
            private readonly HashSet<Vector2Int> occupiedCells = new();

            private readonly Transform parent;
            private readonly GameObject cornerPrefab;

            public CornerSpawner(GameObject cornerPrefab, Transform parent = null)
            {
                this.cornerPrefab = cornerPrefab;
                this.parent = parent;
            }

            /// <summary>
            /// Call this whenever the block set changes.
            /// 'blocks' is not stored internally – we only copy into the HashSet.
            /// </summary>
            public void SpawnCorners(IReadOnlyList<Vector2Int> blocks)
            {
                occupiedCells.Clear();

                // Fill the reusable HashSet (O(n), no GC allocations)
                for (int i = 0; i < blocks.Count; i++)
                    occupiedCells.Add(blocks[i]);

                foreach (var cell in occupiedCells)
                {
                    bool up = occupiedCells.Contains(new Vector2Int(cell.x, cell.y + 1));
                    bool down = occupiedCells.Contains(new Vector2Int(cell.x, cell.y - 1));
                    bool left = occupiedCells.Contains(new Vector2Int(cell.x - 1, cell.y));
                    bool right = occupiedCells.Contains(new Vector2Int(cell.x + 1, cell.y));

                    // Top-left corner  (missing: left + up)
                    if (!left && !up)
                        SpawnCorner(cell, 0);

                    // Top-right corner (missing: right + up)
                    if (!right && !up)
                        SpawnCorner(cell, 90);

                    // Bottom-right corner (missing: right + down)
                    if (!right && !down)
                        SpawnCorner(cell, 180);

                    // Bottom-left corner (missing: left + down)
                    if (!left && !down)
                        SpawnCorner(cell, 270);
                }
            }

            private void SpawnCorner(Vector2Int cell, int angle)
            {
                Vector3 worldPos = new Vector3(cell.x, 0f, cell.y);
                Quaternion rotation = Quaternion.Euler(0f, angle, 0f);

                if (parent != null)
                    GameObject.Instantiate(cornerPrefab, worldPos, rotation, parent);
                else
                    GameObject.Instantiate(cornerPrefab, worldPos, rotation);
            }
        }
    }
}
