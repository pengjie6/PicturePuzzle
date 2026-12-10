#pragma warning disable 649

using System;
using System.Collections.Generic;
using UnityEngine;



#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

namespace Watermelon
{
    public class EditorSceneController : MonoBehaviour
    {
#if UNITY_EDITOR
        private static EditorSceneController instance;
        public static EditorSceneController Instance { get => instance; }
        private const string PREFS_WIDTH_KEY = "EditorCameraOverrideWidth";

        [SerializeField] EnvironmentData environmentData;
        [SerializeField] LevelDatabase levelDatabase;
        [SerializeField] LevelSkinDatabase skinDatabase;
        [SerializeField, SkinPicker] string skinId;
        [SerializeField] Camera mainCamera;

        [Space]
        [SerializeField] float handlesHeightForBlock;
        [SerializeField] float handlesHeightForGround;
        [SerializeField] BlocksVisualsData blocksVisuals;
        [SerializeField] SelectedBlock selectedBlockEditor;
        [SerializeField] BlockEffect effectEditor;

        private LevelRepresentation levelRepresentation;
        private bool isInitiazed;
        private List<BlockMovementData> blockMovementData;
        private List<BlockMovementData> multiselectionList;
        private BlockMovementData selectedBlock;
        private int selectedBlockMovementBehaviourIndex;
        private BlockMovementManager movementManager;
        private bool levelPreviewInitialized;
        private Color backupHandlesColor;
        private Action<Vector2Int, Vector2Int> handleBlockChangeCallback;
        private Action<Vector2Int , Vector2Int[], BlockType > handleBlockSpawnCallback;
        private Action<Vector2Int, bool> handleBlockDeleteCallback;
        private Action<Vector2Int, LevelFigure[], BlockType[], Action<object>> handleCreateFigureSelectionPopup;
        private Action<Vector2Int> handleCreateEffectEditor;
        private Action<Vector2Int> handleUpdateEffectData;
        private Action<Vector2Int[], Vector2Int[], Vector2Int> handleCreateImage;
        private LevelData levelData;
        private int selectedGateIndex;
        private bool isMovementRestricted;
        private MonoBehaviorInspector handlesEditor;
        private int inspectorHeight;
        private Vector2Int blockSpawnPosition;
        private GUIStyle multiselectionLabelStyle;
        private Color invisibleColor;
        private List<Vector2Int> editorPositions; // We only handle Block and Inner Tile cell type in scene so all positions saved in this list

        public SelectedBlock SelectedBlockEditor { get => selectedBlockEditor; set => selectedBlockEditor = value; }
        public BlockEffect EffectEditor { get => effectEditor; set => effectEditor = value; }
        public MonoBehaviorInspector HandlesEditor { get => handlesEditor; set => handlesEditor = value; }

        public EditorSceneController()
        {
            instance = this;
            isMovementRestricted = true;
        }

        

        [Button]
        public void SaveCameraPosition()
        {
            PlayerPrefs.SetFloat(PREFS_WIDTH_KEY, SceneView.lastActiveSceneView.size);
        }

        [Button]
        public void SetUpCamera()
        {
            SceneView sceneView = SceneView.lastActiveSceneView;
            sceneView.AlignViewToObject(mainCamera.transform);

            if (PlayerPrefs.HasKey(PREFS_WIDTH_KEY))
            {
                sceneView.size = PlayerPrefs.GetFloat(PREFS_WIDTH_KEY, 6f);
            }
            else
            {
                sceneView.size = PlayerPrefs.GetFloat("CameraScalerWidth", 6f);
            }


            SceneView.RepaintAll();
        }

        public void PrepareForAssemblyReload()
        {
            isInitiazed = false;

            if (selectedBlockMovementBehaviourIndex != (-1))
            {
                CancelSelection();
            }

            blockMovementData.Clear();
            multiselectionList.Clear();

            if (levelRepresentation != null)
            {
                DestroyImmediate(levelRepresentation.LevelTransform.gameObject);
            }


            GameObject[] rootGameObjects = this.gameObject.scene.GetRootGameObjects();

            for (int i = 0; i < rootGameObjects.Length; i++)
            {
                if (rootGameObjects[i].name.Equals("[LEVEL]"))
                {
                    DestroyImmediate(rootGameObjects[i]);
                }
            }
        }


