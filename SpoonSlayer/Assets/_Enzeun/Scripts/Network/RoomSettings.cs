using Enzeun.SO;
using UnityEngine;

namespace Enzeun.Runtime
{
    /// <summary>
    /// 방장이 정한 방 설정(호스트 컴퓨터에서만 의미가 있다). 씬이 바뀌어도 남아야 해서 정적 값이다.
    /// GDD(확정 2026-12-11):
    /// - 난이도는 방장이 방을 만들 때 정하고, 방이 있는 동안 바뀌지 않는다.
    /// - 대기실에서 방장이 해금된 보스 중 하나를 고른다.
    /// 다른 사람은 이 값을 직접 읽지 않고, 대기실·보스가 NetworkVariable로 받은 값을 본다.
    /// </summary>
    public static class RoomSettings
    {
        #region Room

        /// <summary>방 난이도. 방을 만들기 전에는 None(보스는 캐주얼로 본다).</summary>
        public static GameDifficulty Difficulty { get; private set; } = GameDifficulty.None;

        /// <summary>대기실에서 고른 보스 번호(BossRosterData 순서).</summary>
        public static int SelectedBossIndex { get; private set; }

        /// <summary>판이 시작될 때의 인원. 판 도중에는 바뀌지 않는다(GDD: 인원 보정은 시작할 때 한 번만).</summary>
        public static int MatchPlayerCount { get; private set; } = 1;

        public static void SetDifficulty(GameDifficulty difficulty)
        {
            Difficulty = difficulty;
        }

        public static void SetSelectedBoss(int index)
        {
            SelectedBossIndex = Mathf.Max(0, index);
        }

        public static void SetMatchPlayerCount(int count)
        {
            MatchPlayerCount = Mathf.Clamp(count, 1, 4);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Difficulty = GameDifficulty.None;
            SelectedBossIndex = 0;
            MatchPlayerCount = 1;
        }

        #endregion
    }
}
