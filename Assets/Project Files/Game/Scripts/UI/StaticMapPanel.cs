using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Watermelon
{
    public class StaticMapPanel : MonoBehaviour
    {
        private const string BUTTON_TEXT = "第 {0} 霞境";

        [SerializeField] RectTransform[] mapElementPositions;

        [Space]
        [SerializeField] Button playButton;
        [SerializeField] TextMeshProUGUI playButtonText;
        [SerializeField] TextMeshProUGUI levelTypeText;

        public void Init()
        {
            playButton.onClick.AddListener(OnPlayButtonClicked);

            GameData gameData = GameData.Data;
            LevelDatabase levelDatabase = gameData.LevelDatabase;
            ActiveSession session = ActiveSession.Current;

            int currentIndex = session.Save.MaxReachedLevelIndex;
            int levelIndex = currentIndex;
            for (int i = 0; i < mapElementPositions.Length; i++)
            {
                LevelData levelData = levelDatabase.GetLevel(levelIndex);
                if (levelData == null)
                    levelData = levelDatabase.GetRandomLevel();

                MapLevelData mapData = levelDatabase.GetMapLevelData(levelData.Type);

                RectTransform targetTransform = mapElementPositions[i];

                GameObject mapObject = Instantiate(mapData.Prefab, targetTransform);
                mapObject.transform.localPosition = Vector3.zero;

                MapLevelBehavior mapLevelBehavior = mapObject.GetComponent<MapLevelBehavior>();
                mapLevelBehavior.Init(levelIndex, currentIndex);

                levelIndex++;
            }

            LevelData currentLevelData = levelDatabase.GetLevel(session.Save.MaxReachedLevelIndex);
            if (currentLevelData == null)
                currentLevelData = levelDatabase.GetRandomLevel();

            MapLevelData currentMapData = levelDatabase.GetMapLevelData(currentLevelData.Type);

            playButtonText.text = string.Format(BUTTON_TEXT, session.Save.MaxReachedLevelIndex + 1);
            levelTypeText.text = currentMapData.Lable;
        }

        private void OnPlayButtonClicked()
        {
            AudioController.PlaySound(AudioController.AudioClips.buttonSound);

            MenuController.OnPlayButtonClicked();
        }
    }
}
