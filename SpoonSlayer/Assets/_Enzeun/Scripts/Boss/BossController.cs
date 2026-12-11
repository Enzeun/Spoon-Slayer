using System;
using Enzeun.SO;
using Sirenix.OdinInspector;
using Unity.Netcode;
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
    /// 호스트만 <see cref="ApplyHit"/>으로 체력을 깎고, 체력·팀 타격 수·상태는 NetworkVariable로 모두에게 퍼진다.
    /// 클라이언트는 <see cref="RequestHit"/>으로 요청만 보낸다(호스트 자신도 같은 길을 탄다).
    /// 데미지 숫자는 각자 화면에서 <see cref="CalculateDamage"/>로 먼저 계산해 바로 보여 준다.
    /// 프로토타입 신뢰 모델: 클라이언트가 계산한 데미지를 그대로 받는다(친구끼리 협동이라 검증 생략).
    /// </summary>
    public class BossController : NetworkBehaviour
    {
        #region Health

        [BoxGroup("참조"), SerializeField, Required, LabelText("보스 설정")]
        private BossData _data;

        [BoxGroup("참조"), SerializeField, Required, LabelText("전투 수치")]
        private CombatData _combatData;

        /// <summary>체력이 바뀔 때만 발생한다(이전, 다음). 모든 컴퓨터에서 발생한다.</summary>
        public event Action<int, int> HpChanged;

        /// <summary>팀 전체 숟가락질 횟수가 바뀔 때만 발생한다(이전, 다음). 모든 컴퓨터에서 발생한다.</summary>
        public event Action<int, int> TotalHitsChanged;

        private readonly NetworkVariable<int> _hp = new NetworkVariable<int>();
        private readonly NetworkVariable<int> _totalHits = new NetworkVariable<int>();

        [ShowInInspector, ReadOnly, LabelText("현재 체력")]
        public int Hp { get; private set; }

        [ShowInInspector, ReadOnly, LabelText("팀 숟가락질 횟수")]
        public int TotalHits { get; private set; }

        public BossData Data => _data;
        public int MaxHp => _data.MaxHp;
        public bool IsDead => State == BossState.Dead;

        private void Awake()
        {
            // 네트워크가 붙기 전에도 HUD가 그릴 수 있게 기본값을 넣어 둔다.
            Hp = _data.MaxHp;
            TotalHits = 0;
            State = BossState.Normal;
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                _hp.Value = _data.MaxHp;
                _totalHits.Value = 0;
                _state.Value = BossState.Normal;
            }

            _hp.OnValueChanged += OnHpValueChanged;
            _totalHits.OnValueChanged += OnTotalHitsValueChanged;
            _state.OnValueChanged += OnStateValueChanged;

            // 늦게 들어온 사람도 현재 값으로 맞춘다.
            ApplyHp(_hp.Value);
            ApplyTotalHits(_totalHits.Value);
            ApplyState(_state.Value);
        }

        public override void OnNetworkDespawn()
        {
            _hp.OnValueChanged -= OnHpValueChanged;
            _totalHits.OnValueChanged -= OnTotalHitsValueChanged;
            _state.OnValueChanged -= OnStateValueChanged;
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
        /// 타격 요청. 내 화면에서 계산한 데미지를 호스트에 보낸다.
        /// </summary>
        public void RequestHit(int baseDamage, BossHitbox hitbox)
        {
            if (!IsSpawned)
            {
                return;
            }

            HitRpc(CalculateDamage(baseDamage, hitbox));
        }

        [Rpc(SendTo.Server)]
        private void HitRpc(int damage)
        {
            ApplyHit(damage);
        }

        /// <summary>
        /// 실제로 체력을 깎는다. 호스트에서만 실행된다.
        /// </summary>
        private void ApplyHit(int damage)
        {
            if (IsDead || damage <= 0)
            {
                return;
            }

            _totalHits.Value = _totalHits.Value + 1;
            _hp.Value = Mathf.Clamp(_hp.Value - damage, 0, _data.MaxHp);

            if (_hp.Value <= 0)
            {
                SetState(BossState.Dead);
            }
        }

        private void OnHpValueChanged(int prev, int next)
        {
            ApplyHp(next);
        }

        private void OnTotalHitsValueChanged(int prev, int next)
        {
            ApplyTotalHits(next);
        }

        private void ApplyHp(int hp)
        {
            if (Hp == hp)
            {
                return;
            }

            int prev = Hp;
            Hp = hp;
            HpChanged?.Invoke(prev, hp);
        }

        private void ApplyTotalHits(int totalHits)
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

        /// <summary>상태가 바뀔 때만 발생한다(이전, 다음). 모든 컴퓨터에서 발생한다.</summary>
        public event Action<BossState, BossState> StateChanged;

        private readonly NetworkVariable<BossState> _state = new NetworkVariable<BossState>();

        [ShowInInspector, ReadOnly, LabelText("현재 상태")]
        public BossState State { get; private set; }

        /// <summary>
        /// 패턴·그로기 처리가 상태를 바꿀 때 쓴다. 호스트에서만 효과가 있고, 죽은 뒤에는 바뀌지 않는다.
        /// </summary>
        public void SetState(BossState next)
        {
            if (!IsServer || _state.Value == next || _state.Value == BossState.Dead)
            {
                return;
            }

            _state.Value = next;
        }

        private void OnStateValueChanged(BossState prev, BossState next)
        {
            ApplyState(next);
        }

        private void ApplyState(BossState next)
        {
            if (State == next)
            {
                return;
            }

            BossState prev = State;
            State = next;
            StateChanged?.Invoke(prev, next);
        }

        #endregion

        #region DebugTest

        [Button("체력 10%만 남기기 (테스트, 호스트)"), BoxGroup("테스트")]
        private void DebugSetLowHp()
        {
            if (!Application.isPlaying || !IsServer)
            {
                return;
            }

            _hp.Value = Mathf.CeilToInt(_data.MaxHp * 0.1f);
        }

        #endregion
    }
}