        public void LoadLevel(LevelData levelData, Action<Vector2Int, Vector2Int> handleBlockChange, Action<Vector2Int, Vector2Int[], BlockType> handleBlockSpawnCallback, Action<Vector2Int, bool> handleBlockDelete, Action<Vector2Int, LevelFigure[], BlockType[], Action<object>> createWindow, Action<Vector2Int> handleCreateEffectEditor, Action<Vector2Int> handleUpdateEffectData, Action<Vector2Int[], Vector2Int[], Vector2Int> handleCreateImage)
        {
            if (!isInitiazed)
            {
                ChainManager.Init();
                RopesManager.Init();
                levelDatabase.Init();
                LevelSkinData levelSkinData =  skinDatabase.GetSkinData(skinId) as LevelSkinData;
                ReflectionUtils.InjectStaticComponent<LevelController>("skinData", levelSkinData);
                ReflectionUtils.InjectStaticComponent<LevelController>("levelDatabase", levelDatabase);
                multiselectionLabelStyle = new GUIStyle();
                multiselectionLabelStyle.normal.textColor = Color.black;
                multiselectionLabelStyle.normal.background = Texture2D.whiteTexture;
                invisibleColor = new Color(0, 0, 0, 0);
                SceneView.duringSceneGui += DuringSceneGui;
                isInitiazed = true;
            }

            this.handleBlockChangeCallback = handleBlockChange;
            this.handleBlockSpawnCallback = handleBlockSpawnCallback;
            this.handleBlockDeleteCallback = handleBlockDelete;
            this.handleCreateFigureSelectionPopup = createWindow;
            this.handleCreateEffectEditor = handleCreateEffectEditor;
            this.handleUpdateEffectData = handleUpdateEffectData;
            this.handleCreateImage = handleCreateImage;
            this.levelData = levelData;

            if (levelRepresentation != null)
            {
                DestroyImmediate(levelRepresentation.LevelTransform.gameObject);
            }

            //removing old level representations
            GameObject[] rootGameObjects = this.gameObject.scene.GetRootGameObjects();

            for (int i = 0; i < rootGameObjects.Length; i++)
            {
                if (rootGameObjects[i].name.Equals("[LEVEL]"))
                {
                    DestroyImmediate(rootGameObjects[i]);
                }
            }

            levelRepresentation = new LevelRepresentation(levelData, environmentData);
            levelRepresentation.SpawnEnvironment();
            levelRepresentation.SpawnInteractiveObjects();
            levelRepresentation.SpawnBlocks();
            SceneVisibilityManager.instance.DisablePicking(levelRepresentation.LevelTransform.gameObject, true);

            PrepareForBlocksMovement();
        }

        private void PrepareForBlocksMovement()
        {
            LevelBlockBehavior[] levelBlockBehaviors = levelRepresentation.LevelTransform.GetComponentsInChildren<LevelBlockBehavior>();
            selectedBlockMovementBehaviourIndex = -1;
            selectedBlock = null;
            blockMovementData = new List<BlockMovementData>();
            multiselectionList = new List<BlockMovementData>();

            for (int i = 0; i < levelBlockBehaviors.Length; i++)
            {
                blockMovementData.Add(new BlockMovementData(levelBlockBehaviors[i], GetVector2IntPosition(levelBlockBehaviors[i].transform.position)));
            }

            movementManager = new BlockMovementManager();
            movementManager.SetLevelRepresentation(levelRepresentation);
            editorPositions = new List<Vector2Int>();

            for (int i = 0;i < levelData.LevelElements.Length; i++)
            {
                if ((levelData.LevelElements[i].Type == ElementType.Block) || (levelData.LevelElements[i].Type == ElementType.InnerTile))
                {
                    editorPositions.Add(levelData.LevelElements[i].Position);
                }
            }

            levelPreviewInitialized = true;
        }

        public void SelectBlock(Vector2Int index)
        {
            for (int i = 0; i < blockMovementData.Count; i++)
            {
                if(blockMovementData[i].recordedPosition + blockMovementData[i].pivotPoint == index)
                {
                    selectedBlockMovementBehaviourIndex = i;
                    selectedBlock = blockMovementData[i];
                    movementManager.Enable(selectedBlock.levelBlock);
                    handleCreateEffectEditor?.Invoke(selectedBlock.recordedPosition + selectedBlock.pivotPoint);
                    return;
                }
            }
        }

