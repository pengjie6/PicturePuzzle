using UnityEngine;
using UnityEngine.SceneManagement;

namespace Watermelon
{
    public class MenuController : MonoBehaviour
    {
        [SerializeField] UIController uiController;

        private static ParticlesController particlesController;
        private static FloatingTextController floatingTextController;
        private static SkinController skinController;
        private static PUController puController;
        private static TutorialController tutorialController;

        private void Awake()
        {
            GameData gameData = GameData.Data;
            if (gameData == null)
                Debug.LogError("GameData is null. Please add the Game Settings component to the Project Init Settings and link Game Data scriptable object.");

            // Cache components
            gameObject.CacheComponent(out particlesController);
            gameObject.CacheComponent(out floatingTextController);
            gameObject.CacheComponent(out skinController);
            gameObject.CacheComponent(out puController);
            gameObject.CacheComponent(out tutorialController);

            // Initialize UI Controller to let other classes use UIController.GetPage method
            uiController.Init();

            // Initialize other controllers
            particlesController.Init();
            floatingTextController.Init();

            tutorialController.Init();
            puController.Init();

            skinController.Init();

            // Initialize currency cloud and pages
            uiController.InitPages();
        }

        private void Start()
        {
            UIController.ShowPage<UIMainMenu>();

            AdsManager.DisableBanner();

            Overlay.Hide(0.3f);
        }

        public static void LoadGame()
        {
            MusicSource musicSource = MusicSource.ActiveMusicSource;
            if(musicSource != null)
                musicSource.Fade(0.2f, 0.3f);

            Overlay.Show(0.3f, () =>
            {
                Unload(() =>
                {
                    LoadingCurtain.LoadScene(GameConsts.SCENE_GAME);

                    if (musicSource != null)
                        musicSource.Fade(1, 0.3f);
                });
            }, true);
        }

        public static void Unload(SimpleCallback onUnloaded)
        {
            // Do menu unload

            onUnloaded?.Invoke();
        }

        public static void OnPlayButtonClicked()
        {
            if (LivesSystem.Lives > 0 || LivesSystem.InfiniteMode)
            {
                LivesSystem.LockLife();

                LoadGame();
            }
            else
            {
                UIAddLivesPanel.Show((lifeRecieved) =>
                {
                    if (lifeRecieved)
                    {
                        LivesSystem.LockLife();

                        LoadGame();
                    }
                });
            }
        }
    }
}