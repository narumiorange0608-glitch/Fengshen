using UnityEngine;

namespace Fengshen
{
    [CreateAssetMenu(fileName = "FengshenSpriteLibrary", menuName = "Fengshen/Sprite Library")]
    public class FengshenSpriteLibrary : ScriptableObject
    {
        [Header("背景地图")]
        public Sprite background;

        [Header("我方角色")]
        public Sprite nezha;
        public Sprite jinXia;
        public Sprite jiaDing;

        [Header("敌方角色")]
        public Sprite xiaBing;
        public Sprite xieJiang;
        public Sprite yeCha;

        public Sprite GetUnitSprite(UnitKind kind)
        {
            switch (kind)
            {
                case UnitKind.Nezha: return nezha;
                case UnitKind.JinXia: return jinXia;
                case UnitKind.JiaDing: return jiaDing;
                case UnitKind.XiaBing: return xiaBing;
                case UnitKind.XieJiang: return xieJiang;
                case UnitKind.YeCha: return yeCha;
                default: return null;
            }
        }
    }
}
