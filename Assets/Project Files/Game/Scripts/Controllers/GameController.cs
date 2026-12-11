using UnityEngine;
using UnityEngine.SceneManagement;

namespace Watermelon
{
    [StaticUnload]
    public class GameController : MonoBehaviour
    {
        [SerializeField] UIController uiController;

        private static ParticlesController particlesController;
        private static FloatingTextController floatingTextController;
        private static LevelController levelController;
        private static SkinController skinController;
        private static RaycastController raycastController;
        private static PUController puController;
        private static TutorialController tutorialController;

        private static bool isGameActivated;
        public static bool IsGameActivated => isGameActivated;

        private static bool isGameFinished;
        private static bool isRevived;

        private static int interstitialMinLevel;

        private static TweenCase tutorialTweenCase;
        private static TweenCase waitTweenCase;

        private void Awake()
        {
            GameData gameData = GameData.Data;
            if (gameData == null)
                Debug.LogError("GameData is null. Please add the Game Settings component to the Project Init Settings and link Game Data scriptable object.");

            interstitialMinLevel = gameData.ShowAdsAfterLevel;

            // Cache components
            gameObject.CacheComponent(out particlesController);
            gameObject.CacheComponent(out floatingTextController);
            gameObject.CacheComponent(out levelController);
            gameObject.CacheComponent(out skinController);
            gameObject.CacheComponent(out raycastController);
            gameObject.CacheComponent(out puController);
            gameObject.CacheComponent(out tutorialController);

            // Initialize UI Controller to let other classes use UIController.GetPage method
            uiController.Init();

            // Initialize other controlles
            particlesController.Init();
            floatingTextController.Init();
            skinController.Init();
            raycastController.Init(new DefaultClickMode());

            puController.Init();
            puController.InitBehaviors();

            levelController.Init(gameData.LevelDatabase);

            tutorialController.Init();

            // Initialize currency cloud and pages
            uiController.InitPages();

            // Mark game as inactive
            isGameActivated = false;
            isGameFinished = false;
            isRevived = false;

            AdsManager.EnableBanner();
        }

        private void OnEnable()
        {
            RaycastController.OnObjectTouched += OnObjectTouched;
        }

        private void OnDisable()
        {
            RaycastController.OnObjectTouched -= OnObjectTouched;
        }

        private void Start()
        {
            int levelIndex = ActiveSession.Current.DisplayLevelIndex;

            // Display default page
            UIController.ShowPage<UIGame>();

            PUController.OnLevelLoaded(levelIndex);

            waitTweenCase = Tween.NextFrame(() =>
            {
                Overlay.Hide(0.3f, () =>
                {
                    waitTweenCase = UIController.WaitForPopupsClose(() =>
                    {
                        SpawnBoosters();
                    });
                });
            }, unscaledTime: true);
        }

        private void SpawnBoosters()
        {
            void EnableTutorials()
            {
                TutorialController.ActivateTutorial(TutorialController.GetTutorial(TutorialID.PUExtraTime));
                TutorialController.ActivateTutorial(TutorialController.GetTutorial(TutorialID.PUHammer));
                TutorialController.ActivateTutorial(TutorialController.GetTutorial(TutorialID.PUMerge));
                TutorialController.ActivateTutorial(TutorialController.GetTutorial(TutorialID.PUFreeMovement));
            }

            tutorialTweenCase = Tween.NextFrame(() =>
            {
                EnableTutorials();
            });
        }

        private void OnDestroy()
        {
            tutorialTweenCase.KillActive();
            waitTweenCase.KillActive();

            // Reset time scale
            Time.timeScale = 1.0f;
        }

        public static void GameComplete()
        {
            if (isGameFinished)
                return;

            isGameFinished = true;
            isGameActivated = false;

            levelController.HandleGameEnd();
            levelController.OnGameCompleted();

            PUController.OnLevelEnded();
        }

        public static void ShowCompleteUI()
        {
            if (!isGameFinished) return;

            UIComplete completeUI = UIController.GetPage<UIComplete>();
            if (completeUI.IsPageDisplayed) return;

            AudioController.PlaySound(AudioController.AudioClips.win);

            OnLevelCompleted();

            UIController.ShowPage<UIComplete>();

            CollectNewFeatures();

            FeatureAnnouncementPopup.ShowAnnouncementIfExists();
        }

