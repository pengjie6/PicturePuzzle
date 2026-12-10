using System.Collections.Generic;
using UnityEngine;

namespace Watermelon
{
    [StaticUnload]
    public class LevelController : MonoBehaviour
    {
        public static readonly int PARTICLE_IMAGE_DESTROY_HASH = "Image Destroy".GetHashCode();
        public static readonly int PARTICLE_BLOCK_DESTROY_HASH = "Block Destroy".GetHashCode();

        public static readonly Ease.Type BLOCK_MOVE_EASE_TYPE = Ease.Type.QuadIn;
        public static readonly float BLOCK_MOVE_DURATION = 0.25f;

        [SerializeField] EnvironmentData environmentData;

        private static LevelController levelController;

        private static LevelSkinData skinData;

        private static LevelDatabase levelDatabase;
        public static LevelDatabase LevelDatabase => levelDatabase;

        public static LevelRepresentation LevelRepresentation { get; private set; }
        public static bool IsLevelLoaded { get; private set; } = false;

        private static BlockMovementManager movementManager;

        public static GameplayTimer GameplayTimer { get; private set; }

        public static event SimpleCallback LevelLoaded;
        public static event LevelScenarioDelegate LevelScenarioChanged;

        public void Init(LevelDatabase levelDatabase)
        {
            levelController = this;

            if (levelDatabase == null)
                Debug.LogError("Level database is not set. Please check the Game Data scriptable object.");

            LevelController.levelDatabase = levelDatabase;

            levelDatabase.Init();

            movementManager = new BlockMovementManager();

            GameplayTimer = new GameplayTimer();
            GameplayTimer.OnTimerFinished += OnGameplayTimerFinished;

            IsLevelLoaded = false;

            skinData = (LevelSkinData)SkinController.Instance.GetSelectedSkin<LevelSkinDatabase>();
            skinData.BlocksVisualsData.Init();

            ActiveSession activeSession = ActiveSession.Current;

            int displayedLevelIndex = activeSession.DisplayLevelIndex;
            int levelIndex = activeSession.GetLevelIndex(displayedLevelIndex);

            LoadLevel(displayedLevelIndex, levelIndex, activeSession.FirstStart);
        }

        public void HandleGameEnd()
        {
            RaycastController.Disable();

            OnObjectReleased();

            GameplayTimer.Pause();

            List<LevelBlockBehavior> blocks = LevelRepresentation.ActiveBlocks;
            foreach (LevelBlockBehavior block in blocks)
            {
                if (block.HasActiveEffect())
                {
                    List<BlockEffectBehavior> effects = block.Effects;
                    foreach (BlockEffectBehavior effect in effects)
                    {
                        effect.OnGameEnded();
                    }
                }
            }
        }

        public void OnGameCompleted()
        {
            ActiveSession activeSession = ActiveSession.Current;
            activeSession.OnLevelCompleted();

            SaveController.MarkAsSaveIsRequired();
        }

        public void OnRevived(int seconds)
        {
            GameplayTimer.AdjustTime(seconds);
            GameplayTimer.Resume();

            RaycastController.Enable();

            List<LevelBlockBehavior> blocks = LevelRepresentation.ActiveBlocks;
            foreach (LevelBlockBehavior block in blocks)
            {
                if (block.HasActiveEffect())
                {
                    List<BlockEffectBehavior> effects = block.Effects;
                    foreach (BlockEffectBehavior effect in effects)
                    {
                        effect.OnRevived();
                    }
                }
            }
        }

        private void FixedUpdate()
        {
            MovementUpdate();
        }

        public void LoadLevel(int displayedLevelIndex, int levelIndex, bool firstStart)
        {
            if (IsLevelLoaded)
                UnloadLevel();

            LevelData levelData = LevelDatabase.GetLevel(levelIndex);

            LevelRemoteConfigData overrideData = RemoteConfigController.TryGetConfig<LevelRemoteConfigData>($"level{displayedLevelIndex + 1}");
            if (overrideData != null)
            {
                if (!string.IsNullOrEmpty(overrideData.hash))
                {
                    levelData = levelData.DecompressLevel(overrideData.hash);
                }

                // Apply remove config override
                if (overrideData.duration > 0)
                {
                    levelData.ApplyDurationOverride(overrideData.duration);
                }
            }

            ChainManager.Init();
            RopesManager.Init();

            LevelRepresentation = new LevelRepresentation(levelData, environmentData);

            LevelRepresentation.SpawnEnvironment();
            LevelRepresentation.SpawnInteractiveObjects();
            LevelRepresentation.SpawnBlocks();

            movementManager.SetLevelRepresentation(LevelRepresentation);

            RepositionCamera();

            InitTimer();

            IsLevelLoaded = true;
            LevelLoaded?.Invoke();

            InvokeScenario(LevelScenario.LevelStarted);

            ActiveSession activeSession = ActiveSession.Current;
            activeSession.OnLevelStarted(levelData);

            SavePresets.CreateSave("Level " + (displayedLevelIndex + 1).ToString("0000"), "Levels");
        }

