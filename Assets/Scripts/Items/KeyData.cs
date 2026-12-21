using UnityEngine;

namespace DungeonCore
{
    /// <summary>
    /// 열쇠. 잠긴 문(LockedDoorController)에 부딪히면 하나를 써서 연다.
    /// 그 층에서만 쓸모가 있다 - 다음 층으로 내려가면 남은 열쇠는 사라진다(DungeonBootstrap).
    /// 열쇠는 잠긴 문마다 하나씩, 잠긴 문을 지나지 않고 갈 수 있는 곳에 놓인다(SpawnPlanner).
    /// </summary>
    [CreateAssetMenu(menuName = "Dungeon/Key", fileName = "NewKey")]
    public class KeyData : ItemData
    {
        /// <summary>인스펙터에 열쇠 에셋이 지정되지 않았을 때 쓰는 기본 열쇠.</summary>
        public static KeyData CreateDefault()
        {
            var key = CreateInstance<KeyData>();
            key.name = "IronKey";
            key.itemName = "철 열쇠";
            key.description = "이 층의 잠긴 문 하나를 연다. 다른 층에서는 쓸모가 없다.";
            key.itemType = ItemType.Key;
            key.stackable = true;
            key.maxStack = 9;
            key.identifiedByDefault = true;
            return key;
        }
    }
}
