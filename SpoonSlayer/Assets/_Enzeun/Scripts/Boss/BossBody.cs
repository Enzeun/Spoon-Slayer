using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace Enzeun.Runtime
{
    /// <summary>
    /// 보스 몸 연출(공격 동작·자세)의 공통 창구. 2026-12-12 구조 변경(작업메모 2026-12-12):
    /// 패턴 고르기·네트워크·판정은 <see cref="BossStompPattern"/>이 맡고, 보스마다 다른 "몸이 어떻게 움직이나"만 여기서 나눈다.
    /// - 바위 거인: <see cref="GolemBody"/> (프리미티브 다리 트윈 + 사람 형태 IK 모델)
    /// - 레드 드래곤: <see cref="DragonBody"/> (프리미티브 몸 트윈, 나중에 애니메이션 모델로 바꿀 자리)
    /// 공격 한 번의 순서: <see cref="PrepareStrike"/> → <see cref="RaiseAsync"/> → (엇박이면 <see cref="FeintAsync"/>)
    /// → 빛 전조 → <see cref="SlamAsync"/> → 충돌. 시간은 패턴이 정하고, 몸은 주어진 시간 안에 동작만 끝낸다.
    /// </summary>
    public abstract class BossBody : MonoBehaviour
    {
        #region Body

        /// <summary>공격 지점 수(다리·발톱·꼬리 등). 호스트가 공격마다 이 중 하나를 고른다.</summary>
        public abstract int StrikePointCount { get; }

        /// <summary>공격 종류에 맞는 공격 지점 번호를 고른다. 호스트에서만 부른다.</summary>
        public virtual byte PickStrikePoint(BossAttackPattern pattern)
        {
            return (byte)Random.Range(0, Mathf.Max(1, StrikePointCount));
        }

        /// <summary>충돌 중심(바닥 높이). 범위 표시·판정 기준.</summary>
        public abstract Vector3 GetImpactPoint(BossStrike strike);

        /// <summary>빛 전조를 붙일 곳.</summary>
        public abstract Transform GetFlashAnchor(BossStrike strike);

        /// <summary>공격을 시작하기 직전에 부른다(예: 드래곤이 목표 위로 날아가기 전 준비). 기본은 아무것도 안 한다.</summary>
        public virtual void PrepareStrike(BossStrike strike)
        {
        }

        /// <summary>공격 준비 동작(발 들기, 꼬리 당기기, 날아오르기). <paramref name="duration"/>초 안에 끝낸다.</summary>
        public abstract UniTask RaiseAsync(BossStrike strike, float duration, CancellationToken ct);

        /// <summary>엇박 속임 동작(반쯤 내렸다 다시 올리기). <paramref name="duration"/>초 안에 끝낸다.</summary>
        public abstract UniTask FeintAsync(BossStrike strike, float duration, CancellationToken ct);

        /// <summary>충돌 동작. <paramref name="duration"/>초 뒤가 충돌 시각이다.</summary>
        public abstract UniTask SlamAsync(BossStrike strike, float duration, CancellationToken ct);

        /// <summary>공격이 끊겼을 때(보스 처치 등) 기본 자세로 되돌린다.</summary>
        public abstract void ResetPose();

        /// <summary>그로기: 머리(약점)가 손이 닿는 높이로 내려온다.</summary>
        public abstract UniTask KneelAsync(CancellationToken ct);

        /// <summary>그로기가 끝나 일어난다.</summary>
        public abstract UniTask StandUpAsync(CancellationToken ct);

        /// <summary>처치 연출.</summary>
        public abstract UniTask FallAsync(CancellationToken ct);

        /// <summary>페이즈가 바뀌었다(드래곤 비행 등). 모든 컴퓨터에서 부른다. 기본은 아무것도 안 한다.</summary>
        public virtual void OnPhaseChanged(int prev, int next)
        {
        }

        /// <summary>2페이즈에서 땅에 머물게 하거나(true) 다시 날게 한다(false). 모든 컴퓨터에서 부른다. 기본은 아무것도 안 한다.</summary>
        public virtual void SetGroundHold(bool isHolding)
        {
        }

        #endregion
    }
}
