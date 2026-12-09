using System;
using Enzeun.SO;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Enzeun.Runtime
{
    /// <summary>
    /// 보스 상태. 0번은 런타임 상태 규칙에 따라 Normal.
    /// </summary>
    public enum BossState
    {
        Normal = 0,
        Stomping = 1,
        Groggy = 2,
        Dead = 3,
    }

    /// <summary>
    /// 보스 체력과 상태의 유일한 주인. 보스 체력은 여기서만 바뀐다(CLAUDE.md 멀티플레이 규칙).
    /// 멀티플레이에서는 호스트만 <see cref="ApplyHit"/>을 실행하고, 클라이언트는 <see cref="RequestHit"/>으로 요청만 보낸다.
    /// 지금(1주차)은 네트워크가 없어 요청이 곧바로 적용된다.
    /// 데미지 숫자는 각자 화면에서 <see cref="CalculateDamage"/>로 먼저 계산해 바로 보여 준다.
    /// </summary>
    public class BossController : MonoBehaviour
    {
        #region Health

        [BoxGroup("참조"), SerializeField, Required, LabelText("보스 설정")]
        private BossData _data;

        [BoxGroup("참조"), SerializeField, Required, LabelText("전투 수치")]
        private CombatData _combatData;

        /// <summary>체력이 바뀔 때만 발생한다(이전, 다음).</summary>
        public event Action<int, int> HpChanged;

        /// <summary>팀 전체 숟가락질 횟수가 바뀔 때만 발생한다(이전, 다음).</summary>
        public event Action<int, int> TotalHitsChanged;

        [ShowInInspector, ReadOnly, LabelText("현재 체력")]
        public int Hp { get; private set; }

        [ShowInInspector, ReadOnly, LabelText("팀 숟가락질 횟수")]
        public int TotalHits { get; private set; }

        public BossData Data => _data;
        public int MaxHp => _data.MaxHp;
        public bool IsDead => State == BossState.Dead;

        private void Awake()
        {
            Hp = _data.MaxHp;
            TotalHits = 0;
            State = BossState.Normal;
        }

        /// <summary>
        /// 부위와 상태(그로기 배율)를 반영한 실제 데미지. 표시용 예측과 실제 적용이 같은 식을 쓴다.
        /// </summary>
        public int CalculateDamage(int baseDamage, BossHitbox hitbox)
        {
            float multiplier = 1f;
            if (hitbox != null)
            {
                multiplier *= hitbox.DamageMultiplier;
            }

            if (State == BossState.Groggy)
            {
                multiplier *= _combatData.GroggyDamageMultiplier;
            }

            return Mathf.Max(1, Mathf.RoundToInt(baseDamage * multiplier));
        }

        /// <summary>
        /// 클라이언트의 타격 요청. 2주차에 ServerRpc로 바뀌는 자리다.
        /// </summary>
        public void RequestHit(int baseDamage, BossHitbox hitbox)
        {
            ApplyHit(baseDamage, hitbox);
        }

        /// <summary>
        /// 실제로 체력을 깎는다. 호스트에서만 실행해야 한다.
        /// </summary>
        private void ApplyHit(int baseDamage, BossHitbox hitbox)
        {
            if (IsDead)
            {
                return;
            }

            int damage = CalculateDamage(baseDamage, hitbox);
            SetTotalHits(TotalHits + 1);
            SetHp(Hp - damage);

            if (Hp <= 0)
            {
                SetState(BossState.Dead);
            }
        }

        private void SetHp(int hp)
        {
            int next = Mathf.Clamp(hp, 0, _data.MaxHp);
            if (Hp == next)
            {
                return;
            }

            int prev = Hp;
            Hp = next;
            HpChanged?.Invoke(prev, next);
        }

        private void SetTotalHits(int totalHits)
        {
            if (TotalHits == totalHits)
            {
                return;
            }

            int prev = TotalHits;
            TotalHits = totalHits;
            TotalHitsChanged?.Invoke(prev, totalHits);
        }

        #endregion

        #region State

        /// <summary>상태가 바뀔 때만 발생한다(이전, 다음).</summary>
        public event Action<BossState, BossState> StateChanged;

        [ShowInInspector, ReadOnly, LabelText("현재 상태")]
        public BossState State { get; private set; }

        /// <summary>
        /// 패턴·그로기 처리가 상태를 바꿀 때 쓴다. 죽은 뒤에는 바뀌지 않는다.
        /// </summary>
        public void SetState(BossState next)
        {
            if (State == next || State == BossState.Dead)
            {
                return;
            }

            BossState prev = State;
            State = next;
            StateChanged?.Invoke(prev, next);
        }

        #endregion

        #region DebugTest

        [Button("체력 10%만 남기기 (테스트)"), BoxGroup("테스트")]
        private void DebugSetLowHp()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            SetHp(Mathf.CeilToInt(_data.MaxHp * 0.1f));
        }

        #endregion
    }
}
