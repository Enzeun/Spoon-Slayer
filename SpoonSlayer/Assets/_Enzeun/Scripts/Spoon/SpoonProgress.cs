using Enzeun.SO;
using UnityEngine;

namespace Enzeun.Runtime
{
    /// <summary>
    /// 판을 넘어 이어지는 숟가락 재질(이번 실행 동안만). 런타임 상태라 SO가 아니다.
    /// 강화가 영구(저장)인지는 GDD 미결정이라, 지금은 게임을 끄면 사라진다.
    /// </summary>
    public static class SpoonProgress
    {
        #region Progress

        /// <summary>다음 판에 들고 시작할 재질. None이면 각 플레이어의 시작 재질을 쓴다.</summary>
        public static SpoonMaterial CarriedMaterial { get; private set; } = SpoonMaterial.None;

        public static void Carry(SpoonMaterial material)
        {
            CarriedMaterial = material;
        }

        /// <summary>
        /// 도메인 리로드를 끈 Play 모드에서도 실행마다 흙수저부터 시작하게 비운다.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetProgress()
        {
            CarriedMaterial = SpoonMaterial.None;
        }

        #endregion
    }
}
