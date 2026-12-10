#pragma warning disable 649

using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEditorInternal;


namespace Watermelon
{
    public class LevelEditorWindow : LevelEditorBase
    {

        private const string GAME_SCENE_PATH = "Assets/Project Files/Game/Scenes/Game.unity";
        private const string EDITOR_SCENE_PATH = "Assets/Project Files/Game/Scenes/Level Editor.unity";
        private static string EDITOR_SCENE_NAME = "Level Editor";

        //used variables
        private const string LEVELS_PROPERTY_NAME = "levels";
        private const string CELLS_PROPERTY_NAME = "cells";
        private const string EDITOR_COLORS_DATA_PROPERTY_NAME = "editorColorData";
        private const string DEFAULT_LEVEL_IMAGE_PROPERTY_NAME = "defaultLevelImage";
        private const string TYPE_PROPERTY_NAME = "type";
        private const string COLOR_PROPERTY_NAME = "color";
        private const string TEXTURE_PROPERTY_NAME = "texture";

        private SerializedProperty levelsSerializedProperty;
        private SerializedProperty cellsSerializedProperty;
        private SerializedProperty editorColorsDataSerializedProperty;
        private SerializedProperty defaultLevelImageSerializedProperty;
        private LevelRepresentation selectedLevelRepresentation;
        private bool needUpdateLevelPreview;
        private LevelsHandler levelsHandler;
        private CellTypesHandler cellTypeHandler;
        private CellTypesHandler gateColorHandler;

        //sidebar
        private const int SIDEBAR_WIDTH = 320;
        //PlayerPrefs
        private const string PREFS_LEVEL = "editor_level_index";
        private const string PREFS_WIDTH = "editor_sidebar_width";
        private const string PREFS_MIN_ELEMENT_SIZE = "editor_min_grid_cell_size";

        //instructions
        private const string LEVEL_INSTRUCTION = "Draw environment using buttons on the bottom left. Left click on canvas to draw.";
        private const string RIGHT_CLICK_INSTRUCTION = "Spawn block by clickin on the empty cell in the Scene view. Select and move blocks by left clicking them";
        private const int INFO_HEIGH = 122; //found out using Debug.Log(infoRect) on worst case scenario
        private const string LEVEL_PASSED_VALIDATION = "Level passed validation.";
        private const string OPEN_GAME_SCENE_LABEL = "Open \"Game\" scene";
        private const string LOAD_LEVEL_BY_HASH = "Load level by hash";
        private const string TEST_LEVEL = "Test Level";
        private Rect infoRect;

        //level drawing
        private Rect drawRect;
        private float xSize;
        private float ySize;
        private float elementSize;
        private Event currentEvent;
        private Vector2 elementUnderMouseIndex;
        private Vector2Int elementPosition;
        private int invertedY;
        private float buttonRectX;
        private float buttonRectY;
        private Rect buttonRect;
        private BlockEffectType tempBlockEffect;
        private readonly Color GRID_COLOR = new Color(0.4f, 0.4f, 0.4f);

        private Rect separatorRect;
        private bool separatorIsDragged;
        private int currentSideBarWidth;
        private bool lastActiveLevelOpened;
        private List<Vector2Int> positions;
        private SerializedProperty tempCellProperty;
        private SerializedProperty tempImageProperty;
        private Vector2Int tempCellPosition;
        private TabHandler tabHandler;
        private Texture2D tempTexture;

        //cellTypeButton
        private ElementType[] cellTypeButtons = { ElementType.Empty, ElementType.InnerTile, ElementType.Border, ElementType.Obstacle, ElementType.InteractableObject};
        private GUIStyle cellTypeLabelStyle;
        private Rect cellTypeButtonsDrawRect;
        private int cellTypeButtonWidth;
        private int cellTypeButtonTextHeight;
        private int cellTypeButtonOffset;
        private int buttonsPerRow;
        private int rows;
        private float currentX;
        private float currentY;
        private Rect labelRect;
        private Rect textureRect;
        private List<FigureRepresentation> figureRepresentations;
        private Dictionary<Vector2Int, int> figuresDictionary;
        private Rect lineRect;
        private Vector2Int selectedBlockPosition;
        private SerializedProperty selectedBlockProperty;
        private bool isBlockSelected;
        private int minGridCellSize;
        private MonoBehaviorInspector selectedBlockCustomInspector;
        private bool needToSelectLevelBlock;
        private Vector2Int levelBlockPosition;
        private bool tempDrawBlockEffectLabel;
        private string tempBlockEffectLabel;
        private MonoBehaviorInspector effectEditor;
        private Vector2Int effectEditorPosition;
        private string selectedBlockLabel;

        public bool IsBlockSelected
        {
            get => isBlockSelected; set
            {
                isBlockSelected = value;
                HandleSelectedBlockEditor();
            }
        }



        private void HandleSelectedBlockEditor()
        {
            if (IsBlockSelected)
            {
                if (selectedBlockCustomInspector != null)
                {
                    DestroyImmediate(selectedBlockCustomInspector);
                }

                EditorSceneController.Instance.SelectedBlockEditor.Data = (LevelElementData)selectedBlockProperty.boxedValue;
                selectedBlockCustomInspector = (MonoBehaviorInspector)Editor.CreateEditor(EditorSceneController.Instance.SelectedBlockEditor, typeof(MonoBehaviorInspector));
            }
            else
            {
                selectedBlockPosition = new Vector2Int(-1, -1);

                if (selectedBlockCustomInspector != null)
                {
                    DestroyImmediate(selectedBlockCustomInspector);
                }
            }
        }

        protected override WindowConfiguration SetUpWindowConfiguration(WindowConfiguration.Builder builder)
        {
            return builder.SetWindowMinSize(new Vector2(700, 500)).Build();
        }

        protected override Type GetLevelsDatabaseType()
        {
            return typeof(LevelDatabase);
        }

        public override Type GetLevelType()
        {
            return typeof(LevelData);
        }

        protected override void ReadLevelDatabaseFields()
        {
            levelsSerializedProperty = levelsDatabaseSerializedObject.FindProperty(LEVELS_PROPERTY_NAME);
            cellsSerializedProperty = levelsDatabaseSerializedObject.FindProperty(CELLS_PROPERTY_NAME);
            editorColorsDataSerializedProperty = levelsDatabaseSerializedObject.FindProperty(EDITOR_COLORS_DATA_PROPERTY_NAME);
            defaultLevelImageSerializedProperty = levelsDatabaseSerializedObject.FindProperty(DEFAULT_LEVEL_IMAGE_PROPERTY_NAME);
        }

        protected override void InitializeVariables()
        {
            HandleCellsInitialization();
            tabHandler = new TabHandler();
            tabHandler.AddTab(new TabHandler.Tab("Levels", DisplayLevelsTab));
            tabHandler.AddTab(new TabHandler.Tab("Editor", DisplayEditorTab));
            currentSideBarWidth = PlayerPrefs.GetInt(PREFS_WIDTH, SIDEBAR_WIDTH);
            positions = new List<Vector2Int>();
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
            AssemblyReloadEvents.beforeAssemblyReload += UnloadEditor;
            minGridCellSize = PlayerPrefs.GetInt(PREFS_MIN_ELEMENT_SIZE, 18);
        }

        private void OnPlayModeStateChanged(PlayModeStateChange change)
        {
            if (EditorSceneManager.GetActiveScene().name != EDITOR_SCENE_NAME)
            {
                return;
            }

            if (change != PlayModeStateChange.ExitingEditMode)
            {
                return;
            }

            if (levelsHandler.SelectedLevelIndex == -1)
            {
                OpenScene(GAME_SCENE_PATH);
            }
            else
            {
                TestLevel();
            }
        }


        private void HandleCellsInitialization()
        {
            cellTypeHandler = new CellTypesHandler();
            gateColorHandler = new CellTypesHandler();

            //some validation
            string[] names = Enum.GetNames(typeof(ElementType));
            cellsSerializedProperty.arraySize = names.Length;
            Color color;

            for (int i = 0; i < cellsSerializedProperty.arraySize; i++)
            {
                cellsSerializedProperty.GetArrayElementAtIndex(i).FindPropertyRelative(TYPE_PROPERTY_NAME).intValue = i;
                color = cellsSerializedProperty.GetArrayElementAtIndex(i).FindPropertyRelative(COLOR_PROPERTY_NAME).colorValue;
                cellTypeHandler.AddCellType(new CellTypesHandler.CellType(i, names[i], color));
            }

            cellTypeHandler.GetCellType((int)ElementType.Block).extraPropsEnabled = true;
            cellTypeHandler.GetCellType((int)ElementType.InteractableObject).label = "Interractable";

            //more validation
            names = Enum.GetNames(typeof(BlockColor));
            editorColorsDataSerializedProperty.arraySize = names.Length;

            for (int i = 0; i < editorColorsDataSerializedProperty.arraySize; i++)
            {
                editorColorsDataSerializedProperty.GetArrayElementAtIndex(i).FindPropertyRelative(TYPE_PROPERTY_NAME).intValue = i;
                color = editorColorsDataSerializedProperty.GetArrayElementAtIndex(i).FindPropertyRelative(COLOR_PROPERTY_NAME).colorValue;
                gateColorHandler.AddCellType(new CellTypesHandler.CellType(i, names[i], color));
            }

            names = Enum.GetNames(typeof(BlockType));
            cellTypeHandler.AddExtraProp(new CellTypesHandler.ExtraProp(0, names[0], false));

            for (int i = 1; i < names.Length; i++)
            {
                cellTypeHandler.AddExtraProp(new CellTypesHandler.ExtraProp(i, names[i]));
            }

            BlocksVisualsData blocksVisualsData = EditorUtils.GetAsset<BlocksVisualsData>();
            figureRepresentations = new List<FigureRepresentation>();
            figuresDictionary = new Dictionary<Vector2Int, int>();

            if (blocksVisualsData == null)
            {
                Debug.LogError("BlocksVisualsData not found");
                return;
            }

            for (int i = 0; i < blocksVisualsData.Blocks.Length; i++)
            {
                figureRepresentations.Add(new FigureRepresentation(blocksVisualsData.Blocks[i].Prefab.GetComponent<LevelBlockBehavior>().Figure));
            }

        }