        public void OnLevelFailed()
        {

        }

        public void OnGameActivated()
        {
            GameplayTimer.Start();

            List<LevelBlockBehavior> blocks = LevelRepresentation.ActiveBlocks;
            foreach (LevelBlockBehavior block in blocks)
            {
                if (block.HasActiveEffect())
                {
                    List<BlockEffectBehavior> effects = block.Effects;
                    foreach (BlockEffectBehavior effect in effects)
                    {
                        effect.OnGameStarted();
                    }
                }
            }
        }

        private void RepositionCamera()
        {
            Camera mainCamera = Camera.main;
            if (mainCamera != null)
            {
                CameraController cameraController = mainCamera.GetComponent<CameraController>();
                if (cameraController != null)
                {
                    Bounds bounds = LevelRepresentation.LevelBounds;

                    cameraController.Reposition(bounds.center, bounds.size);
                }
            }
        }

        public void UnloadLevel()
        {
            if (!IsLevelLoaded)
                return;

            IsLevelLoaded = false;
            LevelLoaded = null;
        }

        #region Movement
        private void MovementUpdate()
        {
            movementManager.FixedUpdate();

            if (movementManager.IsBlockPicked && Time.frameCount % 3 == 0)
            {
                // Check if block can be picked
                LevelBlockBehavior levelBlockBehavior = movementManager.BlockBehavior;

                bool IsMovementAllowed(LevelBlockBehavior levelBlockBehavior)
                {
                    TargetImage targetImage = levelBlockBehavior.TargetImage;
                    if (targetImage == null)
                        return false;

                    TargetImage.ImagePart currentPart = levelBlockBehavior.ImagePart;

                    LevelFigure figure = levelBlockBehavior.Figure;
                    Vector2Int pivotOffset = figure.PivotPoint;

                    Vector2Int currentPartOffset = currentPart.Offset;
                    Vector2Int blockPosition = levelBlockBehavior.MatrixPosition + pivotOffset;

                    List<TargetImage.ImagePart> parts = targetImage.ImageParts;
                    foreach (TargetImage.ImagePart part in parts)
                    {
                        if (part == currentPart)
                            continue;

                        LevelBlockBehavior partBlock = part.BlockBehavior;

                        LevelFigure partFigure = partBlock.Figure;

                        Vector2Int partOffsetDiff = part.Offset - currentPartOffset;
                        Vector2Int desiredPosition = blockPosition + partOffsetDiff;

                        Vector2Int partPosition = partBlock.MatrixPosition + partFigure.PivotPoint;

                        if (partPosition != desiredPosition)
                            return false;
                    }

                    return true;
                }

                if (IsMovementAllowed(levelBlockBehavior))
                {
                    OnObjectReleased();
                }
                else
                {
                    if (levelBlockBehavior.MoveMultiplyObjects())
                    {
                        List<LevelBlockBehavior> linkedBlocks = levelBlockBehavior.GetLinkedBlocks();
                        if (!linkedBlocks.IsNullOrEmpty())
                        {
                            foreach (LevelBlockBehavior linkedBlock in linkedBlocks)
                            {
                                if (IsMovementAllowed(linkedBlock))
                                {
                                    OnObjectReleased();

                                    break;
                                }
                            }
                        }
                    }
                }
            }
        }

