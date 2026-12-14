using System;
using System.Collections.Generic;
using Enzeun.SO;
using MoreMountains.Feedbacks;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Enzeun.Runtime
{
    /// <summary>
    /// 보스 공격을 받는 플레이어 창구. 보스는 이 목록(<see cref="All"/>)만 보고 플레이어를 찾는다.
    /// 패링 판정과 날아가기는 플레이어 자신이 처리한다(내 화면에서 즉시). 보스는 결과만 받는다.
    /// 멀티플레이: 보스가 "충돌 시각"을 RPC로 보내고, 각자 자기 플레이어(<see cref="Local"/>)만 판정해 결과를 돌려보낸다.
    /// 다른 사람의 플레이어(<see cref="IsLocal"/> false)는 체력·날아가기를 네트워크에서 받아 보여 주기만 한다.
    /// </summary>
    public class PlayerCombatant : MonoBehaviour
    {
        #region Registry

        private static readonly List<PlayerCombatant> Registered = new List<PlayerCombatant>();

        /// <summary>지금 켜져 있는 모든 플레이어(내 것과 다른 사람 것 모두).</summary>
        public static IReadOnlyList<PlayerCombatant> All => Registered;

        /// <summary>내 플레이어. 아직 생기지 않았으면 null.</summary>
        public static PlayerCombatant Local { get; private set; }

        /// <summary>내 플레이어가 바뀔 때만 발생한다(이전, 다음). HUD가 이걸 보고 연결한다.</summary>
        public static event Action<PlayerCombatant, PlayerCombatant> LocalChanged;

        /// <summary>내 플레이어인지. 다른 사람의 플레이어면 판정·입력을 하지 않는다.</summary>
        [ShowInInspector, ReadOnly, LabelText("내 플레이어")]
        public bool IsLocal { get; private set; } = true;

        private void OnEnable()
        {
            if (_motor == null)
            {
                _motor = GetComponent<PlayerMotor>();
            }

            if (!Registered.Contains(this))
            {
                Registered.Add(this);
            }
        }

        private void OnDisable()
        {
            Registered.Remove(this);
            if (Local == this)
            {
                SetLocal(null);
            }
        }

        /// <summary>
        /// 네트워크 생성 시 누구 것인지 정한다(<see cref="PlayerNetwork"/>가 부른다).
        /// </summary>
        public void MarkOwnership(bool isLocal)
        {
            IsLocal = isLocal;
            if (isLocal)
            {
                SetLocal(this);
            }
            else if (Local == this)
            {
                SetLocal(null);
            }
        }

        private static void SetLocal(PlayerCombatant next)
        {
            if (Local == next)
            {
                return;
            }

            PlayerCombatant prev = Local;
            Local = next;
            LocalChanged?.Invoke(prev, next);
        }

        /// <summary>
        /// 도메인 리로드를 끈 Play 모드에서 이전 판의 플레이어가 남지 않게 비운다.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRegistry()
        {
            Registered.Clear();
            Local = null;
            LocalChanged = null;
        }

        #endregion

        #region Stomp

        [BoxGroup("참조"), SerializeField, Required, LabelText("전투 수치")]
        private CombatData _combatData;

        [BoxGroup("참조"), SerializeField, Required, LabelText("플레이어 수치")]
        private PlayerData _playerData;

        [BoxGroup("참조"), SerializeField, Required, LabelText("체력")]
        private PlayerHealth _health;

        [BoxGroup("참조"), SerializeField, Required, LabelText("패링")]
        private PlayerParry _parry;

        [BoxGroup("참조"), SerializeField, Required, LabelText("래그돌")]
        private PlayerRagdoll _ragdoll;

        [BoxGroup("참조"), SerializeField, Required, LabelText("숟가락")]
        private PlayerSpoon _spoon;

        [BoxGroup("참조"), SerializeField, Required, LabelText("공격")]
        private SpoonAttack _attack;

        [BoxGroup("참조"), SerializeField, Required, LabelText("네트워크")]
        private PlayerNetwork _network;

        [BoxGroup("참조"), SerializeField, Required, LabelText("성장")]
        private PlayerGrowth _growth;

        [BoxGroup("참조"), SerializeField, LabelText("패링 성공 피드백 (Feel)")]
        private MMF_Player _parryFeedbacks;

        [BoxGroup("참조"), SerializeField, LabelText("성급한 패링 실패 피드백 (Feel, 나만)")]
        private MMF_Player _parryEarlyFeedbacks;

        [BoxGroup("참조"), SerializeField, LabelText("피함 피드백 (Feel, 나만, 선택)")]
        [Tooltip("꼬리 휩쓸기를 점프로 넘거나 불바다를 엄폐물 뒤에서 버텼을 때.")]
        private MMF_Player _dodgeFeedbacks;

        private PlayerMotor _motor;

        /// <summary>땅에서 떨어져 있는지(점프 중). 꼬리 휩쓸기 판정용.</summary>
        public bool IsAirborne => _motor != null && !_motor.IsGrounded;

        /// <summary>서 있는 플레이어인지(다운·날아가는 중이 아님). 호스트가 브레스·급강하 목표를 고를 때 쓴다(남의 플레이어도 됨).</summary>
        public bool IsStanding => isActiveAndEnabled && !_health.IsDown && !_ragdoll.IsFlung;

        /// <summary>꼬리·불바다를 피했다. 내 화면에서만 부른다.</summary>
        public void NotifyDodged()
        {
            if (_dodgeFeedbacks != null)
            {
                _dodgeFeedbacks.PlayFeedbacks();
            }
        }

        /// <summary>패링 성공 횟수가 바뀔 때만 발생한다(이전, 다음). HUD 문구용.</summary>
        public event Action<int, int> ParrySuccessCountChanged;

        /// <summary>날아간 횟수가 바뀔 때만 발생한다(이전, 다음).</summary>
        public event Action<int, int> FlungCountChanged;

        [ShowInInspector, ReadOnly, LabelText("패링 성공 횟수")]
        public int ParrySuccessCount { get; private set; }

        /// <summary>마지막으로 패링에 성공한 시각(Time.time). 성장 "받아치기"가 쓴다.</summary>
        public float LastParrySuccessTime { get; private set; } = float.NegativeInfinity;

        [ShowInInspector, ReadOnly, LabelText("날아간 횟수")]
        public int FlungCount { get; private set; }

        public PlayerHealth Health => _health;
        public PlayerRagdoll Ragdoll => _ragdoll;
        public PlayerSpoon Spoon => _spoon;
        public SpoonAttack Attack => _attack;
        public PlayerNetwork Network => _network;
        public PlayerGrowth Growth => _growth;

        /// <summary>발 구르기 판정 대상인지. 내 플레이어만, 이미 날아가는 중이거나 다운이면 빠진다.</summary>
        public bool CanReceiveStomp => IsLocal && isActiveAndEnabled && !_health.IsDown && !_ragdoll.IsFlung;

        /// <summary>
        /// 발 구르기 결과를 처리하고 패링 성공 여부를 돌려준다.
        /// 늦은 입력 허용 시간이 지난 뒤에 불러야 한다.
        /// </summary>
        /// <param name="impactCenter">발이 떨어진 곳.</param>
        /// <param name="impactTime">발이 땅에 닿은 시각(Time.time).</param>
        /// <param name="isUnderFoot">발에 깔렸는지. 깔리면 패링해도 날아간다(임시 규칙).</param>
        /// <param name="strike">공격 정보. 패링할 수 없는 공격(회피)은 범위 안이면 무조건 날아간다. 판정 창은 난이도 값.</param>
        /// <param name="hitsToDown">난이도의 "이 횟수만큼 맞으면 다운". 1대 피해량을 정한다.</param>
        public bool ResolveStomp(Vector3 impactCenter, float impactTime, bool isUnderFoot, BossStrike strike, int hitsToDown)
        {
            bool isParryable = strike.IsParryable;
            bool isParried = isParryable && !isUnderFoot && _parry.IsParrySuccess(impactTime, strike.WarnDuration, strike.LateGrace);
            if (isParried)
            {
                SetParrySuccessCount(ParrySuccessCount + 1);
                LastParrySuccessTime = Time.time;
                if (_parryFeedbacks != null)
                {
                    _parryFeedbacks.PlayFeedbacks();
                }

                return true;
            }

            // 너무 일찍 눌러서 실패했으면 그걸 알 수 있게 따로 알린다(패링 박자 익히기용).
            if (isParryable && !isUnderFoot && _parry.LastResultWasEarly && _parryEarlyFeedbacks != null)
            {
                _parryEarlyFeedbacks.PlayFeedbacks();
            }

            PlayerStats stats = _growth.Stats;
            // 1대 피해 = 기본 체력 ÷ (난이도의 다운 횟수 + "한 대 더 버티기"). 2026-12-15 사용자 결정: 캐주얼 3대, 하드 2대, 코리안 1대.
            int hits = Mathf.Max(1, hitsToDown + stats.ExtraHits);
            int damage = Mathf.CeilToInt(_health.BaseMaxHp / (float)hits);
            if (strike.Pattern == BossAttackPattern.Wipe)
            {
                // 코리안 즉사기: 엄폐하지 못하면 바로 다운.
                damage = int.MaxValue / 2;
            }

            // 날아가는 세기 = 기본 × (1 − "낙법").
            _health.TakeDamage(damage);
            float flingScale = 1f - stats.BreakfallReduction;
            _ragdoll.Fling(this, CalculateKnockback(impactCenter) * flingScale);
            SetFlungCount(FlungCount + 1);
            return false;
        }

        private Vector3 CalculateKnockback(Vector3 impactCenter)
        {
            Vector3 away = Vector3.ProjectOnPlane(transform.position - impactCenter, Vector3.up);
            if (away.sqrMagnitude < 0.01f)
            {
                away = -transform.forward;
            }

            // 바깥쪽 방향을 위로 KnockbackAngle만큼 세운다. 축 = away × up 이라 양수 각도가 위쪽이다.
            Vector3 axis = Vector3.Cross(away.normalized, Vector3.up);
            Vector3 direction = Quaternion.AngleAxis(_combatData.KnockbackAngle, axis) * away.normalized;
            return direction * _combatData.KnockbackForce;
        }

        private void SetParrySuccessCount(int next)
        {
            int prev = ParrySuccessCount;
            ParrySuccessCount = next;
            ParrySuccessCountChanged?.Invoke(prev, next);
        }

        private void SetFlungCount(int next)
        {
            int prev = FlungCount;
            FlungCount = next;
            FlungCountChanged?.Invoke(prev, next);
        }

        #endregion

        #region Revive

        /// <summary>부활 진행(동료 타격 수)이 바뀔 때만 발생한다(이전, 다음).</summary>
        public event Action<int, int> ReviveProgressChanged;

        [ShowInInspector, ReadOnly, LabelText("부활 진행")]
        public int ReviveProgress { get; private set; }

        private int _reviveReduction;

        /// <summary>일어나는 데 필요한 동료 타격 수. 이번 다운 동안 때린 사람 중 가장 큰 성장 값을 쓴다.</summary>
        public int RequiredReviveHits => Mathf.Max(2, _playerData.ReviveHits - _reviveReduction);

        /// <summary>
        /// 동료가 쓰러진 나를 숟가락으로 때렸다. 정해진 수를 채우면 일어난다.
        /// </summary>
        public void ReceiveReviveHit(int hitReduction)
        {
            // 살리는 사람의 "숟가락 심폐소생" 성장만큼 필요한 타수를 줄인다(최소 2타).
            _reviveReduction = Mathf.Max(_reviveReduction, hitReduction);
            if (!_health.IsDown)
            {
                return;
            }

            SetReviveProgress(ReviveProgress + 1);
            if (ReviveProgress >= RequiredReviveHits)
            {
                SetReviveProgress(0);
                _reviveReduction = 0;
                _health.Revive();
            }
        }

        /// <summary>
        /// 혼자 플레이 중이고 자동 부활이 켜져 있는지. 이때는 다운돼도 패배하지 않는다.
        /// </summary>
        public bool UsesSoloAutoRevive => Registered.Count == 1 && _playerData.SoloAutoReviveDelay > 0f;

        [ShowInInspector, ReadOnly, LabelText("다운 경과(초)")]
        public float DownElapsed { get; private set; }

        private void Update()
        {
            CheckBowling();
            UpdateDown();
        }

        private void UpdateDown()
        {
            // 다른 사람의 체력은 그 사람 컴퓨터가 정한다. 여기서는 내 플레이어만 처리한다.
            if (!IsLocal || !_health.IsDown)
            {
                DownElapsed = 0f;
                return;
            }

            DownElapsed += Time.deltaTime;
            if (UsesSoloAutoRevive && DownElapsed >= _playerData.SoloAutoReviveDelay)
            {
                DownElapsed = 0f;
                SetReviveProgress(0);
                _health.Revive();
            }
        }

        private void SetReviveProgress(int next)
        {
            if (ReviveProgress == next)
            {
                return;
            }

            int prev = ReviveProgress;
            ReviveProgress = next;
            ReviveProgressChanged?.Invoke(prev, next);
        }

        #endregion

        #region Bowling

        /// <summary>몸 중심 높이(발에서 m). 날아오는 래그돌 골반과 거리를 잰다.</summary>
        private const float BodyCenterHeight = 0.9f;

        /// <summary>
        /// 래그돌 볼링(GDD 제안, 2026-12-11 사용자 결정): 빠르게 날아오는 동료 래그돌에 맞으면 나도 날아간다.
        /// 맞은 사람 컴퓨터가 판정한다(내 화면에 보이는 동료 래그돌 기준). 날아가기는 기존 동기화(FlingRpc)로 남에게 보인다.
        /// 물리 충돌(레이어 6/7)은 켜지 않고 거리로만 본다. 맞은 나도 래그돌이 되므로 연쇄로 이어질 수 있다.
        /// </summary>
        private void CheckBowling()
        {
            if (!_combatData.BowlingEnabled || !CanReceiveStomp)
            {
                return;
            }

            Vector3 center = transform.position + Vector3.up * BodyCenterHeight;
            float radiusSqr = _combatData.BowlingRadius * _combatData.BowlingRadius;
            float minSpeedSqr = _combatData.BowlingMinSpeed * _combatData.BowlingMinSpeed;

            for (int i = 0; i < Registered.Count; i++)
            {
                PlayerCombatant other = Registered[i];
                if (other == this)
                {
                    continue;
                }

                RagdollBody body = other.Ragdoll.CurrentBody;
                if (body == null)
                {
                    continue;
                }

                Rigidbody pelvis = body.Pelvis;
                Vector3 velocity = pelvis.linearVelocity;
                if (velocity.sqrMagnitude < minSpeedSqr || (pelvis.position - center).sqrMagnitude > radiusSqr)
                {
                    continue;
                }

                GetBowled(velocity);
                return;
            }
        }

        private void GetBowled(Vector3 incomingVelocity)
        {
            Vector3 velocity = incomingVelocity * _combatData.BowlingSpeedTransfer;
            velocity.y = Mathf.Max(velocity.y, _combatData.BowlingMinUpSpeed);

            // 날아가기 세기는 보스 넉백보다 세지 않게 자른다(연쇄로 점점 세지는 것 방지).
            velocity = Vector3.ClampMagnitude(velocity, _combatData.KnockbackForce);

            if (_combatData.BowlingDamage > 0)
            {
                _health.TakeDamage(_combatData.BowlingDamage);
            }

            _ragdoll.Fling(this, velocity);
            SetFlungCount(FlungCount + 1);

#if UNITY_EDITOR
            Debug.Log($"[PlayerCombatant] : 래그돌 볼링에 맞음 {velocity}");
#endif
        }

        #endregion
    }
}