        private Texture2D GetTexture(int value)
        {
            return cellsSerializedProperty.GetArrayElementAtIndex(value).FindPropertyRelative(TEXTURE_PROPERTY_NAME).objectReferenceValue as Texture2D;
        }

        private void OpenLastActiveLevel()
        {
            if (!lastActiveLevelOpened)
            {
                if ((levelsSerializedProperty.arraySize > 0) && PlayerPrefs.HasKey(PREFS_LEVEL))
                {
                    int levelIndex = Mathf.Clamp(PlayerPrefs.GetInt(PREFS_LEVEL, 0), 0, levelsSerializedProperty.arraySize - 1);
                    levelsHandler.CustomList.SelectedIndex = levelIndex;
                    levelsHandler.OpenLevel(levelIndex);
                }

                lastActiveLevelOpened = true;
            }
        }


        protected override void Styles()
        {
            if (cellTypeHandler != null)
            {
                cellTypeHandler.SetDefaultLabelStyle();
            }

            if (gateColorHandler != null)
            {
                gateColorHandler.SetDefaultLabelStyle();
            }

            if (tabHandler != null)
            {
                tabHandler.SetDefaultToolbarStyle();
            }

            if (levelsDatabase != null)
            {
                levelsHandler = new LevelsHandler(levelsDatabaseSerializedObject, levelsSerializedProperty);
            }

            cellTypeLabelStyle = new GUIStyle(EditorCustomStyles.labelSmallBold);
            cellTypeLabelStyle.alignment = TextAnchor.MiddleCenter;


        }

        public override void OpenLevel(UnityEngine.Object levelObject, int index)
        {
            PlayerPrefs.SetInt(PREFS_LEVEL, index);
            PlayerPrefs.Save();
            AssetDatabase.SaveAssets();
            IsBlockSelected = false;
            selectedLevelRepresentation = new LevelRepresentation(levelObject);
            selectedLevelRepresentation.SetUpReordableList(ReloadLevelPreview);
            needUpdateLevelPreview = true;
            EditorSceneController.Instance.SetUpCamera();
        }

        public override string GetLevelLabel(UnityEngine.Object levelObject, int index)
        {
            return new LevelRepresentation(levelObject).GetLevelLabel(index, stringBuilder);
        }

        public override void ClearLevel(UnityEngine.Object levelObject)
        {
            new LevelRepresentation(levelObject).Clear();
        }
        public override void LogErrorsForGlobalValidation(UnityEngine.Object levelObject, int index)
        {
            LevelRepresentation level = new LevelRepresentation(levelObject);
            level.ValidateLevel();

            if (!level.IsLevelCorrect)
            {
                Debug.Log("Logging validation errors for level #" + (index + 1) + " :");

                foreach (string error in level.errorLabels)
                {
                    Debug.LogWarning(error);
                }
            }
            else
            {
                Debug.Log($"Level # {(index + 1)} passed validation.");
            }
        }

        protected override void DrawContent()
        {
            if (EditorSceneManager.GetActiveScene().name != EDITOR_SCENE_NAME)
            {
                DrawOpenEditorScene();
                return;
            }

            tabHandler.DisplayTab();
        }

        private void DrawOpenEditorScene()
        {
            EditorGUILayout.BeginVertical();
            EditorGUILayout.HelpBox(EDITOR_SCENE_NAME + " scene required for level editor.", MessageType.Error, true);

            if (GUILayout.Button("Open \"" + EDITOR_SCENE_NAME + "\" scene"))
            {
                OpenScene(EDITOR_SCENE_PATH);
            }

            EditorGUILayout.EndVertical();
        }

        private void DisplayLevelsTab()
        {
            EditorGUILayout.BeginVertical();
            EditorGUILayout.Space();
            EditorGUILayout.BeginHorizontal();
            DisplayListArea();
            HandleChangingSideBar();
            DisplayMainArea();
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.Space();
            EditorGUILayout.EndVertical();
        }

        private void HandleChangingSideBar()
        {
            separatorRect = EditorGUILayout.BeginHorizontal(GUILayout.MaxWidth(0), GUILayout.ExpandHeight(true));
            EditorGUILayout.EndHorizontal();
            separatorRect.xMin -= GUI.skin.box.margin.right;
            separatorRect.xMax += GUI.skin.box.margin.left;
            EditorGUIUtility.AddCursorRect(separatorRect, MouseCursor.ResizeHorizontal);


            if (separatorRect.Contains(Event.current.mousePosition))
            {
                if (Event.current.type == EventType.MouseDown)
                {
                    separatorIsDragged = true;
                    levelsHandler.IgnoreDragEvents = true;
                    Event.current.Use();
                }
            }

            if (separatorIsDragged)
            {
                if (Event.current.type == EventType.MouseUp)
                {
                    separatorIsDragged = false;
                    levelsHandler.IgnoreDragEvents = false;
                    PlayerPrefs.SetInt(PREFS_WIDTH, currentSideBarWidth);
                    PlayerPrefs.Save();
                    Event.current.Use();
                }
                else if (Event.current.type == EventType.MouseDrag)
                {
                    currentSideBarWidth = Mathf.RoundToInt(Event.current.delta.x) + currentSideBarWidth;
                    Event.current.Use();
                }
            }
        }

        private void DisplayListArea()
        {
            OpenLastActiveLevel();
            EditorGUILayout.BeginVertical(GUILayout.Width(currentSideBarWidth));
            levelsHandler.DisplayReordableList();
            levelsHandler.DrawRenameLevelsButton();

            if (GUILayout.Button(OPEN_GAME_SCENE_LABEL, EditorCustomStyles.button))
            {
                UnloadEditor();
                OpenScene(GAME_SCENE_PATH);
            }

            if (IsBlockSelected)
            {
                DrawSelectedBlock();
            }
            else
            {
                DrawButtons();
            }

            EditorGUILayout.EndVertical();
        }

        private void LoadLevelByHash()
        {
            EditorApplication.delayCall -= LoadLevelByHash;
            LoadByHashModalWindow popupWindow = EditorWindow.GetWindow<LoadByHashModalWindow>();
            popupWindow.SetData(this);
            popupWindow.minSize = new Vector2(300, EditorGUIUtility.singleLineHeight * 2);
            popupWindow.maxSize = new Vector2(Screen.width, EditorGUIUtility.singleLineHeight * 2);
            popupWindow.titleContent = new GUIContent("Load level by hash");
            popupWindow.ShowModalUtility();
        }

        private void UnloadEditor()
        {
            selectedLevelRepresentation = null;

            if(levelsHandler != null)
            {
                levelsHandler.ClearSelection();
            }
            
            lastActiveLevelOpened = false;
            IsBlockSelected = false;
            effectEditorPosition = new Vector2Int(int.MinValue, int.MinValue);

            if (effectEditor != null)
            {
                DestroyImmediate(effectEditor);
            }

            if(EditorSceneController.Instance != null)
            {
                EditorSceneController.Instance.Unsubscribe();
                EditorSceneController.Instance.PrepareForAssemblyReload();
                EditorSceneController.Instance.HandlesEditor = null;
            }
        }

        private void DrawSelectedBlock()
        {
            EditorGUILayout.BeginHorizontal();

            if (GUILayout.Button("X"))
            {
                IsBlockSelected = false;
                EditorGUILayout.EndHorizontal();
                return;
            }

            EditorGUILayout.LabelField(selectedBlockLabel);

            EditorGUILayout.EndHorizontal();

            EditorGUI.BeginChangeCheck();
            SerializedProperty iterator = selectedBlockProperty.Copy();
            selectedBlockCustomInspector.OnInspectorGUI();
            selectedBlockProperty.boxedValue = EditorSceneController.Instance.SelectedBlockEditor.Data;

            if (EditorGUI.EndChangeCheck())
            {
                needUpdateLevelPreview = true;
            }
        }

