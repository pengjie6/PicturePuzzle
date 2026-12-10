using System.Collections.Generic;
using UnityEngine;

namespace Watermelon
{
    public class PUFreeMovementBehavior : PUBehavior, IInputMode
    {
        private const float MOVEMENT_Y_OFFSET = 1.15f;

        private bool isBlockSelected;
        private LevelBlockBehavior selectedBlockBehavior;
        private Vector2Int[] figureOccupiedCells;
        private Vector2Int lastCheckedPoint;
        private Vector2Int startedMatrixPosition;

        private Vector3 targetPosition;
        private Vector3 touchOffset;
        private TweenCase moveTweenCase;

        private Camera targetCamera;

        private MovementMatrix movementMatrix;

        public override void Init()
        {
            targetCamera = Camera.main;
        }

        public void OnPointerDown(RaycastHit? hit)
        {
            if (!hit.HasValue)
                return;

            RaycastHit h = hit.Value;
            LevelBlockBehavior levelBlockBehavior = h.transform.GetComponent<LevelBlockBehavior>();
            if (levelBlockBehavior == null)
                return;

            if (!IsValidTarget(levelBlockBehavior))
                return;

            LevelRepresentation levelRepresentation = LevelController.LevelRepresentation;

            moveTweenCase.CompleteActive();

            selectedBlockBehavior = levelBlockBehavior;
            startedMatrixPosition = selectedBlockBehavior.MatrixPosition;
            lastCheckedPoint = startedMatrixPosition;

            figureOccupiedCells = selectedBlockBehavior.Figure.GetOccupiedCells();

            Vector3 touchPosition = h.point;
            touchPosition.y = 0.0f;

            touchOffset = selectedBlockBehavior.transform.position - touchPosition;

            targetPosition = touchPosition + touchOffset + new Vector3(0, MOVEMENT_Y_OFFSET, 0);

            isBlockSelected = true;

            movementMatrix = new MovementMatrix(levelRepresentation, levelBlockBehavior);
            movementMatrix.OverrideFigureStatus(levelBlockBehavior.Figure, startedMatrixPosition, MovementMatrix.STATUS_FREE);

            for (int i = 0; i < figureOccupiedCells.Length; i++)
            {
                Vector2Int pos = figureOccupiedCells[i];

                InnerTileBehavior innerTile = levelRepresentation.GetInnerTile(lastCheckedPoint.x + pos.x, lastCheckedPoint.y + pos.y);
                if (innerTile != null)
                {
                    innerTile.SetColor(GameData.Data.AllowedColor);
                }
            }
        }

        public void OnPointerUp(RaycastHit? hit)
        {
            if (!isBlockSelected) return;

            moveTweenCase.CompleteActive();

            isBlockSelected = false;

            LevelRepresentation levelRepresentation = LevelController.LevelRepresentation;
            for (int i = 0; i < figureOccupiedCells.Length; i++)
            {
                Vector2Int pos = figureOccupiedCells[i];

                InnerTileBehavior innerTile = levelRepresentation.GetInnerTile(lastCheckedPoint.x + pos.x, lastCheckedPoint.y + pos.y);
                if (innerTile != null)
                {
                    innerTile.ResetColor();
                }
            }

            if (startedMatrixPosition != lastCheckedPoint)
            {
                bool isMovementAllowed = movementMatrix.IsMovementAllowed(selectedBlockBehavior.Figure, lastCheckedPoint);
                if(isMovementAllowed)
                {
                    moveTweenCase = selectedBlockBehavior.transform.DOMove(new Vector3(lastCheckedPoint.x, 0, lastCheckedPoint.y), 0.2f).SetEasing(Ease.Type.CubicOut);
                    movementMatrix.OverrideFigureStatus(selectedBlockBehavior.Figure, lastCheckedPoint, MovementMatrix.STATUS_OCCUPIED);

                    selectedBlockBehavior.OnPUApplied(PUType.FreeMovement);

                    PUController.ConsumePU();

                    Tween.NextFrame(() =>
                    {
                        LevelController.OnObjectMoved(selectedBlockBehavior, movementMatrix);
                    });
                }
                else
                {
                    moveTweenCase = selectedBlockBehavior.transform.DOMove(new Vector3(startedMatrixPosition.x, 0, startedMatrixPosition.y), 0.2f).SetEasing(Ease.Type.CubicOut);
                    movementMatrix.OverrideFigureStatus(selectedBlockBehavior.Figure, startedMatrixPosition, MovementMatrix.STATUS_OCCUPIED);
                }
            }
            else
            {
                selectedBlockBehavior.transform.position = new Vector3(startedMatrixPosition.x, 0, startedMatrixPosition.y);
                movementMatrix.OverrideFigureStatus(selectedBlockBehavior.Figure, startedMatrixPosition, MovementMatrix.STATUS_OCCUPIED);
            }
        }

