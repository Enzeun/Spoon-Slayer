using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using Enzeun.SO;
using MoreMountains.Feedbacks;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Enzeun.Runtime
{
    /// <summary>
    /// 발 구르기 패턴과 전원 패링 그로기. GDD 원문 규칙:
    /// - 보스 공격은 맞기 직전에 빛이 번쩍이는 전조와 소리가 있다. 진지하게 연출한다.
    /// - 발 구르기를 범위 안의 모든 플레이어가 패링하면 보스가 무릎을 꿇는다(그로기).
    /// - 한 명이라도 실패하면 그로기는 없다. 범위 밖 플레이어는 판정에서 뺀다(제안).
    /// 시간 순서: 발 올리기 → 빛(충돌 ParryFlashLeadTime초 전) → 내려찍기 → 충돌 → 늦은 입력 허용만큼 기다린 뒤 판정.
    /// 패턴 판단은 호스트 몫이다. 2주차에는 이 컴포넌트를 호스트에서만 돌리고 충돌 시각을 RPC로 보낸다.
    /// </summary>
    public class BossStompPattern : MonoBehaviour
    {
        #region Pattern

        [BoxGroup("참조"), SerializeField, Required, LabelText("보스")]
        private BossController _boss;

        [BoxGroup("참조"), SerializeField, Required, LabelText("자세")]
        private BossVisual _visual;

        [BoxGroup("참조"), SerializeField, Required, LabelText("전투 수치")]
        private CombatData _combatData;

        [BoxGroup("참조"), SerializeField, Required, LabelText("구르는 다리")]
        private Transform _stompLeg;

        [BoxGroup("참조"), SerializeField, Required, LabelText("충돌 지점 (발바닥 중심)")]
        private Transform _impactPoint;

        [BoxGroup("전조"), SerializeField, Required, LabelText("빛 전조 라이트")]
        private Light _flashLight;

        [BoxGroup("전조"), SerializeField, Required, LabelText("빛 전조 구체")]
        private Transform _flashOrb;

        [BoxGroup("전조"), SerializeField, LabelText("빛 세기"), MinValue(0f)]
        private float _flashIntensity = 60f;

        [BoxGroup("전조"), SerializeField, LabelText("빛 지속(초)"), MinValue(0.01f)]
        private float _flashDuration = 0.35f;

        [BoxGroup("전조"), SerializeField, LabelText("발 들 때 피드백 (Feel, 선택)")]
        private MMF_Player _raiseFeedbacks;

        [BoxGroup("전조"), SerializeField, LabelText("빛 전조 피드백 (Feel, 선택)")]
        private MMF_Player _flashFeedbacks;

        [BoxGroup("충돌"), SerializeField, LabelText("충돌 피드백 (Feel)")]
        private MMF_Player _impactFeedbacks;

        [BoxGroup("충돌"), SerializeField, LabelText("발에 깔리는 반경(m) (임시)"), MinValue(0f)]
        private float _underFootRadius = 2f;

        [BoxGroup("그로기"), SerializeField, LabelText("그로기 시작 피드백 (Feel, 선택)")]
        private MMF_Player _groggyFeedbacks;

        /// <summary>발 구르기 결과가 나올 때마다 늘어난다(이전, 다음). 디버그·HUD용.</summary>
        public event Action<int, int> StompCountChanged;

        [ShowInInspector, ReadOnly, LabelText("발 구르기 횟수")]
        public int StompCount { get; private set; }

        [ShowInInspector, ReadOnly, LabelText("마지막 판정: 범위 안 인원")]
        public int LastInRangeCount { get; private set; }

        [ShowInInspector, ReadOnly, LabelText("마지막 판정: 패링 성공 인원")]
        public int LastParriedCount { get; private set; }

        /// <summary>다음 충돌 예정 시각(Time.time). 공격 중이 아니면 음수.</summary>
        public float PendingImpactTime { get; private set; } = -1f;

        private Vector3 _legBasePosition;
        private Vector3 _orbBaseScale;
        private readonly List<PlayerCombatant> _targets = new List<PlayerCombatant>();

        private void Awake()
        {
            _legBasePosition = _stompLeg.localPosition;
            _orbBaseScale = _flashOrb.localScale;
            HideFlash();
        }

        private void Start()
        {
            RunAsync(destroyCancellationToken).Forget();
        }

        private async UniTaskVoid RunAsync(CancellationToken ct)
        {
            await UniTask.Delay(TimeSpan.FromSeconds(_boss.Data.FirstStompDelay), cancellationToken: ct);

            while (!ct.IsCancellationRequested && !_boss.IsDead)
            {
                if (_boss.State != BossState.Normal)
                {
                    await UniTask.Yield(PlayerLoopTiming.Update, ct);
                    continue;
                }

                await StompAsync(ct);
                if (_boss.IsDead)
                {
                    return;
                }

                float interval = UnityEngine.Random.Range(_boss.Data.StompIntervalMin, _boss.Data.StompIntervalMax);
                await UniTask.Delay(TimeSpan.FromSeconds(interval), cancellationToken: ct);
            }
        }

        private async UniTask StompAsync(CancellationToken ct)
        {
            BossData data = _boss.Data;
            _boss.SetState(BossState.Stomping);

            // 1. 발 올리기 (느리고 무겁게)
            PlayFeedbacks(_raiseFeedbacks, _impactPoint.position);
            await _stompLeg
                .DOLocalMove(_legBasePosition + Vector3.up * data.StompRaiseHeight, data.StompRaiseDuration)
                .SetEase(Ease.OutQuad)
                .SetLink(gameObject)
                .ToUniTask(cancellationToken: ct);
            if (_boss.IsDead)
            {
                ResetLeg();
                return;
            }

            // 2. 빛 전조: 충돌 ParryFlashLeadTime초 전에 번쩍인다.
            float lead = _combatData.ParryFlashLeadTime;
            PendingImpactTime = Time.time + lead;
            PlayFlash();
            PlayFeedbacks(_flashFeedbacks, _impactPoint.position);

            float hold = Mathf.Max(0f, lead - data.StompSlamDuration);
            await UniTask.Delay(TimeSpan.FromSeconds(hold), cancellationToken: ct);

            // 3. 내려찍기
            await _stompLeg
                .DOLocalMove(_legBasePosition, data.StompSlamDuration)
                .SetEase(Ease.InQuad)
                .SetLink(gameObject)
                .ToUniTask(cancellationToken: ct);

            float impactTime = Time.time;
            PendingImpactTime = -1f;
            PlayFeedbacks(_impactFeedbacks, _impactPoint.position);

            // 4. 늦게 누른 패링까지 받아 준 뒤 판정한다.
            await UniTask.Delay(TimeSpan.FromSeconds(_combatData.ParryLateGrace), cancellationToken: ct);
            bool isAllParried = ResolveImpact(impactTime, data.StompRadius);

            if (_boss.IsDead)
            {
                return;
            }

            if (isAllParried)
            {
                await GroggyAsync(ct);
                return;
            }

            await UniTask.Delay(TimeSpan.FromSeconds(data.StompRecoverDuration), cancellationToken: ct);
            _boss.SetState(BossState.Normal);
        }

        /// <summary>
        /// 범위 안 플레이어마다 판정을 맡기고, 전원 패링했는지 돌려준다. 범위 안에 아무도 없으면 false.
        /// </summary>
        private bool ResolveImpact(float impactTime, float radius)
        {
            Vector3 center = _impactPoint.position;

            // 판정 중에 목록이 바뀔 수 있어(날아가면서 비활성 등) 복사해서 돈다.
            _targets.Clear();
            _targets.AddRange(PlayerCombatant.All);

            int inRange = 0;
            int parried = 0;
            for (int i = 0; i < _targets.Count; i++)
            {
                PlayerCombatant target = _targets[i];
                if (target == null || !target.CanReceiveStomp)
                {
                    continue;
                }

                float distance = Vector3.ProjectOnPlane(target.transform.position - center, Vector3.up).magnitude;
                if (distance > radius)
                {
                    continue;
                }

                inRange++;
                bool isUnderFoot = distance <= _underFootRadius;
                if (target.ResolveStomp(center, impactTime, isUnderFoot))
                {
                    parried++;
                }
            }

            LastInRangeCount = inRange;
            LastParriedCount = parried;
            int prev = StompCount;
            StompCount = prev + 1;
            StompCountChanged?.Invoke(prev, StompCount);

#if UNITY_EDITOR
            Debug.Log($"[BossStompPattern] : 발 구르기 판정 범위 안 {inRange}명, 패링 {parried}명");
#endif
            return inRange > 0 && parried == inRange;
        }

        private async UniTask GroggyAsync(CancellationToken ct)
        {
            _boss.SetState(BossState.Groggy);
            PlayFeedbacks(_groggyFeedbacks, _impactPoint.position);

            await _visual.KneelAsync(ct);
            await UniTask.Delay(TimeSpan.FromSeconds(_combatData.GroggyDuration), cancellationToken: ct);
            if (_boss.IsDead)
            {
                return;
            }

            await _visual.StandUpAsync(ct);
            _boss.SetState(BossState.Normal);
        }

        private void ResetLeg()
        {
            _stompLeg.localPosition = _legBasePosition;
            PendingImpactTime = -1f;
            HideFlash();
        }

        private static void PlayFeedbacks(MMF_Player feedbacks, Vector3 position)
        {
            if (feedbacks != null)
            {
                feedbacks.PlayFeedbacks(position);
            }
        }

        #endregion

        #region Flash

        private Sequence _flash;

        private void PlayFlash()
        {
            if (_flash != null && _flash.IsActive())
            {
                _flash.Kill();
            }

            _flashLight.enabled = true;
            _flashLight.intensity = 0f;
            _flashOrb.gameObject.SetActive(true);
            _flashOrb.localScale = Vector3.zero;

            // 번쩍: 빠르게 켜지고 천천히 꺼진다.
            float rise = _flashDuration * 0.2f;
            float fall = _flashDuration - rise;
            _flash = DOTween.Sequence()
                .Append(_flashLight.DOIntensity(_flashIntensity, rise))
                .Join(_flashOrb.DOScale(_orbBaseScale, rise).SetEase(Ease.OutBack))
                .Append(_flashLight.DOIntensity(0f, fall))
                .Join(_flashOrb.DOScale(Vector3.zero, fall).SetEase(Ease.InQuad))
                .OnComplete(HideFlash)
                .SetLink(gameObject);
        }

        private void HideFlash()
        {
            _flashLight.enabled = false;
            _flashOrb.gameObject.SetActive(false);
        }

        #endregion
    }
}