        private static void CollectNewFeatures()
        {
            ActiveSession activeSession = ActiveSession.Current;
            int nextLevelIndex = activeSession.DisplayLevelIndex;

            // Collect PUs
            PUBehavior[] powerUps = PUController.ActivePowerUps;
            foreach(PUBehavior pu in powerUps)
            {
                PUSettings settings = pu.Settings;
                if (settings.RequiredLevel != 0 && !settings.IsUnlocked && (settings.RequiredLevel - 1) == nextLevelIndex)
                {
                    FeatureAnnouncementPopup.RegisterFeature(settings.AnnouncementPopupData);
                }
            }

            // Collect effects
            LevelData levelData = LevelController.LevelDatabase.GetLevel(nextLevelIndex);
            if(levelData != null)
            {
                LevelRemoteConfigData overrideData = RemoteConfigController.TryGetConfig<LevelRemoteConfigData>($"level{nextLevelIndex + 1}");
                if (overrideData != null)
                {
                    if (!string.IsNullOrEmpty(overrideData.hash))
                    {
                        levelData = levelData.DecompressLevel(overrideData.hash);
                    }
                }

                LevelElementData[] levelElements = levelData.LevelElements;
                foreach (LevelElementData levelElement in levelElements)
                {
                    if(levelElement.Type == ElementType.Block)
                    {
                        BlockEffectData[] blockEffects = levelElement.BlockEffects;
                        if (!blockEffects.IsNullOrEmpty())
                        {
                            foreach (BlockEffectData blockEffect in blockEffects)
                            {
                                LevelBlockEffectData effectData = LevelController.GetEffectData(blockEffect.Type);
                                if(effectData != null)
                                {
                                    if (!effectData.SaveData.IsAnnounced && effectData.AnnouncementPopupData.ShowAnnouncementPopup)
                                    {
                                        effectData.SaveData.IsAnnounced = true;

                                        FeatureAnnouncementPopup.RegisterFeature(effectData.AnnouncementPopupData);
                                    }
                                }
                            }
                        }

                        if (levelElement.BlockImageID == -1 && levelElement.BlockFigureID == -1)
                        {
                            FeatureAnnouncementPopupData announcementData = LevelController.LevelDatabase.DummyBlockAnnouncementData;
                            if (announcementData != null && announcementData.ShowAnnouncementPopup)
                            {
                                LevelBlockEffectSave dummyBlockSave = SaveController.GetSaveObject<LevelBlockEffectSave>("effect_Dummy");
                                if (!dummyBlockSave.IsAnnounced)
                                {
                                    dummyBlockSave.IsAnnounced = true;

                                    FeatureAnnouncementPopup.RegisterFeature(announcementData);
                                }
                            }
                        }
                    }
                    else if(levelElement.Type == ElementType.InteractableObject)
                    {
                        if(levelElement.InteractableObjectData.Type != InteractableObjectType.None)
                        {
                            LevelInteractableObjectData interactableObjectData = LevelController.GetInteractableObject(levelElement.InteractableObjectData.Type);
                            if(interactableObjectData != null)
                            {
                                if (!interactableObjectData.SaveData.IsAnnounced && interactableObjectData.AnnouncementPopupData.ShowAnnouncementPopup)
                                {
                                    interactableObjectData.SaveData.IsAnnounced = true;

                                    FeatureAnnouncementPopup.RegisterFeature(interactableObjectData.AnnouncementPopupData);
                                }
                            }
                        }
                    }
                }
            }
        }

        public static void GameOver(bool allowRevive, float uiDelay = 0.0f)
        {
            if (isGameFinished)
                return;

            if (isRevived)
                allowRevive = false;

            isGameFinished = true;
            isGameActivated = false;

            levelController.OnLevelFailed();
            levelController.HandleGameEnd();

            PUController.OnLevelEnded();

            AudioController.PlaySound(AudioController.AudioClips.lose);

            if (uiDelay > 0)
            {
                Tween.DelayedCall(uiDelay, () =>
                {
                    UIGameOver.Show(allowRevive);
                });
            }
            else
            {
                UIGameOver.Show(allowRevive);
            }
        }