        private void DuringSceneGui(SceneView view)
        {
            if (!levelPreviewInitialized)
            {
                return;
            }

            if (EditorSceneManager.GetActiveScene().name != "Level Editor")
            {
                Unsubscribe();
                return;
            }


            if(selectedBlockMovementBehaviourIndex != (-1))
            {
                HandleSelectionMouseEvents();
                DrawSelectionHandlesMenu();
                DrawSelectionFigureHandles();
            }

            backupHandlesColor = Handles.color;
            DrawFieldButtons();
            Handles.color = backupHandlesColor;

            if (multiselectionList.Count > 0)
            {
                HandleMultiSelectionMouseEvents();
                DrawMultiSelectionHandlesMenu();
                DrawMultiSelectionFigureHandles();
            }
        }



        private void HandleMultiSelectionMouseEvents()
        {
            if ((Event.current.isMouse) && (Event.current.type == EventType.MouseUp))
            {
                if (Event.current.button == 1)
                {
                    multiselectionList.Clear();
                }
            }
        }

        private void HandleSelectionMouseEvents()
        {
            if ((Event.current.isMouse) && (Event.current.type == EventType.MouseUp))
            {
                if (Event.current.button == 0)
                {
                    SaveSelection();
                }
                else
                {
                    CancelSelection();
                }
            }
        }

        private void SpawnBlockMenu(object userData)
        {
            BlockType blockType = (BlockType)userData;
            BlockData blockData = null;

            for (int i = 0; i < blocksVisuals.Blocks.Length; i++)
            {
                if (blocksVisuals.Blocks[i].Type == blockType)
                {
                    blockData = blocksVisuals.Blocks[i];
                    break;
                }
            }

            Vector2Int[] data = { blockSpawnPosition };

            handleBlockSpawnCallback?.Invoke(blockSpawnPosition, data, blockType);
        }

        private void DrawFieldButtons()
        {
            for (int posIndex = 0; posIndex < editorPositions.Count; posIndex++)
            {
                if (selectedBlockMovementBehaviourIndex != (-1))
                {
                    Vector3Int currentPoint = new Vector3Int(editorPositions[posIndex].x, 0, editorPositions[posIndex].y);
                    bool skipCell = false;

                    for (int i = 0; i < selectedBlock.points.Length; i++)
                    {
                        if (currentPoint.Equals(selectedBlock.points[i] + new Vector3Int(selectedBlock.recordedPosition.x, 0, selectedBlock.recordedPosition.y)))
                        {
                            skipCell = true;
                            break;
                        }
                    }

                    if (skipCell)
                    {
                        continue;
                    }
                }

                bool isBlockTile = false;
                Vector3 positionVector = new Vector3(editorPositions[posIndex].x, handlesHeightForGround, editorPositions[posIndex].y);

                for (int i = 0; (i < blockMovementData.Count) && (!isBlockTile); i++)
                {
                    for (int j = 0; (j < blockMovementData[i].points.Length) && (!isBlockTile); j++)
                    {
                        if ((editorPositions[posIndex].x == blockMovementData[i].points[j].x + blockMovementData[i].recordedPosition.x) && (editorPositions[posIndex].y == blockMovementData[i].points[j].z + blockMovementData[i].recordedPosition.y))
                        {
                            isBlockTile = true;
                            positionVector = positionVector.SetY(handlesHeightForBlock);
                        }
                    }
                }

                if (GUIUtility.GetControlID(FocusType.Passive) == HandleUtility.nearestControl)
                {
                    Handles.color = Color.yellow;
                }
                else
                {
                    Handles.color = invisibleColor;
                }

                if (Handles.Button(positionVector, Quaternion.LookRotation(Vector3.up), 0.5f, 0.5f, Handles.RectangleHandleCap))
                {
                    FieldButtonClicked(editorPositions[posIndex].x, editorPositions[posIndex].y);
                }
            }
        }