        private void DrawButtons()
        {
            cellTypeButtonsDrawRect = EditorGUILayout.BeginVertical();
            cellTypeButtonWidth = 64;
            cellTypeButtonTextHeight = 14;
            cellTypeButtonOffset = 8;
            buttonsPerRow = Mathf.FloorToInt(currentSideBarWidth / ((cellTypeButtonWidth + cellTypeButtonOffset) * 1f));
            rows = Mathf.CeilToInt(cellTypeButtons.Length / (buttonsPerRow * 1f));
            currentX = cellTypeButtonsDrawRect.x;
            currentY = cellTypeButtonsDrawRect.y;
            GUILayout.Space(rows * (cellTypeButtonWidth + cellTypeButtonTextHeight + cellTypeButtonOffset));


            for (int i = 0; i < cellTypeButtons.Length; i++)
            {
                if (currentX + cellTypeButtonWidth + cellTypeButtonOffset > cellTypeButtonsDrawRect.x + currentSideBarWidth)
                {
                    currentX = cellTypeButtonsDrawRect.x;
                    currentY += cellTypeButtonWidth + cellTypeButtonTextHeight + cellTypeButtonOffset;

                }

                buttonRect = new Rect(currentX, currentY, cellTypeButtonWidth, cellTypeButtonWidth + cellTypeButtonTextHeight);
                currentX += cellTypeButtonOffset + cellTypeButtonWidth;

                CellTypesHandler.CellType cellType = cellTypeHandler.GetCellType((int)cellTypeButtons[i]);
                Texture texture = GetTexture(cellType.value);


                if (cellType.value == cellTypeHandler.selectedCellTypeValue)
                {
                    GUI.DrawTexture(buttonRect, Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0, Color.white, 2, 0);
                }
                else
                {
                    GUI.DrawTexture(buttonRect, Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0, Color.gray, 2, 0);
                }

                labelRect = new Rect(buttonRect);
                labelRect.yMin = labelRect.yMax - cellTypeButtonTextHeight - 2f;

                if (texture != null)
                {
                    textureRect = new Rect(buttonRect);
                    textureRect.yMax -= cellTypeButtonTextHeight - 2f;
                    textureRect.xMax -= 2f;
                    textureRect.xMin += 2f;
                    textureRect.yMin += 2f;
                    GUI.DrawTexture(textureRect, texture);
                }

                GUI.Label(labelRect, cellType.label, cellTypeLabelStyle);

                if (GUI.Button(buttonRect, GUIContent.none, GUIStyle.none))
                {
                    cellTypeHandler.selectedCellTypeValue = cellType.value;
                }
            }

            EditorGUILayout.EndVertical();
        }

        private void DisplayMainArea()
        {

            if (levelsHandler.SelectedLevelIndex == -1)
            {
                return;
            }

            EditorGUILayout.BeginVertical(GUI.skin.box);

            if (IsPropertyChanged(levelsHandler.SelectedLevelProperty, new GUIContent("File")))
            {
                IsBlockSelected = false;
                levelsHandler.ReopenLevel();
            }

            if (selectedLevelRepresentation.NullLevel)
            {
                EditorGUILayout.EndVertical();
                return;
            }

            EditorGUI.BeginChangeCheck();
            selectedLevelRepresentation.DisplayImageList();

            if (EditorGUI.EndChangeCheck())
            {
                ReloadLevelPreview();
            }

            DisplayLevelSettings();

            if (IsPropertyChanged(selectedLevelRepresentation.sizeProperty))
            {
                IsBlockSelected = false;
                selectedLevelRepresentation.HandleSizePropertyChange();
                needUpdateLevelPreview = true;
            }

            DrawLevel();

            levelsHandler.UpdateCurrentLevelLabel(selectedLevelRepresentation.GetLevelLabel(levelsHandler.SelectedLevelIndex, stringBuilder));
            selectedLevelRepresentation.ApplyChanges();


            if (needUpdateLevelPreview)
            {
                needUpdateLevelPreview = false;
                LoadLevelPreview();
            }

            DrawTipsAndWarnings();

            EditorGUILayout.BeginHorizontal();

            if (GUILayout.Button(LOAD_LEVEL_BY_HASH, EditorCustomStyles.button, GUILayout.Height(30f)))
            {
                EditorApplication.delayCall += LoadLevelByHash;
            }

            GUILayout.FlexibleSpace();

            if (GUILayout.Button("Get Level Hash", GUILayout.Width(EditorGUIUtility.labelWidth), GUILayout.Height(30f)))
            {
                LevelData levelData = levelsHandler.SelectedLevelProperty.objectReferenceValue as LevelData;
                if (levelData != null)
                {
                    Debug.Log("Level Hash copied to clipboard");

                    EditorGUIUtility.systemCopyBuffer = levelData.GetCompressedLevelString();
                }
            }

            if (GUILayout.Button(TEST_LEVEL, GUILayout.Width(EditorGUIUtility.labelWidth), GUILayout.Height(30f)))
            {
                TestLevel();
            }

            EditorGUILayout.EndHorizontal();

            EditorGUILayout.EndVertical();
        }

        private void ReloadLevelPreview()
        {
            IsBlockSelected = false;
            needUpdateLevelPreview = true;
        }

        private void DisplayLevelSettings()
        {
            selectedLevelRepresentation.DisplayProperties();
            selectedLevelRepresentation.ApplyChanges();
        }


        private void TestLevel()
        {
            EditorSceneController.Instance.Unsubscribe();
            ActiveSession.SetEditorLevelIndex(levelsHandler.SelectedLevelIndex);
            UnloadEditor();
            OpenScene(GAME_SCENE_PATH);
            EditorApplication.isPlaying = true;

        }

        private void LoadLevelPreview()
        {
            LevelData levelData = levelsHandler.SelectedLevelProperty.objectReferenceValue as LevelData;
            EditorSceneController.Instance.LoadLevel(levelData, HandleBlockChange, HandleBlockSpawn, HandleBlockDelete, HandleDisplayWindow, HandleCreateEffectEditor, HandleUpdateEffectData, HandleCreateImage);

            if (needToSelectLevelBlock)
            {
                needToSelectLevelBlock = false;
                EditorSceneController.Instance.SelectBlock(levelBlockPosition);
            }
        }

        

        public void HandleCreateEffectEditor(Vector2Int oldPosition)
        {
            if (effectEditorPosition == oldPosition)
            {
                return;
            }

            if (effectEditor != null)
            {
                DestroyImmediate(effectEditor);
            }

            effectEditorPosition = oldPosition;
            SerializedProperty oldProperty = selectedLevelRepresentation.levelElementsProperty.GetArrayElementAtIndex(selectedLevelRepresentation.GetIndex(oldPosition.x, oldPosition.y));
            SerializedProperty effectsArrayProperty = oldProperty.FindPropertyRelative(LevelRepresentation.BLOCK_EFFECTS_PROPERTY_NAME);
            BlockEffectData[] data = new BlockEffectData[effectsArrayProperty.arraySize];

            for (int i = 0; i < data.Length; i++)
            {
                data[i] = (BlockEffectData)effectsArrayProperty.GetArrayElementAtIndex(i).boxedValue;
            }

            EditorSceneController.Instance.EffectEditor.data = data;


            int imageID = oldProperty.FindPropertyRelative(LevelRepresentation.BLOCK_IMAGE_ID_PROPERTY_NAME).intValue;
            int imagePartID = oldProperty.FindPropertyRelative(LevelRepresentation.BLOCK_IMAGE_PART_ID_PROPERTY_NAME).intValue;

            if (imageID != -1 && imagePartID != -1)
            {
                SerializedProperty imageProperty = selectedLevelRepresentation.imagesProperty.GetArrayElementAtIndex(imageID);
                BlockColor blockColor = (BlockColor)imageProperty.FindPropertyRelative(LevelRepresentation.IMAGE_COLOR_PROPERTY_NAME).intValue;
                Sprite sprite = imageProperty.FindPropertyRelative(LevelRepresentation.IMAGE_SPRITE_PROPERTY_NAME).objectReferenceValue as Sprite;
                EditorSceneController.Instance.EffectEditor.ShowImageFields = true;
                EditorSceneController.Instance.EffectEditor.sprite = sprite;
                EditorSceneController.Instance.EffectEditor.color = blockColor;
            }
            else
            {
                EditorSceneController.Instance.EffectEditor.ShowImageFields = false;
            }

            effectEditor = (MonoBehaviorInspector)Editor.CreateEditor(EditorSceneController.Instance.EffectEditor, typeof(MonoBehaviorInspector));
            effectEditor.SetScriptFieldState(false);
            EditorSceneController.Instance.HandlesEditor = effectEditor;
        }

        public void HandleUpdateEffectData(Vector2Int newPosition)
        {
            effectEditorPosition = newPosition;
            SerializedProperty oldProperty = selectedLevelRepresentation.levelElementsProperty.GetArrayElementAtIndex(selectedLevelRepresentation.GetIndex(newPosition.x, newPosition.y));
            SerializedProperty effectsArrayProperty = oldProperty.FindPropertyRelative(LevelRepresentation.BLOCK_EFFECTS_PROPERTY_NAME);
            effectsArrayProperty.arraySize = EditorSceneController.Instance.EffectEditor.data.Length;

            for (int i = 0; i < effectsArrayProperty.arraySize; i++)
            {
                effectsArrayProperty.GetArrayElementAtIndex(i).boxedValue = EditorSceneController.Instance.EffectEditor.data[i];
            }

            if (EditorSceneController.Instance.EffectEditor.ShowImageFields)
            {
                int imageID = oldProperty.FindPropertyRelative(LevelRepresentation.BLOCK_IMAGE_ID_PROPERTY_NAME).intValue;
                SerializedProperty imageProperty = selectedLevelRepresentation.imagesProperty.GetArrayElementAtIndex(imageID);
                imageProperty.FindPropertyRelative(LevelRepresentation.IMAGE_COLOR_PROPERTY_NAME).intValue = (int)EditorSceneController.Instance.EffectEditor.color;
                imageProperty.FindPropertyRelative(LevelRepresentation.IMAGE_SPRITE_PROPERTY_NAME).objectReferenceValue = EditorSceneController.Instance.EffectEditor.sprite;
            }

            selectedLevelRepresentation.ApplyChanges();
            needUpdateLevelPreview = true;
            levelBlockPosition = newPosition;
            needToSelectLevelBlock = true;
            Repaint();
        }