        public static void Revive(int seconds)
        {
            if (!isGameFinished)
                return;

            isGameFinished = false;
            isRevived = true;

            levelController.OnRevived(seconds);

            AudioController.PlaySound(AudioController.AudioClips.revive);

            UIController.HidePage<UIGameOver>();
        }

        public static void OnLevelCompleted()
        {
            ActiveSession currentSession = ActiveSession.Current;

            int levelIndex = currentSession.DisplayLevelIndex;
            currentSession.SetLevelIndex(levelIndex + 1);

            LevelController.InvokeScenario(LevelScenario.LevelCompleted);
        }

        public static void OnLevelFailed()
        {
            LivesSystem.UnlockLife(true);

            ActiveSession currentSession = ActiveSession.Current;

            int levelIndex = currentSession.DisplayLevelIndex;

            LevelController.InvokeScenario(LevelScenario.LevelFailed);
        }

        public static void Replay(SimpleCallback onReplayCallback = null)
        {
            if (LivesSystem.Lives > 0 || LivesSystem.InfiniteMode)
            {
                onReplayCallback?.Invoke();

                LivesSystem.LockLife();

                Overlay.Show(0.3f, () =>
                {
                    Unload(() =>
                    {
                        LivesSystem.LockLife();

                        LoadingCurtain.LoadScene(GameConsts.SCENE_GAME);
                    });
                });
            }
            else
            {
                UIAddLivesPanel.Show((lifeRecieved) =>
                {
                    if (lifeRecieved)
                    {
                        onReplayCallback?.Invoke();

                        Overlay.Show(0.3f, () =>
                        {
                            Unload(() =>
                            {
                                LivesSystem.LockLife();

                                LoadingCurtain.LoadScene(GameConsts.SCENE_GAME);
                            });
                        });
                    }
                    else
                    {
                        MusicSource musicSource = MusicSource.ActiveMusicSource;
                        if (musicSource != null)
                            musicSource.Fade(0.2f, 0.3f);

                        Overlay.Show(0.3f, () =>
                        {
                            LoadMenu(() =>
                            {
                                if (musicSource != null)
                                    musicSource.Fade(1, 0.3f);
                            });
                        });
                    }
                });
            }
        }

        public static void OnCompleteRewardRecieved()
        {
            GameData gameData = GameData.Data;
            ActiveSession currentSession = ActiveSession.Current;

            Overlay.Show(0.3f, () =>
            {
                Unload(() =>
                {
                    if (currentSession.DisplayLevelIndex + 1 < gameData.SkipReturningToMenuUntilLevel)
                    {
                        LoadingCurtain.LoadScene(GameConsts.SCENE_GAME);
                    }
                    else
                    {
                        LoadingCurtain.LoadScene(GameConsts.SCENE_MENU);
                    }
                });
            });
        }

        public static void LoadMenu(SimpleCallback unloadCallback = null)
        {
            Unload(() =>
            {
                LoadingCurtain.LoadScene(GameConsts.SCENE_MENU);

                unloadCallback?.Invoke();
            });
        }

        public static void Unload(SimpleCallback onUnloaded)
        {
            GameData gameData = GameData.Data;

            PUController.OnLevelEnded();

            SaveController.Save();

            levelController.UnloadLevel();

            int levelIndex = ActiveSession.Current.DisplayLevelIndex;
            if (levelIndex >= interstitialMinLevel)
            {
                AdsManager.ShowInterstitial((result) =>
                {
                    onUnloaded?.Invoke();
                }, "Complete");
            }
            else
            {
                onUnloaded?.Invoke();
            }
        }

        private void OnObjectTouched()
        {
            ActivateGame();

            RaycastController.OnObjectTouched -= OnObjectTouched;
        }

        public static void ActivateGame()
        {
            if (isGameActivated)
                return;

            isGameActivated = true;

            levelController.OnGameActivated();
        }

        private static void UnloadStatic()
        {
            isGameActivated = false;
            isGameFinished = false;
            isRevived = false;
        }
    }
}