        private void FieldButtonClicked(int x, int z)
        {
            //Handle click on existing block
            Vector3Int clickedPosition = new Vector3Int(x, 0, z);

            for (int i = 0; i < blockMovementData.Count; i++)
            {
                for (int j = 0; j < blockMovementData[i].points.Length; j++)
                {
                    if (Vector3Int.RoundToInt(blockMovementData[i].position + blockMovementData[i].points[j]) == clickedPosition)
                    {
                        if (Event.current.shift) // multiselection
                        {
                            if (selectedBlockMovementBehaviourIndex != (-1))
                            {
                                multiselectionList.Clear();
                                multiselectionList.Add(selectedBlock);
                                CancelSelection();
                            }

                            if (multiselectionList.Contains(blockMovementData[i]))
                            {
                                multiselectionList.Remove(blockMovementData[i]);
                            }
                            else
                            {
                                multiselectionList.Add(blockMovementData[i]);
                            }
                        }
                        else
                        {
                            if (selectedBlockMovementBehaviourIndex != (-1))
                            {
                                CancelSelection();
                            }
                                
                            selectedBlock = blockMovementData[i];
                            selectedBlockMovementBehaviourIndex = i;
                            movementManager.Enable(selectedBlock.levelBlock);
                            handleCreateEffectEditor?.Invoke(selectedBlock.recordedPosition + selectedBlock.pivotPoint);
                        }

                        return;
                    }
                }
            }

            if (selectedBlockMovementBehaviourIndex != (-1))
            {
                CancelSelection();
                return;
            }

            if (multiselectionList.Count > 0)
            {
                return;
            }

            //Handle click on empty space
            List<LevelFigure> figures = new List<LevelFigure>();
            List<BlockType> types = new List<BlockType>();
            LevelFigure tempBlockFigure;

            for (int j = 0; j < blocksVisuals.Blocks.Length; j++)
            {
                tempBlockFigure = blocksVisuals.Blocks[j].Prefab.GetComponent<LevelBlockBehavior>().Figure;
                //add everything for now
                figures.Add(tempBlockFigure);
                types.Add(blocksVisuals.Blocks[j].Type);
            }


            blockSpawnPosition = new Vector2Int(x, z);
            handleCreateFigureSelectionPopup?.Invoke(new Vector2Int(x, z), figures.ToArray(), types.ToArray(), SpawnBlockMenu);
        }

        private void DrawMultiSelectionHandlesMenu()
        {
            Handles.BeginGUI();
            GUILayout.BeginArea(new Rect(100, 10, 300, 200), "Multiselection Handles menu", GUI.skin.window);
            GUILayout.Label("Blocks selected: " + multiselectionList.Count);

            if(GUILayout.Button("Cancel selection"))
            {
                multiselectionList.Clear();
            }

            if(GUILayout.Button("Create image", GUILayout.Height(EditorGUIUtility.singleLineHeight * 2)))
            {
                Vector2Int[] positionIds = new Vector2Int[multiselectionList.Count];
                Vector2Int[] offsets = new Vector2Int[multiselectionList.Count];
                Vector2Int minElement = multiselectionList[0].recordedPosition + multiselectionList[0].pivotPoint;
                Vector2Int maxElement = multiselectionList[0].recordedPosition + multiselectionList[0].pivotPoint;
                int minElementIndex = 0;
                int x = 0;
                int y = 0;

                for (int i = 0; i < multiselectionList.Count; i++)
                {
                    for (int j = 0; j < multiselectionList[i].points.Length; j++)
                    {
                        x = multiselectionList[i].recordedPosition.x + multiselectionList[i].points[j].x;
                        y = multiselectionList[i].recordedPosition.y + multiselectionList[i].points[j].z;

                        if ((x < minElement.x) || (y < minElement.y))
                        {
                            minElementIndex = i;
                            minElement = new Vector2Int(x, y);
                        }

                        if((x > maxElement.x) || (y > maxElement.y))
                        {
                            maxElement = new Vector2Int(x, y);
                        }
                    }
                }

                if(minElementIndex != 0)
                {
                    BlockMovementData temp = multiselectionList[minElementIndex];
                    multiselectionList.RemoveAt(minElementIndex);
                    multiselectionList.Insert(0, temp);
                }

                Vector2Int size = maxElement - minElement + Vector2Int.one;

                for (int i = 0; i < multiselectionList.Count; i++)
                {
                    positionIds[i] = multiselectionList[i].recordedPosition + multiselectionList[i].pivotPoint;

                    if(i == 0)
                    {
                        offsets[i] = Vector2Int.zero;
                    }
                    else
                    {
                        offsets[i] = (multiselectionList[i].recordedPosition + multiselectionList[i].pivotPoint) - (multiselectionList[0].recordedPosition + multiselectionList[0].pivotPoint);
                    }
                }


                handleCreateImage?.Invoke(positionIds, offsets,size);
                multiselectionList.Clear();
            }

            GUILayout.EndArea();
            Handles.EndGUI();
        }