        public void HandleDisplayWindow(Vector2Int oldPosition, LevelFigure[] figures, BlockType[] types, Action<object> action)
        {
            SerializedProperty oldProperty = selectedLevelRepresentation.levelElementsProperty.GetArrayElementAtIndex(selectedLevelRepresentation.GetIndex(oldPosition.x, oldPosition.y));
            FigureSelectorWindow.CreateWindow(figures, types, Color.gray, action);
        }        

        public void HandleBlockChange(Vector2Int oldPosition, Vector2Int newPosition)
        {
            if (oldPosition == newPosition)
            {
                return;
            }

            if (selectedBlockPosition == oldPosition)
            {
                IsBlockSelected = false;
                Debug.LogWarning("Block unselected to prevent data corruption.");
            }

            SerializedProperty oldProperty = selectedLevelRepresentation.levelElementsProperty.GetArrayElementAtIndex(selectedLevelRepresentation.GetIndex(oldPosition.x, oldPosition.y));
            SerializedProperty newProperty = selectedLevelRepresentation.levelElementsProperty.GetArrayElementAtIndex(selectedLevelRepresentation.GetIndex(newPosition.x, newPosition.y));

            if (newProperty.FindPropertyRelative(LevelRepresentation.TYPE_PROPERTY_NAME).intValue != (int)ElementType.InnerTile)
            {
                Debug.LogWarning("Can place block only on inner tile.");
                needUpdateLevelPreview = true;
                levelBlockPosition = oldPosition;
                needToSelectLevelBlock = true;
                Repaint();
                return;
            }


            newProperty.FindPropertyRelative(LevelRepresentation.BLOCK_IMAGE_ID_PROPERTY_NAME).intValue = oldProperty.FindPropertyRelative(LevelRepresentation.BLOCK_IMAGE_ID_PROPERTY_NAME).intValue;
            newProperty.FindPropertyRelative(LevelRepresentation.BLOCK_IMAGE_PART_ID_PROPERTY_NAME).intValue = oldProperty.FindPropertyRelative(LevelRepresentation.BLOCK_IMAGE_PART_ID_PROPERTY_NAME).intValue;
            newProperty.FindPropertyRelative(LevelRepresentation.BLOCK_TYPE_PROPERTY_NAME).intValue = oldProperty.FindPropertyRelative(LevelRepresentation.BLOCK_TYPE_PROPERTY_NAME).intValue;
            newProperty.FindPropertyRelative(LevelRepresentation.TYPE_PROPERTY_NAME).intValue = oldProperty.FindPropertyRelative(LevelRepresentation.TYPE_PROPERTY_NAME).intValue;
            selectedLevelRepresentation.CopyEffects(oldProperty.FindPropertyRelative(LevelRepresentation.BLOCK_EFFECTS_PROPERTY_NAME), newProperty.FindPropertyRelative(LevelRepresentation.BLOCK_EFFECTS_PROPERTY_NAME));
            oldProperty.FindPropertyRelative(LevelRepresentation.TYPE_PROPERTY_NAME).intValue = (int)ElementType.InnerTile;
            oldProperty.FindPropertyRelative(LevelRepresentation.BLOCK_EFFECTS_PROPERTY_NAME).arraySize = 0;
            oldProperty.FindPropertyRelative(LevelRepresentation.BLOCK_IMAGE_ID_PROPERTY_NAME).intValue = -1;
            oldProperty.FindPropertyRelative(LevelRepresentation.BLOCK_IMAGE_PART_ID_PROPERTY_NAME).intValue = -1;
            selectedLevelRepresentation.ApplyChanges();
            Repaint();
        }

        public void HandleBlockSpawn(Vector2Int oldPosition, Vector2Int[] newPositions, BlockType type)
        {
            SerializedProperty oldProperty = selectedLevelRepresentation.levelElementsProperty.GetArrayElementAtIndex(selectedLevelRepresentation.GetIndex(oldPosition.x, oldPosition.y));
            bool found = false;
            int index;
            Vector2Int newPosition = Vector2Int.zero;

            SerializedProperty newProperty = null;

            for (int i = 0; i < newPositions.Length; i++)
            {
                newPosition = newPositions[i];
                index = selectedLevelRepresentation.GetIndex(newPositions[i].x, newPosition.y);

                if (index == -1)
                {
                    continue;
                }

                newProperty = selectedLevelRepresentation.levelElementsProperty.GetArrayElementAtIndex(index);

                if (newProperty.FindPropertyRelative(LevelRepresentation.TYPE_PROPERTY_NAME).intValue != (int)ElementType.InnerTile)
                {
                    continue;
                }

                found = true;
                break;
            }

            if (!found)
            {
                Debug.LogWarning("Index from 'newPositions' is not inner tile or outside field. Block not spawned.");
                return;
            }

            newProperty.FindPropertyRelative(LevelRepresentation.BLOCK_TYPE_PROPERTY_NAME).intValue = (int)type;
            newProperty.FindPropertyRelative(LevelRepresentation.TYPE_PROPERTY_NAME).intValue = (int)ElementType.Block;
            newProperty.FindPropertyRelative(LevelRepresentation.BLOCK_EFFECTS_PROPERTY_NAME).arraySize = 0;

            selectedLevelRepresentation.ApplyChanges();
            effectEditorPosition = new Vector2Int(-1, -1);
            needUpdateLevelPreview = true;
            levelBlockPosition = newPosition;
            needToSelectLevelBlock = true;
            cellTypeHandler.selectedCellTypeValue = (int)ElementType.InnerTile;
            Repaint();
        }

        public void HandleBlockDelete(Vector2Int oldPosition, bool deleteAll)
        {
            if (selectedBlockPosition == oldPosition)
            {
                IsBlockSelected = false;
                Debug.LogWarning("Block unselected to prevent data corruption.");
            }


            SerializedProperty oldProperty = selectedLevelRepresentation.levelElementsProperty.GetArrayElementAtIndex(selectedLevelRepresentation.GetIndex(oldPosition.x, oldPosition.y));
            int imageIndex = oldProperty.FindPropertyRelative(LevelRepresentation.BLOCK_IMAGE_ID_PROPERTY_NAME).intValue;
            oldProperty.FindPropertyRelative(LevelRepresentation.BLOCK_TYPE_PROPERTY_NAME).intValue = 0;
            oldProperty.FindPropertyRelative(LevelRepresentation.BLOCK_EFFECTS_PROPERTY_NAME).arraySize = 0;
            oldProperty.FindPropertyRelative(LevelRepresentation.BLOCK_IMAGE_ID_PROPERTY_NAME).intValue = -1;
            oldProperty.FindPropertyRelative(LevelRepresentation.BLOCK_IMAGE_PART_ID_PROPERTY_NAME).intValue = -1;
            oldProperty.FindPropertyRelative(LevelRepresentation.TYPE_PROPERTY_NAME).intValue = (int)ElementType.InnerTile;


            if (imageIndex != -1)
            {
                if (deleteAll)
                {
                    selectedLevelRepresentation.DeleteAllBlocksConnectedToImage(imageIndex);
                }

                selectedLevelRepresentation.DeleteImage(imageIndex);
            }


            selectedLevelRepresentation.ApplyChanges();
            needUpdateLevelPreview = true;
            Repaint();
        }

        

        public void HandleCreateImage(Vector2Int[] positionIds, Vector2Int[] offsets, Vector2Int imageSize)
        {
            int imageId = selectedLevelRepresentation.imagesProperty.arraySize;
            selectedLevelRepresentation.imagesProperty.arraySize++;
            SerializedProperty imageProperty = selectedLevelRepresentation.imagesProperty.GetArrayElementAtIndex(imageId);

            //copy default image to fill fields
            imageProperty.boxedValue = defaultLevelImageSerializedProperty.boxedValue;

            //fill image fields
            imageProperty.FindPropertyRelative(LevelRepresentation.IMAGE_COLOR_PROPERTY_NAME).intValue = (int)BlockColor.Purple;
            imageProperty.FindPropertyRelative(LevelRepresentation.SIZE_PROPERTY_NAME).vector2IntValue = imageSize;
            SerializedProperty imagePartsProperty = imageProperty.FindPropertyRelative(LevelRepresentation.IMAGE_PARTS_PROPERTY_NAME);
            imagePartsProperty.arraySize = offsets.Length;

            for (int i = 0; i < offsets.Length; i++)
            {
                imagePartsProperty.GetArrayElementAtIndex(i).FindPropertyRelative(LevelRepresentation.POSITION_PROPERTY_NAME).vector2IntValue = offsets[i];
            }

            //update blocks
            SerializedProperty blockProperty;
            List<int> obsoleteImages = new List<int>();
            int imageIndex;

            for (int i = 0; i < positionIds.Length; i++)
            {
                blockProperty = selectedLevelRepresentation.levelElementsProperty.GetArrayElementAtIndex(selectedLevelRepresentation.GetIndex(positionIds[i].x, positionIds[i].y));
                imageIndex = blockProperty.FindPropertyRelative(LevelRepresentation.BLOCK_IMAGE_ID_PROPERTY_NAME).intValue;

                if ((imageIndex != -1) && (!obsoleteImages.Contains(imageIndex)))
                {
                    obsoleteImages.Add(imageIndex);
                }

                blockProperty.FindPropertyRelative(LevelRepresentation.BLOCK_IMAGE_ID_PROPERTY_NAME).intValue = imageId;
                blockProperty.FindPropertyRelative(LevelRepresentation.BLOCK_IMAGE_PART_ID_PROPERTY_NAME).intValue = i;
            }

            for (int i = 0; i < obsoleteImages.Count; i++)
            {
                selectedLevelRepresentation.DeleteImage(obsoleteImages[i]);
                Debug.LogWarning("Attempting to connect block to another image. Original image deleted.");
            }

            effectEditorPosition = new Vector2Int(-1, -1); //fix for bug when we create image from 1 selected block
            selectedLevelRepresentation.ApplyChanges();
            needUpdateLevelPreview = true;
            Repaint();
        }