        public static void OnObjectPicked(LevelBlockBehavior levelBlockBehavior)
        {
            if (levelBlockBehavior.IsCollected)
                return;

            movementManager.PickObject(levelBlockBehavior);

            if (levelBlockBehavior.MoveMultiplyObjects())
            {
                movementManager.LinkObjects(levelBlockBehavior.GetLinkedBlocks());
            }

            if (movementManager.IsBlockPicked)
            {
                List<InteractableObjectBehavior> interactableObject = LevelRepresentation.InteractableObjects;
                foreach (InteractableObjectBehavior interactable in interactableObject)
                {
                    interactable.OnBlockPicked(levelBlockBehavior);
                }
            }

            AudioController.PlaySound(AudioController.AudioClips.blockPick);
        }

        public static void TryToCollectBlock(LevelBlockBehavior levelBlockBehavior, MovementMatrix movementMatrix, SimpleCallback onCollected = null)
        {
            if (levelBlockBehavior != null)
            {
                TargetImage targetImage = levelBlockBehavior.TargetImage;
                if (targetImage == null)
                    return;

                TargetImage.ImagePart currentPart = levelBlockBehavior.ImagePart;

                LevelFigure figure = levelBlockBehavior.Figure;
                Vector2Int pivotOffset = figure.PivotPoint;

                Vector2Int currentPartOffset = currentPart.Offset;
                Vector2Int blockPosition = levelBlockBehavior.MatrixPosition + pivotOffset;

                List<TargetImage.ImagePart> parts = targetImage.ImageParts;
                foreach (TargetImage.ImagePart part in parts)
                {
                    if (part == currentPart)
                        continue;

                    LevelBlockBehavior partBlock = part.BlockBehavior;

                    LevelFigure partFigure = partBlock.Figure;

                    Vector2Int partOffsetDiff = part.Offset - currentPartOffset;
                    Vector2Int desiredPosition = blockPosition + partOffsetDiff;

                    Vector2Int partPosition = partBlock.MatrixPosition + partFigure.PivotPoint;

                    if (partPosition != desiredPosition)
                        return;
                }

                foreach (TargetImage.ImagePart part in parts)
                {
                    LevelBlockBehavior partBlock = part.BlockBehavior;

                    if (!partBlock.CanBeCollected())
                    {
                        partBlock.PlayBounceAnimation();

                        return;
                    }
                }

                CollectImage(targetImage);

                onCollected?.Invoke();

                Haptic.Play(Haptic.HAPTIC_HARD);

                AudioController.PlaySound(AudioController.AudioClips.imageComplete);
            }
        }

        public static void CollectImage(TargetImage targetImage)
        {
            List<TargetImage.ImagePart> parts = targetImage.ImageParts;
            Bounds bounds = targetImage.GetBounds();

            List<LevelBlockBehavior> activeBlocks = LevelRepresentation.ActiveBlocks;
            foreach (LevelBlockBehavior block in activeBlocks)
            {
                block.OnImageCollected(targetImage);
            }

            // Disable blocks
            foreach (TargetImage.ImagePart part in parts)
            {
                LevelBlockBehavior blockBehavior = part.BlockBehavior;

                OnBlockDestructed(blockBehavior);

                blockBehavior.OnBlockCollected();
                blockBehavior.gameObject.SetActive(false);
                blockBehavior.DisableEffects();

                Vector2Int[] blockCells = blockBehavior.GetOccupiedCells();
                foreach (Vector2Int cell in blockCells)
                {
                    ParticlesController.PlayParticle(PARTICLE_BLOCK_DESTROY_HASH).SetRotation(Quaternion.Euler(-90, 0, 0)).SetPosition(new Vector3(cell.x, bounds.center.y, cell.y));
                }
            }

            LevelImage levelImage = targetImage.LevelImage;
            BlockColorData colorData = LevelController.GetBlockColorData(levelImage.Color);

            ParticleCase particleCase = ParticlesController.PlayParticle(PARTICLE_IMAGE_DESTROY_HASH).SetPosition(bounds.center.SetY(1.7f)).SetScale(Vector3.one * 1.5f);
            particleCase.ApplyToParticles((x =>
            {
                MaterialPropertyBlock propBlock = new MaterialPropertyBlock();
                propBlock.SetColor("_Color", colorData.Color);

                x.GetComponent<ParticleSystemRenderer>().SetPropertyBlock(propBlock);
            }));

            UIGame gameUI = UIController.GetPage<UIGame>();
            if (gameUI != null)
            {
                gameUI.TargetPanel.FlyingObjects.Activate(bounds, levelImage, () =>
                {
                    OnImageCollected(targetImage);
                });
            }
            else
            {
                OnImageCollected(targetImage);
            }
        }

