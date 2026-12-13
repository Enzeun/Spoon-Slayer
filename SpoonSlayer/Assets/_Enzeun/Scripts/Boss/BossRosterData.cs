using System.Collections.Generic;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Enzeun.SO
{
    /// <summary>
    /// 보스 순서 목록. GDD "보스 해금과 선택"(확정 2026-12-11):
    /// - 보스는 순서대로 해금된다. 1번을 깨야 2번이 열린다.
    /// - 파티 전원이 해금한 보스만 시작할 수 있다.
    /// 지금은 바위 거인 1마리뿐이다. 보스를 추가하면 이 목록 순서 = 해금 순서다.
    /// </summary>
    [CreateAssetMenu(fileName = "BossRoster", menuName = "Enzeun/Boss Roster")]
    public class BossRosterData : ScriptableObject
    {
        #region Roster

        [SerializeField, LabelText("보스 (해금 순서)"), ListDrawerSettings(ShowFoldout = false)]
        private List<BossData> _bosses = new List<BossData>();

        public IReadOnlyList<BossData> Bosses => _bosses;
        public int Count => _bosses.Count;

        public BossData Get(int index)
        {
            if (index < 0 || index >= _bosses.Count)
            {
                return null;
            }

            return _bosses[index];
        }

        /// <summary>
        /// 처음 깬 보스 수로 해금된 마지막 보스 번호(0부터). 0마리 깼으면 0번까지.
        /// </summary>
        public static int GetUnlockedIndex(int clearedCount)
        {
            return Mathf.Max(0, clearedCount);
        }

        #endregion
    }
}