        private void DrawSelectionHandlesMenu()
        {
            Handles.BeginGUI();

            GUILayout.BeginArea(new Rect(100, 10, 300, 134 + inspectorHeight), "Selection Handles menu", GUI.skin.window);
            GUILayout.Label("Selected #" + (selectedBlockMovementBehaviourIndex + 1));

            if (GUILayout.Button("Cancel selection"))
            {
                CancelSelection();
            }

            if (GUILayout.Button("Delete block") || ((Event.current.type == EventType.KeyUp) && (Event.current.keyCode == KeyCode.Delete)))
            {
                if (effectEditor.showImageFields)
                {

                    int result = EditorUtility.DisplayDialogComplex("Warning", "You’re about to delete the block that is linked to an image.", "Delete This Block", "Cancel", "Delete Image Blocks");

                    if (result != 1)
                    {
                        Vector2Int pos = selectedBlock.recordedPosition + selectedBlock.pivotPoint;
                        CancelSelection();

                        if (result == 0)
                        {
                            handleBlockDeleteCallback?.Invoke(pos, false);
                        }
                        else
                        {
                            handleBlockDeleteCallback?.Invoke(pos, true);
                        }

                        GUIUtility.ExitGUI();
                    }
                }
                else
                {
                    Vector2Int pos = selectedBlock.recordedPosition + selectedBlock.pivotPoint;
                    CancelSelection();
                    handleBlockDeleteCallback?.Invoke(pos, false);
                }
            }


            isMovementRestricted = EditorGUILayout.ToggleLeft("Is movement restricted", isMovementRestricted);

            if (handlesEditor == null)
            {
                if(selectedBlock == null)
                {
                    CancelSelection();
                }
                else
                {
                    handleCreateEffectEditor?.Invoke(selectedBlock.recordedPosition + selectedBlock.pivotPoint);
                }
            }
            else
            {
                EditorGUI.BeginChangeCheck();
                EditorGUILayout.BeginVertical();
                handlesEditor.OnInspectorGUI();
                EditorGUILayout.EndVertical();

                if (Event.current.type == EventType.Repaint)
                {
                    inspectorHeight = Mathf.CeilToInt(GUILayoutUtility.GetLastRect().height);
                }

                if (EditorGUI.EndChangeCheck())
                {
                    handleUpdateEffectData?.Invoke(selectedBlock.recordedPosition + selectedBlock.pivotPoint);
                }
            }


            GUILayout.EndArea();
            Handles.EndGUI();
        }



        private void CancelSelection()
        {
            if(selectedBlock != null)
            {
                selectedBlock.currentPosition = selectedBlock.recordedPosition;
                selectedBlock.UpdatePosition();
                movementManager.ReleaseObject();
            }

            selectedBlock = null;
            selectedBlockMovementBehaviourIndex = -1;
        }

        private void SaveSelection()
        {
            if (isMovementRestricted)
            {
                movementManager.ReleaseObject();
                selectedBlock.currentPosition = GetVector2IntPosition(selectedBlock.levelBlock.transform.position);
                selectedBlock.UpdatePosition();
                movementManager.Enable(selectedBlock.levelBlock);
                handleBlockChangeCallback?.Invoke(selectedBlock.recordedPosition + selectedBlock.pivotPoint, selectedBlock.currentPosition + selectedBlock.pivotPoint);
                selectedBlock.recordedPosition = selectedBlock.currentPosition;
            }
            else
            {
                selectedBlock.currentPosition = GetVector2IntPosition(selectedBlock.levelBlock.transform.position);
                selectedBlock.UpdatePosition();
                Vector2Int cur = selectedBlock.currentPosition;
                Vector2Int size = levelData.Size;

                if((cur.x >= 0) && (cur.y >= 0) && (cur.x < size.x) && (cur.y < size.y))
                {
                    handleBlockChangeCallback?.Invoke(selectedBlock.recordedPosition + selectedBlock.pivotPoint, selectedBlock.currentPosition + selectedBlock.pivotPoint);
                    selectedBlock.recordedPosition = selectedBlock.currentPosition;
                }
            }
        }

