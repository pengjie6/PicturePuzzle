#pragma warning disable 0649

using UnityEngine;

namespace Watermelon
{
    [System.Serializable]
    public class LevelSkinData : AbstractSkinData
    {
        [SerializeField] BlocksVisualsData blocksVisualsData;
        public BlocksVisualsData BlocksVisualsData => blocksVisualsData;

        [Space]
        [SerializeField] string analyticsName;
        public string AnalyticsName => analyticsName;
    }
}