        public static void OnObjectMoved(LevelBlockBehavior movedBlock, MovementMatrix movementMatrix)
        {
            if (movedBlock == null)
                return;

            List<InteractableObjectBehavior> interactableObject = LevelRepresentation.InteractableObjects;

            movementManager.SnapToClosestPosition();

            TryToCollectBlock(movedBlock, movementMatrix);

            foreach (InteractableObjectBehavior interactable in interactableObject)
            {
                interactable.OnBlockReleased(movedBlock);
            }

            AudioController.PlaySound(AudioController.AudioClips.blockPut);
        }

        public static void OnObjectReleased()
        {
            LevelBlockBehavior pickedBlock = movementManager.BlockBehavior;
            if (pickedBlock != null)
            {
                List<BlockMovementManager.LinkedObjectData> linkedObjects = movementManager.LinkedObjects;
                List<InteractableObjectBehavior> interactableObject = LevelRepresentation.InteractableObjects;

                movementManager.SnapToClosestPosition();

                TryToCollectBlock(pickedBlock, movementManager.MovementMatrix);

                if (!linkedObjects.IsNullOrEmpty())
                {
                    foreach (BlockMovementManager.LinkedObjectData linkedObject in linkedObjects)
                    {
                        TryToCollectBlock(linkedObject.Block, movementManager.MovementMatrix);

                        foreach (InteractableObjectBehavior interactable in interactableObject)
                        {
                            interactable.OnBlockReleased(linkedObject.Block);
                        }
                    }
                }

                foreach (InteractableObjectBehavior interactable in interactableObject)
                {
                    interactable.OnBlockReleased(pickedBlock);
                }

                movementManager.ReleaseObject();
                AudioController.PlaySound(AudioController.AudioClips.blockPut);
            }
        }

        public static void OnBlockDestructed(LevelBlockBehavior destructedBlock)
        {
            LevelRepresentation.OnBlockDestructed(destructedBlock);

            List<LevelBlockBehavior> activeBlocks = LevelRepresentation.ActiveBlocks;
            foreach (LevelBlockBehavior block in activeBlocks)
            {
                block.OnBlockDestructed(destructedBlock);
            }
        }

        public static void OnImageCollected(TargetImage targetImage)
        {
            LevelRepresentation.OnImageCompleted(targetImage);

            if (LevelRepresentation.AllImagesCompleted)
                GameController.GameComplete();
        }
        #endregion

        #region Timer
        private static void InitTimer()
        {
            float time = LevelRepresentation.LevelData.Duration;

            GameplayTimer.SetMaxTime(time);
        }

        private void Update()
        {
            GameplayTimer.Update();
        }

        private static void OnGameplayTimerFinished()
        {
            // This check prevents game over when the level is completed but animation is not finished yet
            if (LevelRepresentation.AllImagesCompleted)
                return;

            GameController.GameOver(true);
        }

        #endregion

        public static LevelBlockEffectData GetEffectData(BlockEffectType effectType)
        {
            return levelDatabase.GetEffectData(effectType);
        }

        public static LevelInteractableObjectData GetInteractableObject(InteractableObjectType objectType)
        {
            return levelDatabase.GetInteractableObjectData(objectType);
        }

        public static BlocksVisualsData GetBlocksVisualsData()
        {
            return skinData.BlocksVisualsData;
        }

        public static BlockColorData GetBlockColorData(BlockColor blockColor)
        {
            return skinData.BlocksVisualsData.GetColorData(blockColor);
        }

        public static BlockData GetBlockData(BlockType blockType)
        {
            return skinData.BlocksVisualsData.GetBlockData(blockType);
        }

        private void OnDrawGizmosSelected()
        {
            if (!Application.isPlaying)
                return;

            LevelRepresentation?.DrawGizmos();
        }

        public static void InvokeOrWait(SimpleCallback loadCallback)
        {
            if (IsLevelLoaded)
            {
                loadCallback?.Invoke();
            }
            else
            {
                LevelLoaded += loadCallback;
            }
        }

        public static void InvokeScenario(LevelScenario scenario)
        {
            LevelScenarioChanged?.Invoke(scenario);
        }

        private static void UnloadStatic()
        {
            LevelLoaded = null;
            LevelScenarioChanged = null;
        }

        public delegate void LevelScenarioDelegate(LevelScenario type);
    }
}