        private void DrawSelectionFigureHandles()
        {
            //handle cancel selection button
            if(selectedBlock == null)
            {
                return;
            }

            for (int i = 0; i < selectedBlock.points.Length; i++)
            {
                Vector3 newPosition = Handles.Slider2D(
                    selectedBlock.levelBlock.transform.position + selectedBlock.points[i] + Vector3.up,
                    Vector3.up,
                    Vector3.right,
                    Vector3.forward,
                    0.5f,
                    Handles.RectangleHandleCap,
                    0f);

                if(!Mathf.Approximately(Vector3.Distance(selectedBlock.levelBlock.transform.position + selectedBlock.points[i] + Vector3.up,newPosition), 0))
                {
                    if (isMovementRestricted)
                    {
                        movementManager.MoveToPosition(newPosition - selectedBlock.points[i]);
                    }
                    else
                    {
                        selectedBlock.levelBlock.transform.position = newPosition - selectedBlock.points[i];
                    }
                    
                }
            }
        }

        private void DrawMultiSelectionFigureHandles()
        {
            //handle cancel selection button
            if (multiselectionList.Count == 0)
            {
                return;
            }

            backupHandlesColor = Handles.color;
            Handles.color = Color.yellow;

            for (int j = 0; j < multiselectionList.Count; j++)
            {
                Vector3 pivotPoint = new Vector3(multiselectionList[j].recordedPosition.x + multiselectionList[j].pivotPoint.x, 1.04f, multiselectionList[j].recordedPosition.y + multiselectionList[j].pivotPoint.y);
                Handles.Label(pivotPoint, "Element #" + (j + 1), multiselectionLabelStyle);

                for (int i = 0; i < multiselectionList[j].points.Length; i++)
                {
                    Handles.DrawWireCube(multiselectionList[j].levelBlock.transform.position + multiselectionList[j].points[i] + new Vector3(0,0.5f,0), new Vector3(1,1.1f,1));
                }
            }

            Handles.color = backupHandlesColor;
        }

        private void OnDestroy()
        {
            Unsubscribe();
        }

        public void Unsubscribe()
        {
            isInitiazed = false;
            levelPreviewInitialized = false;
            SceneView.duringSceneGui -= DuringSceneGui;
        }

        private Vector2Int GetVector2IntPosition(Vector3 position)
        {
            return new Vector2Int(Mathf.RoundToInt(position.x), Mathf.RoundToInt(position.z));
        }

        private class BlockMovementData
        {
            public LevelBlockBehavior levelBlock;
            public Transform blockTransform;
            public Vector2Int recordedPosition;
            public Vector2Int currentPosition;
            public Vector2Int pivotPoint;
            public Vector3Int[] points;

            public Vector3 position => new Vector3(currentPosition.x, levelBlock.transform.position.y, currentPosition.y);


            public BlockMovementData(LevelBlockBehavior levelBlock, Vector2Int recordedPosition)
            {
                this.levelBlock = levelBlock;
                blockTransform = levelBlock.transform; 
                pivotPoint = levelBlock.Figure.PivotPoint;
                this.recordedPosition = recordedPosition;
                this.currentPosition = recordedPosition;

                List<Vector3Int> list = new List<Vector3Int>();
                int index = 0;

                for (int y = 0; y < levelBlock.Figure.Size.y; y++)
                {
                    for (int x = 0; x < levelBlock.Figure.Size.x; x++)
                    {
                        if (levelBlock.Figure.Points[index].IsFilled)
                        {
                            list.Add(new Vector3Int(x, 0, y));
                        }

                        index++;
                    }
                }

                points = list.ToArray();
            }

            public void UpdatePosition()
            {
                blockTransform.position = new Vector3(currentPosition.x, 0, currentPosition.y);
            }
        }


#endif
        }
    }
