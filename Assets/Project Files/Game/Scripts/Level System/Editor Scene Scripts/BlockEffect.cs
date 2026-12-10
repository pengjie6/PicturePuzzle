using UnityEngine;

namespace Watermelon
{
    public class BlockEffect : MonoBehaviour
    {
        private static BlockEffect instance;
        public static BlockEffect Instance { get => instance; }

        [Hide] public bool showImageFields;
        [ShowIf("showImageFields")] public BlockColor color;
        [ShowIf("showImageFields")] public Sprite sprite;

        //[UnpackNested]
        public BlockEffectData[] data; // this should be public for [UnpackNested] to work
        public BlockEffectData[] Data { get => data; set => data = value; }
        public bool ShowImageFields { get => showImageFields; set => showImageFields = value; }

        public BlockEffect()
        {
            instance = this;
        }
    }
}