        private void DrawLevel()
        {
            drawRect = EditorGUILayout.BeginVertical(GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            xSize = Mathf.Floor(drawRect.width / selectedLevelRepresentation.sizeProperty.vector2IntValue.x);
            ySize = Mathf.Floor(drawRect.height / selectedLevelRepresentation.sizeProperty.vector2IntValue.y);
            elementSize = Mathf.Max(minGridCellSize, Mathf.Min(xSize, ySize));
            GUILayout.Space(elementSize * selectedLevelRepresentation.sizeProperty.vector2IntValue.y);
            currentEvent = Event.current;
            CellTypesHandler.CellType cellType;
            CellTypesHandler.CellType gateType;
            CellTypesHandler.ExtraProp extraProp;

            int imageID;
            int imagePartID;

            SerializedProperty imageProperty;
            SerializedProperty imagePartsProperty;
            SerializedProperty imagePartProperty;

            Color blockColor;

            if (currentEvent.type == EventType.MouseUp)
            {
                if (positions.Count != 0)
                {
                    positions.Clear();
                }
            }

            //handle drag
            if ((!IsBlockSelected) && (currentEvent.type == EventType.MouseDrag) && (currentEvent.button == 0) && hasFocus && (FigureSelectorWindow.window == null))
            {
                elementUnderMouseIndex = (currentEvent.mousePosition - drawRect.position) / (elementSize);
                elementPosition = new Vector2Int(Mathf.FloorToInt(elementUnderMouseIndex.x), selectedLevelRepresentation.sizeProperty.vector2IntValue.y - 1 - Mathf.FloorToInt(elementUnderMouseIndex.y));

                if ((elementPosition.x >= 0) && (elementPosition.x < selectedLevelRepresentation.sizeProperty.vector2IntValue.x) && (elementPosition.y >= 0) && (elementPosition.y < selectedLevelRepresentation.sizeProperty.vector2IntValue.y) && (!positions.Contains(elementPosition)))
                {
                    positions.Add(elementPosition);
                    selectedLevelRepresentation.SetItemsValue(elementPosition.x, elementPosition.y, cellTypeHandler.selectedCellTypeValue);
                    needUpdateLevelPreview = true;
                    Repaint();
                }
            }

            //Handle  click
            if ((currentEvent.type == EventType.MouseDown) && (hasFocus) && (FigureSelectorWindow.window == null))
            {
                elementUnderMouseIndex = (currentEvent.mousePosition - drawRect.position) / (elementSize);

                elementPosition = new Vector2Int(Mathf.FloorToInt(elementUnderMouseIndex.x), selectedLevelRepresentation.sizeProperty.vector2IntValue.y - 1 - Mathf.FloorToInt(elementUnderMouseIndex.y));

                if ((elementPosition.x >= 0) && (elementPosition.x < selectedLevelRepresentation.sizeProperty.vector2IntValue.x) && (elementPosition.y >= 0) && (elementPosition.y < selectedLevelRepresentation.sizeProperty.vector2IntValue.y))
                {
                    if ((!IsBlockSelected) && (currentEvent.button == 0))
                    {
                        selectedLevelRepresentation.SetItemsValue(elementPosition.x, elementPosition.y, cellTypeHandler.selectedCellTypeValue);
                        positions.Add(elementPosition);
                        currentEvent.Use();
                        needUpdateLevelPreview = true;
                    }
                    else if ((currentEvent.button == 1) && (currentEvent.type == EventType.MouseDown))
                    {
                        int index = selectedLevelRepresentation.GetIndex(elementPosition.x, elementPosition.y);
                        tempCellProperty = selectedLevelRepresentation.levelElementsProperty.GetArrayElementAtIndex(index);

                        if ((tempCellProperty.FindPropertyRelative(LevelRepresentation.TYPE_PROPERTY_NAME).intValue == (int)ElementType.Block) || (tempCellProperty.FindPropertyRelative(LevelRepresentation.TYPE_PROPERTY_NAME).intValue == (int)ElementType.InteractableObject))
                        {
                            if (IsBlockSelected && (selectedBlockPosition.x == elementPosition.x) && (selectedBlockPosition.y == elementPosition.y))
                            {
                                IsBlockSelected = false;
                            }
                            else
                            {
                                selectedBlockPosition = new Vector2Int(elementPosition.x, elementPosition.y);
                                selectedBlockProperty = selectedLevelRepresentation.levelElementsProperty.GetArrayElementAtIndex(index);
                                IsBlockSelected = true;

                                selectedBlockLabel = $"Block #{selectedBlockProperty.GetPropertyArrayIndex()} {selectedBlockPosition.ToString()}";
                            }
                        }
                        else // reset selection
                        {
                            IsBlockSelected = false;
                            selectedBlockPosition = new Vector2Int(elementPosition.x, elementPosition.y); // we memorize block position anyway
                        }

                        Repaint();
                    }
                }
            }

            //draw
            for (int i = 0; i < selectedLevelRepresentation.levelElementsProperty.arraySize; i++)
            {
                tempCellProperty = selectedLevelRepresentation.levelElementsProperty.GetArrayElementAtIndex(i);
                tempCellPosition = tempCellProperty.FindPropertyRelative(LevelRepresentation.POSITION_PROPERTY_NAME).vector2IntValue;
                cellType = cellTypeHandler.GetCellType(tempCellProperty.FindPropertyRelative(LevelRepresentation.TYPE_PROPERTY_NAME).intValue);
                extraProp = cellTypeHandler.GetExtraProp(tempCellProperty.FindPropertyRelative(LevelRepresentation.BLOCK_TYPE_PROPERTY_NAME).intValue);
                buttonRect = GetPositionRect(tempCellPosition);
                blockColor = Color.gray;

                if (cellType.value == (int)ElementType.Block)
                {
                    imageID = tempCellProperty.FindPropertyRelative(LevelRepresentation.BLOCK_IMAGE_ID_PROPERTY_NAME).intValue;
                    imagePartID = tempCellProperty.FindPropertyRelative(LevelRepresentation.BLOCK_IMAGE_PART_ID_PROPERTY_NAME).intValue;


                    if (imageID != -1 && imagePartID != -1)
                    {
                        imageProperty = selectedLevelRepresentation.imagesProperty.GetArrayElementAtIndex(imageID);
                    }
                    else
                    {
                        imageProperty = defaultLevelImageSerializedProperty;
                    }

                    gateType = gateColorHandler.GetCellType(Mathf.Clamp(imageProperty.FindPropertyRelative(LevelRepresentation.IMAGE_COLOR_PROPERTY_NAME).intValue, 0, int.MaxValue));
                    blockColor = gateType.color;
                    DrawColorRect(buttonRect, blockColor);
                }
                else
                {
                    DrawColorRect(buttonRect, cellType.color);
                }

                tempTexture = GetTexture(cellType.value);

                if (tempTexture != null)
                {
                    textureRect = new Rect(buttonRect);
                    textureRect.xMin += 2f;
                    textureRect.yMin += 2f;
                    GUI.DrawTexture(textureRect, tempTexture);
                }
            }

            figuresDictionary.Clear();

            //Second draw for block data
            for (int i = 0; i < selectedLevelRepresentation.levelElementsProperty.arraySize; i++)
            {
                tempCellProperty = selectedLevelRepresentation.levelElementsProperty.GetArrayElementAtIndex(i);
                cellType = cellTypeHandler.GetCellType(tempCellProperty.FindPropertyRelative(LevelRepresentation.TYPE_PROPERTY_NAME).intValue);

                if (cellType.value != (int)ElementType.Block)
                {
                    continue;
                }

                tempCellPosition = tempCellProperty.FindPropertyRelative(LevelRepresentation.POSITION_PROPERTY_NAME).vector2IntValue;
                blockColor = Color.gray;
                extraProp = cellTypeHandler.GetExtraProp(tempCellProperty.FindPropertyRelative(LevelRepresentation.BLOCK_TYPE_PROPERTY_NAME).intValue);

                imageID = tempCellProperty.FindPropertyRelative(LevelRepresentation.BLOCK_IMAGE_ID_PROPERTY_NAME).intValue;
                imagePartID = tempCellProperty.FindPropertyRelative(LevelRepresentation.BLOCK_IMAGE_PART_ID_PROPERTY_NAME).intValue;

                if (imageID != -1 && imagePartID != -1)
                {
                    imageProperty = selectedLevelRepresentation.imagesProperty.GetArrayElementAtIndex(imageID);
                    imagePartsProperty = imageProperty.FindPropertyRelative(LevelRepresentation.IMAGE_PARTS_PROPERTY_NAME);
                    imagePartProperty = imagePartsProperty.GetArrayElementAtIndex(imagePartID);
                }
                else
                {
                    imageProperty = defaultLevelImageSerializedProperty;
                    imagePartsProperty = imageProperty.FindPropertyRelative(LevelRepresentation.IMAGE_PARTS_PROPERTY_NAME);
                    imagePartProperty = imagePartsProperty.GetArrayElementAtIndex(0);

                }
                gateType = gateColorHandler.GetCellType(Mathf.Clamp(imageProperty.FindPropertyRelative(LevelRepresentation.IMAGE_COLOR_PROPERTY_NAME).intValue, 0, int.MaxValue));
                blockColor = gateType.color;

                buttonRect = GetPositionRect(tempCellPosition);

                if (tempCellProperty.FindPropertyRelative(LevelRepresentation.BLOCK_EFFECTS_PROPERTY_NAME).arraySize > 0)
                {
                    tempDrawBlockEffectLabel = true;
                    tempBlockEffectLabel = selectedLevelRepresentation.GetBlockEffectLabel(tempCellProperty.FindPropertyRelative(LevelRepresentation.BLOCK_EFFECTS_PROPERTY_NAME));
                }
                else
                {
                    tempDrawBlockEffectLabel = false;
                }

                if (IsBlockSelected && (tempCellPosition == selectedBlockPosition))
                {
                    GUI.DrawTexture(buttonRect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, Color.white, 8, 0);
                    //draw circle for pivot
                    DrawCircle(buttonRect, 0.7f, Color.red);

                    if (tempDrawBlockEffectLabel)
                    {
                        GUI.Label(buttonRect, tempBlockEffectLabel, cellTypeHandler.GetLabelStyle(blockColor));
                    }

                    //draw neigbours
                    for (int j = 0; j < figureRepresentations[extraProp.value].offsets.Length; j++)
                    {
                        elementPosition = tempCellPosition + figureRepresentations[extraProp.value].offsets[j];

                        if ((elementPosition.x >= 0) && (elementPosition.x < selectedLevelRepresentation.sizeProperty.vector2IntValue.x) && (elementPosition.y >= 0) && (elementPosition.y < selectedLevelRepresentation.sizeProperty.vector2IntValue.y))
                        {
                            Rect tempElementRect = GetPositionRect(elementPosition);
                            DrawColorRect(tempElementRect, blockColor);

                            if (tempDrawBlockEffectLabel)
                            {
                                GUI.Label(tempElementRect, tempBlockEffectLabel, cellTypeHandler.GetLabelStyle(blockColor));
                            }

                            if (!figuresDictionary.TryAdd(elementPosition, 1))
                            {
                                Debug.LogWarning("Figures are overlapping.Check figure at : " + tempCellPosition.ToString());
                                figuresDictionary[elementPosition]++;
                                DrawCircle(tempElementRect, 0.5f, Color.blue, true);
                                GUI.Label(tempElementRect, figuresDictionary[elementPosition].ToString(), cellTypeHandler.GetLabelStyle(blockColor));
                            }

                            //select all part of figure
                            GUI.DrawTexture(tempElementRect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, Color.white, 8, 0);

                            //Drawing line
                            Handles.BeginGUI();
                            Handles.color = Color.white;
                            Handles.DrawLine(tempElementRect.center, buttonRect.center);
                            Handles.EndGUI();
                        }
                        else
                        {
                            Debug.LogWarning("Figure outside level bounds check figure at :" + tempCellPosition.ToString());
                        }
                    }
                }
                else
                {
                    //draw circle for pivot
                    DrawCircle(buttonRect, 0.7f, Color.red);

                    if (tempDrawBlockEffectLabel)
                    {
                        GUI.Label(buttonRect, tempBlockEffectLabel, cellTypeHandler.GetLabelStyle(blockColor));
                    }

                    //draw neigbours
                    for (int j = 0; j < figureRepresentations[extraProp.value].offsets.Length; j++)
                    {
                        elementPosition = tempCellPosition + figureRepresentations[extraProp.value].offsets[j];

                        if ((elementPosition.x >= 0) && (elementPosition.x < selectedLevelRepresentation.sizeProperty.vector2IntValue.x) && (elementPosition.y >= 0) && (elementPosition.y < selectedLevelRepresentation.sizeProperty.vector2IntValue.y))
                        {
                            if (selectedBlockPosition == elementPosition) // we select figure
                            {
                                selectedBlockProperty = tempCellProperty.Copy();
                                selectedBlockPosition = tempCellPosition;
                                IsBlockSelected = true;
                                selectedBlockLabel = $"{"Block"} #{selectedBlockProperty.GetPropertyArrayIndex()} {selectedBlockPosition.ToString()}";
                            }


                            Rect tempElementRect = GetPositionRect(elementPosition);
                            DrawColorRect(tempElementRect, blockColor);

                            if (tempDrawBlockEffectLabel)
                            {
                                GUI.Label(tempElementRect, tempBlockEffectLabel, cellTypeHandler.GetLabelStyle(blockColor));
                            }

                            if (!figuresDictionary.TryAdd(elementPosition, 1))
                            {
                                Debug.LogWarning("Figures are overlapping.Check figure at : " + tempCellPosition.ToString());
                                figuresDictionary[elementPosition]++;
                                DrawCircle(tempElementRect, 0.5f, Color.blue, true);
                                GUI.Label(tempElementRect, figuresDictionary[elementPosition].ToString(), cellTypeHandler.GetLabelStyle(blockColor));
                            }

                            //Drawing line
                            Handles.BeginGUI();
                            Handles.color = Color.white;
                            Handles.DrawLine(tempElementRect.center, buttonRect.center);
                            Handles.EndGUI();
                        }
                        else
                        {
                            Debug.LogWarning("Figure outside level bounds check figure at :" + tempCellPosition.ToString());
                        }
                    }
                }
            }

            //draw grid
            for (int x = 0; x < selectedLevelRepresentation.sizeProperty.vector2IntValue.x + 1; x++)
            {
                lineRect = new Rect(drawRect.x + (x * elementSize), drawRect.y, 2, selectedLevelRepresentation.sizeProperty.vector2IntValue.y * elementSize);
                DrawColorRect(lineRect, GRID_COLOR);
            }

            for (int y = 0; y < selectedLevelRepresentation.sizeProperty.vector2IntValue.y + 1; y++)
            {
                lineRect = new Rect(drawRect.x, drawRect.y + (y * elementSize), selectedLevelRepresentation.sizeProperty.vector2IntValue.x * elementSize, 2);
                DrawColorRect(lineRect, GRID_COLOR);
            }

            EditorGUILayout.Space();
            EditorGUILayout.EndVertical();
        }

        private Rect GetPositionRect(Vector2Int position)
        {
            invertedY = selectedLevelRepresentation.sizeProperty.vector2IntValue.y - 1 - position.y;

            buttonRectX = drawRect.position.x + position.x * elementSize;
            buttonRectY = drawRect.position.y + invertedY * elementSize;

            return new Rect(buttonRectX, buttonRectY, elementSize, elementSize);
        }

        private void DrawCircle(Rect parent, float radius, Color color, bool drawFullCircle = false)
        {
            textureRect = new Rect(parent);

            float size = parent.width * radius;

            float x = parent.x + (buttonRect.width - size) / 2f;
            float y = parent.y + (buttonRect.height - size) / 2f;

            textureRect = new Rect(x, y, size, size);

            if (drawFullCircle)
            {
                GUI.DrawTexture(textureRect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, color, size, 30);
            }
            else
            {
                GUI.DrawTexture(textureRect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, color, 4, 30);
            }

        }

        private void DrawTipsAndWarnings()
        {
            infoRect = EditorGUILayout.BeginVertical(GUILayout.MinHeight(INFO_HEIGH));
            EditorGUILayout.HelpBox(LEVEL_INSTRUCTION, MessageType.Info);
            EditorGUILayout.HelpBox(RIGHT_CLICK_INSTRUCTION, MessageType.Info);

            //if (selectedLevelRepresentation.IsLevelCorrect)
            //{
            //    EditorGUILayout.HelpBox(LEVEL_PASSED_VALIDATION, MessageType.Info);
            //}
            //else
            //{
            //    EditorGUILayout.HelpBox(selectedLevelRepresentation.errorLabels[0], MessageType.Error);
            //}

            EditorGUILayout.EndVertical();
            //Debug.Log(infoRect.height);
        }

        private void DisplayEditorTab()
        {
            EditorGUI.BeginChangeCheck();
            minGridCellSize = EditorGUILayout.IntField(new GUIContent("minGridCellSize", "Minimum size of cell in level grid"), minGridCellSize);
            if (EditorGUI.EndChangeCheck())
            {
                EditorPrefs.SetInt(PREFS_MIN_ELEMENT_SIZE, minGridCellSize);
            }

            EditorGUILayout.LabelField("Cell types:", EditorCustomStyles.labelLargeBold);

            for (int i = 0; i < cellsSerializedProperty.arraySize; i++)
            {
                EditorGUILayout.LabelField(cellTypeHandler.GetCellType(i).label, EditorCustomStyles.labelBold);
                EditorGUI.indentLevel++;

                SerializedProperty serializedProperty = cellsSerializedProperty.GetArrayElementAtIndex(i);

                SerializedProperty iterator = cellsSerializedProperty.GetArrayElementAtIndex(i).Copy();

                while (iterator.NextVisible(true) && iterator.propertyPath.Contains(serializedProperty.propertyPath))
                {
                    if (iterator.name != TYPE_PROPERTY_NAME)
                    {
                        EditorGUILayout.PropertyField(iterator);
                    }

                }

                EditorGUI.indentLevel--;
            }

            EditorGUILayout.LabelField("Gate colors:", EditorCustomStyles.labelLargeBold);

            for (int i = 0; i < editorColorsDataSerializedProperty.arraySize; i++)
            {
                EditorGUILayout.PropertyField(editorColorsDataSerializedProperty.GetArrayElementAtIndex(i).FindPropertyRelative(COLOR_PROPERTY_NAME), new GUIContent(gateColorHandler.GetCellType(i).label));
            }

            EditorGUILayout.LabelField("Default image:", EditorCustomStyles.labelLargeBold);
            EditorGUILayout.PropertyField(defaultLevelImageSerializedProperty);

            EditorGUILayout.Space();
            DisplayProperties();
        }

        public override void OnBeforeAssemblyReload()
        {
            lastActiveLevelOpened = false;
        }


        public override bool WindowClosedInPlaymode()
        {
            return false;
        }

        private void OnDestroy()
        {
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            AssemblyReloadEvents.beforeAssemblyReload -= UnloadEditor;
            AssetDatabase.SaveAssets();

            try
            {
                EditorSceneController.Instance.Unsubscribe();
                UnloadEditor();
            }
            catch
            {
            }

            if (!EditorApplication.isPlayingOrWillChangePlaymode)
            {
                OpenScene(GAME_SCENE_PATH);
            }
        }


        protected class FigureRepresentation
        {
            public Vector2Int[] offsets;
            private LevelFigure figure;

            public FigureRepresentation(LevelFigure figure)
            {
                this.figure = figure;
                List<Vector2Int> list = new List<Vector2Int>();
                int index = 0;

                for (int y = 0; y < figure.Size.y; y++)
                {
                    for (int x = 0; x < figure.Size.x; x++)
                    {
                        if (figure.Points[index].IsFilled)
                        {
                            if (!((figure.PivotPoint.x == x) && (figure.PivotPoint.y == y)))
                            {
                                list.Add(new Vector2Int(x - figure.PivotPoint.x, y - figure.PivotPoint.y));
                            }
                        }

                        index++;
                    }
                }

                offsets = list.ToArray();
            }
        }

        private class LoadByHashModalWindow : EditorWindow
        {
            public LevelsHandler levelsHandler;
            LevelEditorWindow levelEditorWindow;
            string currentHash;

            public void SetData(LevelEditorWindow levelEditorWindow)
            {
                this.levelEditorWindow = levelEditorWindow;
            }

            private void OnGUI()
            {
                EditorGUI.BeginChangeCheck();
                currentHash = EditorGUILayout.TextField("Hash", currentHash);

                if (EditorGUI.EndChangeCheck())
                {
                    currentHash = currentHash.Trim();
                    LevelData data = levelEditorWindow.levelsHandler.SelectedLevelProperty.objectReferenceValue as LevelData;

                    data = data.DecompressLevel(currentHash);
                    EditorUtility.SetDirty(data);

                    levelEditorWindow.lastActiveLevelOpened = false;
                    Close();
                }
            }
        }


        protected class LevelRepresentation : LevelRepresentationBase
        {
            public const string SIZE_PROPERTY_NAME = "size";
            public const string ITEMS_PROPERTY_NAME = "levelElements";
            public const string IMAGES_PROPERTY_NAME = "images";

            //LevelElement
            public const string TYPE_PROPERTY_NAME = "type";
            public const string POSITION_PROPERTY_NAME = "position";
            public const string BLOCK_TYPE_PROPERTY_NAME = "blockType";
            public const string BLOCK_IMAGE_ID_PROPERTY_NAME = "blockImageID";
            public const string BLOCK_IMAGE_PART_ID_PROPERTY_NAME = "blockImagePartID";


            public const string BLOCK_EFFECTS_PROPERTY_NAME = "blockEffects";
            public const string INTERACTABLE_OBJECT_DATA_PROPERTY_NAME = "interactableObjectData";

            // image
            public const string IMAGE_COLOR_PROPERTY_NAME = "color";
            public const string IMAGE_SPRITE_PROPERTY_NAME = "sprite";
            public const string IMAGE_PARTS_PROPERTY_NAME = "imageParts";

            public SerializedProperty sizeProperty;
            public SerializedProperty levelElementsProperty;
            public SerializedProperty imagesProperty;
            private SerializedProperty tempElement;
            private Vector2Int tempPosition;
            private ReorderableList imagesList;
            private string[] blockColorLabels;
            private Action updateCallback;

            private int ForbiddenColor => (int)BlockColor.Gray;

            public LevelRepresentation(UnityEngine.Object levelObject) : base(levelObject)
            {
            }

            protected override void ReadFields()
            {
                sizeProperty = serializedLevelObject.FindProperty(SIZE_PROPERTY_NAME);
                levelElementsProperty = serializedLevelObject.FindProperty(ITEMS_PROPERTY_NAME);
                imagesProperty = serializedLevelObject.FindProperty(IMAGES_PROPERTY_NAME);
            }

            public override void Clear()
            {
                sizeProperty.vector2IntValue = new Vector2Int(9,9);
                imagesProperty.arraySize = 0;
                HandleSizePropertyChange();
                ApplyChanges();
            }

            public int GetItemsValue(int index1, int index2)
            {
                int index = GetIndex(index1, index2);
                return levelElementsProperty.GetArrayElementAtIndex(index).FindPropertyRelative(TYPE_PROPERTY_NAME).intValue;
            }

            public void SetItemsValue(int index1, int index2, int newCellTypeValue)
            {
                int index = GetIndex(index1, index2);
                SerializedProperty element = levelElementsProperty.GetArrayElementAtIndex(index);
                element.FindPropertyRelative(BLOCK_EFFECTS_PROPERTY_NAME).arraySize = 0;
                element.FindPropertyRelative(INTERACTABLE_OBJECT_DATA_PROPERTY_NAME).FindPropertyRelative(TYPE_PROPERTY_NAME).intValue = 0;

                SerializedProperty cellTypeProperty = element.FindPropertyRelative(TYPE_PROPERTY_NAME);
                cellTypeProperty.intValue = newCellTypeValue;
            }

            public int GetExtraPropsValue(int index1, int index2)
            {
                return levelElementsProperty.GetArrayElementAtIndex(GetIndex(index1, index2)).FindPropertyRelative(BLOCK_TYPE_PROPERTY_NAME).intValue;
            }

            public void SetExtraPropsValue(int index1, int index2, int newValue)
            {
                levelElementsProperty.GetArrayElementAtIndex(GetIndex(index1, index2)).FindPropertyRelative(BLOCK_TYPE_PROPERTY_NAME).intValue = newValue;
            }

            public int GetIndex(int index1, int index2)
            {
                tempPosition.Set(index1, index2);

                for (int i = 0; i < levelElementsProperty.arraySize; i++)
                {
                    tempElement = levelElementsProperty.GetArrayElementAtIndex(i);

                    if (tempElement.FindPropertyRelative(POSITION_PROPERTY_NAME).vector2IntValue.Equals(tempPosition))
                    {
                        return i;
                    }
                }

                return -1;
            }

            public void HandleSizePropertyChange()
            {
                if (sizeProperty.vector2IntValue.x < 2)
                {
                    sizeProperty.vector2IntValue = new Vector2Int(2, sizeProperty.vector2IntValue.y);
                }

                if (sizeProperty.vector2IntValue.y < 2)
                {
                    sizeProperty.vector2IntValue = new Vector2Int(sizeProperty.vector2IntValue.x, 2);
                }

                imagesProperty.arraySize = 0;
                levelElementsProperty.arraySize = 0;
                SerializedProperty element;

                for (int y = 0; y < sizeProperty.vector2IntValue.y; y++)
                {
                    for (int x = 0; x < sizeProperty.vector2IntValue.x; x++)
                    {
                        levelElementsProperty.arraySize++;
                        element = levelElementsProperty.GetArrayElementAtIndex(levelElementsProperty.arraySize - 1);
                        element.FindPropertyRelative(POSITION_PROPERTY_NAME).vector2IntValue = new Vector2Int(x, y);
                        element.FindPropertyRelative(BLOCK_TYPE_PROPERTY_NAME).intValue = (int)BlockType.Single;
                        element.FindPropertyRelative(BLOCK_IMAGE_ID_PROPERTY_NAME).intValue = -1;
                        element.FindPropertyRelative(BLOCK_IMAGE_PART_ID_PROPERTY_NAME).intValue = -1;
                        element.FindPropertyRelative(BLOCK_EFFECTS_PROPERTY_NAME).arraySize = 0;
                        element.FindPropertyRelative(INTERACTABLE_OBJECT_DATA_PROPERTY_NAME).FindPropertyRelative(TYPE_PROPERTY_NAME).intValue = 0;

                        if ((x == 0) || (y == 0) || (x == sizeProperty.vector2IntValue.x - 1) || (y == sizeProperty.vector2IntValue.y - 1))
                        {
                            element.FindPropertyRelative(TYPE_PROPERTY_NAME).intValue = (int)ElementType.Border;
                        }
                        else
                        {
                            element.FindPropertyRelative(TYPE_PROPERTY_NAME).intValue = (int)ElementType.InnerTile;
                        }
                    }
                }
            }

            public string GetBlockEffectLabel(BlockEffectData data)
            {
                switch (data.Type)
                {
                    case BlockEffectType.Ice:
                        return "Ice " + data.iceTurnsAmount;
                    case BlockEffectType.FixedDirection:
                        return data.horizontalDirection ? "↔" : "↕";
                    case BlockEffectType.Chain:
                        return "chain " + data.keysAmount;
                    case BlockEffectType.Key:
                        return "key";
                    case BlockEffectType.Combines:
                        return "combId:" + data.combineGroupID;
                    case BlockEffectType.Bomb:
                        return "bomb " + data.bombDuration;
                    case BlockEffectType.Ropes:
                        return "ropes " + data.ropesColors.Length;
                    case BlockEffectType.Scissors:
                        return "scissors";
                    case BlockEffectType.Pinned:
                        return "pinned";
                    default:
                        Debug.LogWarning("Unknown effect found: " + data.Type);
                        return "some effect";
                }
            }

            public string GetBlockEffectLabel(SerializedProperty arrayProperty)
            {
                BlockEffectData effectData;

                if (arrayProperty.arraySize > 1)
                {
                    string[] effects = new string[arrayProperty.arraySize];

                    for (int i = 0; i < arrayProperty.arraySize; i++)
                    {
                        effectData = (BlockEffectData)arrayProperty.GetArrayElementAtIndex(i).boxedValue;
                        effects[i] = GetBlockEffectLabel(effectData);
                    }

                    return string.Join(",", effects);
                }
                else
                {
                    effectData = (BlockEffectData)arrayProperty.GetArrayElementAtIndex(0).boxedValue;
                    return GetBlockEffectLabel(effectData);
                }
            }


            public void CopyEffects(SerializedProperty oldArrayProperty, SerializedProperty arrayProperty)
            {
                arrayProperty.arraySize = oldArrayProperty.arraySize;

                for (int i = 0; i < oldArrayProperty.arraySize; i++)
                {
                    arrayProperty.GetArrayElementAtIndex(i).boxedValue = oldArrayProperty.GetArrayElementAtIndex(i).boxedValue;
                }
            }


            public void DeleteAllBlocksConnectedToImage(int imageIndex)
            {
                SerializedProperty oldProperty;

                for (int i = 0; i < levelElementsProperty.arraySize; i++)
                {
                    oldProperty = levelElementsProperty.GetArrayElementAtIndex(i);

                    if (oldProperty.FindPropertyRelative(BLOCK_IMAGE_ID_PROPERTY_NAME).intValue != imageIndex)
                    {
                        continue;
                    }

                    oldProperty.FindPropertyRelative(BLOCK_TYPE_PROPERTY_NAME).intValue = 0;
                    oldProperty.FindPropertyRelative(BLOCK_EFFECTS_PROPERTY_NAME).arraySize = 0;
                    oldProperty.FindPropertyRelative(BLOCK_IMAGE_ID_PROPERTY_NAME).intValue = -1;
                    oldProperty.FindPropertyRelative(BLOCK_IMAGE_PART_ID_PROPERTY_NAME).intValue = -1;
                    oldProperty.FindPropertyRelative(TYPE_PROPERTY_NAME).intValue = (int)ElementType.InnerTile;
                }
            }

            public void DeleteImage(int imageIndex)
            {
                SerializedProperty oldProperty;

                for (int i = 0; i < levelElementsProperty.arraySize; i++)
                {
                    oldProperty = levelElementsProperty.GetArrayElementAtIndex(i);

                    if (oldProperty.FindPropertyRelative(BLOCK_IMAGE_ID_PROPERTY_NAME).intValue == imageIndex)
                    {
                        oldProperty.FindPropertyRelative(BLOCK_IMAGE_ID_PROPERTY_NAME).intValue = -1;
                        oldProperty.FindPropertyRelative(BLOCK_IMAGE_PART_ID_PROPERTY_NAME).intValue = -1;
                    }
                    else if (oldProperty.FindPropertyRelative(BLOCK_IMAGE_ID_PROPERTY_NAME).intValue > imageIndex)
                    {
                        oldProperty.FindPropertyRelative(BLOCK_IMAGE_ID_PROPERTY_NAME).intValue--;
                    }
                }

                imagesProperty.DeleteArrayElementAtIndex(imageIndex);
            }


            public void SetUpReordableList(Action reloadLevelPreviewCallback)
            {
                imagesList = new ReorderableList(serializedLevelObject, imagesProperty, false, true, false, true);
                imagesList.multiSelect = false;
                imagesList.onRemoveCallback = DeleteImageCallback;
                imagesList.drawElementCallback = DrawElementCallback;
                imagesList.elementHeightCallback = ElementHeightCallback;
                imagesList.drawHeaderCallback = DrawHeaderCallback;
                blockColorLabels = Enum.GetNames(typeof(BlockColor));
                updateCallback = reloadLevelPreviewCallback;
            }



            public void DisplayImageList()
            {
                imagesList.DoLayoutList();
            }

            private void DeleteImageCallback(ReorderableList list)
            {
                if(imagesList.index == -1)
                {
                    return;
                }

                int result = EditorUtility.DisplayDialogComplex("Warning", "Do you want to delete the image and all related blocks?", "Yes", "Cancel", "Only image");
                
                if(result == 1)
                {
                    return;
                }

                
                if (result == 0)
                {
                    DeleteAllBlocksConnectedToImage(imagesList.index);
                }

                //Handle result 1 and 3
                DeleteImage(imagesList.index);
            }

            private void DrawElementCallback(Rect rect, int index, bool isActive, bool isFocused)
            {

                SerializedProperty property = imagesProperty.GetArrayElementAtIndex(index);
                string propertyPath = property.propertyPath;
                property.NextVisible(true);
                Rect workRect = new Rect(rect);
                workRect.height = EditorGUIUtility.singleLineHeight;
                GUI.Label(workRect,"Element #" + (index + 1));
                workRect.yMin += workRect.height;
                bool backupValue = EditorGUIUtility.wideMode;
                EditorGUIUtility.wideMode = true;
                EditorGUI.indentLevel++;

                do
                {
                    if (property.name.Equals(IMAGE_PARTS_PROPERTY_NAME) || (property.name.Equals(SIZE_PROPERTY_NAME)))
                    {
                        continue;
                    }

                    workRect.height = EditorGUI.GetPropertyHeight(property);

                    if (property.name.Equals(COLOR_PROPERTY_NAME))
                    {
                        DrawColorField(index, property, workRect);

                    }
                    else
                    {
                        EditorGUI.PropertyField(workRect, property);
                    }

                    
                    workRect.yMin += workRect.height;
                } while (property.NextVisible(false) && (property.propertyPath.StartsWith(propertyPath)));

                EditorGUI.indentLevel--;
                EditorGUIUtility.wideMode = backupValue;

            }

            private void DrawColorField(int index, SerializedProperty property, Rect workRect)
            {
                Rect fieldRect = EditorGUI.PrefixLabel(workRect, new GUIContent("Color"));
                EditorGUI.indentLevel--;

                Rect buttonLeftRect = new Rect(fieldRect.x, fieldRect.y, 16, fieldRect.height);
                Rect buttonRightRect = new Rect(fieldRect.xMax - 16, fieldRect.y, 16, fieldRect.height);
                fieldRect.xMin += 18;
                fieldRect.xMax -= 18;

                if (GUI.Button(buttonLeftRect, "<"))
                {
                    property.intValue--;

                    if (property.intValue == ForbiddenColor)
                    {
                        property.intValue--;
                    }

                    if (property.intValue < 0)
                    {
                        property.intValue = blockColorLabels.Length - 1;
                    }

                    if (property.intValue == ForbiddenColor)
                    {
                        property.intValue--;
                    }

                    Debug.Log(property.intValue);
                }


                if (GUI.Button(fieldRect, blockColorLabels[property.intValue], EditorStyles.popup))
                {
                    GenericMenu menu = new GenericMenu();

                    for (int i = 0; i < blockColorLabels.Length; i++)
                    {
                        if (i == ForbiddenColor)
                        {
                            menu.AddDisabledItem(new GUIContent(blockColorLabels[i]));
                        }
                        else
                        {
                            menu.AddItem(new GUIContent(blockColorLabels[i]), false, HandleMenuClick, new Vector2Int(index, i));
                        }
                    }

                    menu.DropDown(fieldRect);
                }


                if (GUI.Button(buttonRightRect, ">"))
                {
                    property.intValue++;

                    if (property.intValue == ForbiddenColor)
                    {
                        property.intValue++;
                    }

                    if (property.intValue >= blockColorLabels.Length)
                    {
                        property.intValue = 0;
                    }

                    if (property.intValue == ForbiddenColor)
                    {
                        property.intValue++;
                    }

                    Debug.Log(property.intValue);
                }

                EditorGUI.indentLevel++;
            }

            private void HandleMenuClick(object userData)
            {
                Vector2Int data = (Vector2Int)userData;
                imagesProperty.GetArrayElementAtIndex(data.x).FindPropertyRelative(COLOR_PROPERTY_NAME).intValue = data.y;
                updateCallback?.Invoke();
            }

            private float ElementHeightCallback(int index)
            {
                SerializedProperty property = imagesProperty.GetArrayElementAtIndex(index);
                string propertyPath = property.propertyPath;
                property.NextVisible(true);
                float result = EditorGUIUtility.singleLineHeight;
                bool backupValue = EditorGUIUtility.wideMode;
                EditorGUIUtility.wideMode = true;
                EditorGUI.indentLevel++;

                do
                {
                    if(property.name.Equals(IMAGE_PARTS_PROPERTY_NAME) || (property.name.Equals(SIZE_PROPERTY_NAME)))
                    {
                        continue;
                    }

                    result += EditorGUI.GetPropertyHeight(property);
                }while (property.NextVisible(false) && (property.propertyPath.StartsWith(propertyPath)));

                EditorGUI.indentLevel--;
                EditorGUIUtility.wideMode = backupValue;
                return result;
            }

            private void DrawHeaderCallback(Rect rect)
            {
                GUI.Label(rect, "Images:");
            }
        }
    }
}