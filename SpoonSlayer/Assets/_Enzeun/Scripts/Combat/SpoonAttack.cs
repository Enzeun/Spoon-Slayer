using System;
using DamageNumbersPro;
using Enzeun.SO;
using MoreMountains.Feedbacks;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Enzeun.Runtime
{
    /// <summary>
    /// 좌클릭 연타 공격. GDD 원문 규칙:
    /// - 클릭할 때마다 1타. 클릭 속도가 곧 화력이다.
    /// - 초당 타수 상한(제안 10)을 넘는 클릭은 버린다. 오토클리커와 손목 보호.
    /// - 한 대에 "1" 같은 작은 숫자가 튀어나온다.
    /// - 성장으로 자동 공격을 해금하면 좌클릭을 누르고 있어도 단계 속도로 때린다. 연타와 합쳐도 상한을 넘지 않는다(2026-12-11 확정).
    /// - 1타 데미지 = 기본 데미지 + 성장 "1타 데미지"(재질은 외형).
    /// 내 타격 연출·데미지 숫자는 로컬에서 즉시 처리하고, 보스에는 요청만 보낸다(CLAUDE.md 멀티플레이 규칙).
    /// </summary>
    public class SpoonAttack : MonoBehaviour
    {
        #region Attack

        [BoxGroup("참조"), SerializeField, Required, LabelText("전투 수치")]
        private CombatData _combatData;

        [BoxGroup("참조"), SerializeField, Required, LabelText("입력")]
        private PlayerInputReader _input;

        [BoxGroup("참조"), SerializeField, Required, LabelText("숟가락")]
        private PlayerSpoon _spoon;

        [BoxGroup("참조"), SerializeField, Required, LabelText("조준 기준(카메라 받침)")]
        private Transform _aimOrigin;

        [BoxGroup("참조"), SerializeField, Required, LabelText("성장")]
        private PlayerGrowth _growth;

        [BoxGroup("참조"), SerializeField, LabelText("네트워크 (남에게 타격 소리 알림)")]
        private PlayerNetwork _network;

        [BoxGroup("참조"), SerializeField, LabelText("전투 (받아치기용, 비면 부모에서 찾음)")]
        private PlayerCombatant _combatant;

        [BoxGroup("참조"), SerializeField, LabelText("맞힐 레이어")]
        private LayerMask _hitMask = ~0;

        /// <summary>휘두른 횟수(빗나감 포함)가 바뀔 때만 발생한다(이전, 다음). 손 연출용.</summary>
        public event Action<int, int> SwingCountChanged;

        /// <summary>보스를 맞힌 횟수가 바뀔 때만 발생한다(이전, 다음). 개인 기록용.</summary>
        public event Action<int, int> HitCountChanged;

        [ShowInInspector, ReadOnly, LabelText("휘두른 횟수")]
        public int SwingCount { get; private set; }

        [ShowInInspector, ReadOnly, LabelText("맞힌 횟수")]
        public int HitCount { get; private set; }

        /// <summary>성장을 반영한 1타 기본 데미지(부위·그로기 배율 전).</summary>
        public int BaseDamage => _combatData.BaseHitDamage + _growth.Stats.HitDamageBonus;

        private float _nextSwingTime;
        private float _lastSwingTime = float.NegativeInfinity;

        private void Awake()
        {
            if (_combatant == null)
            {
                _combatant = GetComponentInParent<PlayerCombatant>();
            }
        }

        private void OnDisable()
        {
            _nextSwingTime = 0f;
            _lastSwingTime = float.NegativeInfinity;
        }

        private void Update()
        {
            PlayerIntent intent = _input.Intent;
            bool isClick = intent.AttackPressed;
            float autoRate = _growth.Stats.AutoAttackRate;
            bool isAuto = !isClick && intent.IsAttackHeld && autoRate > 0f;
            if (!isClick && !isAuto)
            {
                return;
            }

            // 상한을 넘는 클릭은 모아 두지 않고 버린다. 자동 공격은 마지막 타격에서 단계 간격이 지나야 한다.
            if (Time.time < _nextSwingTime)
            {
                return;
            }

            if (isAuto && Time.time < _lastSwingTime + 1f / autoRate)
            {
                return;
            }

            _lastSwingTime = Time.time;
            _nextSwingTime = Time.time + 1f / _combatData.MaxHitsPerSecond;
            Swing();
        }

        private void Swing()
        {
            SetSwingCount(SwingCount + 1);

            bool isHit = Physics.Raycast(
                _aimOrigin.position,
                _aimOrigin.forward,
                out RaycastHit hit,
                _combatData.HitRange + _growth.Stats.ReachBonus,
                _hitMask,
                QueryTriggerInteraction.Ignore);

            if (!isHit)
            {
                return;
            }

            if (TryReviveTeammate(hit))
            {
                PlayFeedbacks(_hitFeedbacks, hit.point);
                return;
            }

            if (!hit.collider.TryGetComponent(out BossHitbox hitbox) || hitbox.Boss.IsDead)
            {
                PlayFeedbacks(_missFeedbacks, hit.point);
                return;
            }

            // 약점 몰이(2026-12-15 실험): 보호막 다리는 "0"만 뜨고 튕긴다. 연타 손맛은 남기고 "저쪽이야" 신호가 된다.
            if (hitbox.Boss.IsShielded(hitbox))
            {
                SpawnDamageNumber(0, false);
                PlayFeedbacks(_shieldFeedbacks != null ? _shieldFeedbacks : _missFeedbacks, hit.point);
                return;
            }

            int shownDamage = hitbox.Boss.CalculateDamage(BaseDamage, hitbox, _growth.Stats);
            shownDamage = ApplyGrowthBonuses(shownDamage, out bool isJackpot);

            SetHitCount(HitCount + 1);
            SpawnDamageNumber(shownDamage, isJackpot);
            PlayFeedbacks(_hitFeedbacks, hit.point);
            if (_network != null)
            {
                _network.SendHitSound(hit.point);
            }

            hitbox.Boss.RequestHit(shownDamage);
        }

        /// <summary>
        /// 성장 "받아치기"(패링 성공 직후 데미지 +비율)와 "대박 숟가락"(확률로 배율)을 적용한다. 2026-12-15.
        /// </summary>
        private int ApplyGrowthBonuses(int damage, out bool isJackpot)
        {
            PlayerStats stats = _growth.Stats;
            float result = damage;
            if (stats.CounterBonus > 0f && _combatant != null
                && Time.time - _combatant.LastParrySuccessTime <= _combatData.CounterDuration)
            {
                result *= 1f + stats.CounterBonus;
            }

            isJackpot = stats.JackpotChance > 0f && UnityEngine.Random.value < stats.JackpotChance;
            if (isJackpot)
            {
                result *= _combatData.JackpotMultiplier;
            }

            return Mathf.Max(damage, Mathf.RoundToInt(result));
        }

        /// <summary>
        /// 쓰러진 동료의 래그돌을 때리면 부활 타격으로 센다(GDD 제안: 부활도 숟가락질).
        /// </summary>
        private bool TryReviveTeammate(RaycastHit hit)
        {
            Rigidbody body = hit.rigidbody;
            if (body == null)
            {
                return false;
            }

            RagdollBody ragdoll = body.GetComponentInParent<RagdollBody>();
            if (ragdoll == null || ragdoll.Owner == null || ragdoll.Owner.gameObject == gameObject)
            {
                return false;
            }

            if (!ragdoll.Owner.Health.IsDown)
            {
                return false;
            }

            // 부활은 쓰러진 사람의 컴퓨터가 정한다. 주인에게 타격을 알린다.
            ragdoll.Owner.Network.RequestReviveHit(_aimOrigin.forward, _growth.Stats.ReviveHitReduction);
            return true;
        }

        private void SetSwingCount(int next)
        {
            int prev = SwingCount;
            SwingCount = next;
            SwingCountChanged?.Invoke(prev, next);
        }

        private void SetHitCount(int next)
        {
            int prev = HitCount;
            HitCount = next;
            HitCountChanged?.Invoke(prev, next);
        }

        #endregion

        #region Feedback

        [BoxGroup("연출"), SerializeField, LabelText("데미지 숫자 프리팹")]
        private DamageNumber _damageNumberPrefab;

        [BoxGroup("연출"), SerializeField, LabelText("대박 숫자 프리팹 (비면 일반 숫자)")]
        private DamageNumber _jackpotNumberPrefab;

        [BoxGroup("연출"), SerializeField, LabelText("데미지 숫자 거리 (조준점 앞, m)")]
        [Tooltip("맞은 자리 대신 화면 가운데(조준점) 앞 이 거리에 숫자를 띄운다. 보스 몸에 가려지지 않게 하려고(2026-12-15).")]
        private float _damageNumberDistance = 1.6f;

        [BoxGroup("연출"), SerializeField, LabelText("데미지 숫자 흩어짐 (좌우·위, m)")]
        private Vector2 _damageNumberSpread = new Vector2(0.35f, 0.25f);

        [BoxGroup("연출"), SerializeField, LabelText("보스 타격 피드백 (Feel)")]
        private MMF_Player _hitFeedbacks;

        [SerializeField, LabelText("보호막에 막힘 연출 (없으면 헛침 연출)")]
        private MMF_Player _shieldFeedbacks;

        [BoxGroup("연출"), SerializeField, LabelText("보스 아닌 곳 타격 피드백 (Feel, 선택)")]
        private MMF_Player _missFeedbacks;

        /// <summary>
        /// 데미지 숫자를 화면 기준으로 띄운다. 조준점 앞에서 좌우·위로 조금 흩어지고, 카메라를 따라다녀 화면에서 벗어나지 않는다.
        /// </summary>
        private void SpawnDamageNumber(int damage, bool isJackpot)
        {
            DamageNumber prefab = _damageNumberPrefab;
            if (isJackpot && _jackpotNumberPrefab != null)
            {
                prefab = _jackpotNumberPrefab;
            }

            if (prefab == null)
            {
                return;
            }

            Vector3 offset = _aimOrigin.right * UnityEngine.Random.Range(-_damageNumberSpread.x, _damageNumberSpread.x)
                + _aimOrigin.up * UnityEngine.Random.Range(0f, _damageNumberSpread.y);
            Vector3 position = _aimOrigin.position + _aimOrigin.forward * _damageNumberDistance + offset;
            prefab.Spawn(position, damage, _aimOrigin);
        }

        private void PlayFeedbacks(MMF_Player feedbacks, Vector3 position)
        {
            if (feedbacks == null)
            {
                return;
            }

            feedbacks.PlayFeedbacks(position);
        }

        #endregion
    }
}