        private void FixedUpdate()
        {
            if (!isBlockSelected) return;

            Ray ray = targetCamera.ScreenPointToRay(InputController.MousePosition);

            if (Physics.Raycast(ray, out RaycastHit hit, 100, PhysicsHelper.LAYER_MASK_GROUND))
            {
                targetPosition = hit.point + touchOffset;
                targetPosition.y = MOVEMENT_Y_OFFSET;

                Vector2Int currentCell = new Vector2Int(Mathf.FloorToInt(targetPosition.x), Mathf.FloorToInt(targetPosition.z));
                if(currentCell != lastCheckedPoint)
                {
                    LevelRepresentation levelRepresentation = LevelController.LevelRepresentation;
                    for (int i = 0; i < figureOccupiedCells.Length; i++)
                    {
                        Vector2Int pos = figureOccupiedCells[i];

                        InnerTileBehavior innerTile = levelRepresentation.GetInnerTile(lastCheckedPoint.x + pos.x, lastCheckedPoint.y + pos.y);
                        if (innerTile != null)
                        {
                            innerTile.ResetColor();
                        }
                    }

                    bool isMovementAllowed = movementMatrix.IsMovementAllowed(selectedBlockBehavior.Figure, currentCell);
                    GameData gameData = GameData.Data;
                    Color highlightColor = isMovementAllowed ? gameData.AllowedColor : gameData.BlockedColor;

                    for (int i = 0; i < figureOccupiedCells.Length; i++)
                    {
                        Vector2Int pos = figureOccupiedCells[i];

                        InnerTileBehavior innerTile = levelRepresentation.GetInnerTile(currentCell.x + pos.x, currentCell.y + pos.y);
                        if (innerTile != null)
                        {
                            innerTile.SetColor(highlightColor);
                        }
                    }

                    lastCheckedPoint = currentCell;
                }
            }

            selectedBlockBehavior.transform.position = Vector3.Lerp(selectedBlockBehavior.transform.position, targetPosition, Time.fixedDeltaTime * 20);
        }

        public override void OnSelected()
        {
            base.OnSelected();

            RaycastController.SetMode(this);

            LevelRepresentation levelRepresentation = LevelController.LevelRepresentation;

            List<LevelBlockBehavior> activeBlocks = levelRepresentation.ActiveBlocks;
            foreach (LevelBlockBehavior block in activeBlocks)
            {
                if (IsValidTarget(block))
                {
                    block.EnableOutline();
                }
            }
        }

        public override void OnDeselected()
        {
            base.OnDeselected();

            RaycastController.ResetToDefaultMode();

            LevelRepresentation levelRepresentation = LevelController.LevelRepresentation;

            List<LevelBlockBehavior> activeBlocks = levelRepresentation.ActiveBlocks;
            foreach (LevelBlockBehavior block in activeBlocks)
            {
                block.DisableOutline();
            }
        }

        public override bool ApplyToElement(IClickableObject clickableObject, Vector3 clickPosition) => false;

        public override bool Activate() => true;
        public override bool IsSelectable() => true; 
        
        private bool IsValidTarget(LevelBlockBehavior levelBlockBehavior)
        {
            return levelBlockBehavior != null && !levelBlockBehavior.IsCollected && levelBlockBehavior.CanBeClicked() && levelBlockBehavior.CanApplyPU(PUType.FreeMovement);
        }
    }
}
