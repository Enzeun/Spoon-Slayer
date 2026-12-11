using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using Enzeun.SO;
using MoreMountains.Feedbacks;
using Sirenix.OdinInspector;
using Unity.Netcode;
using UnityEngine;

namespace Enzeun.Runtime
{
    /// <summary>
    /// 보스 다리 공격 패턴(발 구르기·연속·엇박·회피)과 전원 패링 그로기. GDD 원문 규칙:
    /// - 보스 공격은 맞기 직전에 빛이 번쩍이는 전조와 소리가 있다. 진지하게 연출한다.
    /// - 발 구르기를 범위 안의 모든 플레이어가 패링하면 보스가 무릎을 꿇는다(그로기).
    /// - 한 명이라도 실패하면 그로기는 없다. 범위 밖 플레이어는 판정에서 뺀다(제안).
    /// - 판정은 각자 자기 화면에서 한다(온라인 지연 때문). 호스트는 공격이 떨어지는 시각만 알려 준다.
    /// 사용자 결정(2026-12-11):
    /// - 빛이 켜져 있는 동안 = 패링 판정 창.
    /// - 연속 공격은 범위 안 전원이 전부 패링해야 그로기.
    /// - 회피 공격은 빨간 빛, 넓은 범위, 도망갈 시간이 충분해야 한다. 패링 불가, 그로기 없음.
    /// - 모든 공격은 바닥에 빨간 범위 표시를 띄운다.
    /// - 왼다리·오른다리 중 내려찍기마다 랜덤으로 공격한다.
    /// 내려찍기 한 번의 시간 순서: 범위 표시·발 올리기 → (엇박이면 속임 동작) → 빛 켜짐(충돌 WarnDuration초 전)
    /// → 내려찍기 → 충돌 → 늦은 입력 허용 끝(빛 꺼짐) → 판정.
    /// 네트워크 흐름:
    /// 1. 호스트가 패턴과 내려찍기마다의 충돌 시각(서버 시간)을 정해 모두에게 보낸다(<see cref="PlayAttackRpc"/>).
    /// 2. 모두가 그 시각에 맞춰 같은 연출을 재생하고, 각자 자기 플레이어만 판정해 호스트에 보고한다(<see cref="ReportStrikeRpc"/>).
    /// 3. 호스트가 보고를 모아 그로기를 정하고 모두에게 알린다(<see cref="KneelRpc"/>, <see cref="StandUpRpc"/>).
    /// 클래스 이름은 씬 연결을 유지하려고 그대로 둔다(발 구르기만 있던 시절의 이름).
    /// </summary>
    public class BossStompPattern : NetworkBehaviour
    {
        #region Pattern

        [BoxGroup("참조"), SerializeField, Required, LabelText("보스")]
        private BossController _boss;

        [BoxGroup("참조"), SerializeField, Required, LabelText("자세")]
        private BossVisual _visual;

        [BoxGroup("참조"), SerializeField, Required, LabelText("전투 수치")]
        private CombatData _combatData;

        [BoxGroup("참조"), SerializeField, LabelText("공격하는 다리")]
        [Tooltip("내려찍기마다 이 중 하나를 랜덤으로 고른다. 빛 전조(라이트·구체)는 고른 다리로 옮겨 붙는다.")]
        private BossLeg[] _legs;

        [BoxGroup("전조"), SerializeField, Required, LabelText("빛 전조 라이트")]
        private Light _flashLight;

        [BoxGroup("전조"), SerializeField, Required, LabelText("빛 전조 구체")]
        private Transform _flashOrb;

        [BoxGroup("전조"), SerializeField, LabelText("빛 세기"), MinValue(0f)]
        private float _flashIntensity = 60f;

        [BoxGroup("전조"), SerializeField, LabelText("빛 켜지는 시간(초)"), MinValue(0.01f)]
        [Tooltip("판정 창이 열리는 순간부터 이 시간 동안 최대 밝기까지 올라간다. 판정 창 길이에는 영향 없음.")]
        private float _flashRiseTime = 0.05f;

        [BoxGroup("전조"), SerializeField, LabelText("빛 꺼지는 시간(초)"), MinValue(0.01f)]
        [Tooltip("판정 창이 닫힌 뒤(충돌 + 늦은 입력 허용) 이 시간 동안 꺼진다. 꺼지는 중에는 판정이 이미 끝났다.")]
        private float _flashFadeTime = 0.1f;

        [BoxGroup("전조"), SerializeField, LabelText("회피 공격 빛 색")]
        private Color _escapeFlashColor = new Color(1f, 0.1f, 0.05f);

        [BoxGroup("전조"), SerializeField, LabelText("발 들 때 피드백 (Feel, 선택)")]
        private MMF_Player _raiseFeedbacks;

        [BoxGroup("전조"), SerializeField, LabelText("빛 전조 피드백 (Feel, 선택)")]
        private MMF_Player _flashFeedbacks;

        [BoxGroup("범위 표시"), SerializeField, Required, LabelText("바닥 범위 표시 (원판)")]
        [Tooltip("지름 1m 원판(Y 두께는 그대로 둔다). 콜라이더 없이. 공격마다 반경에 맞춰 크기를 바꾼다.")]
        private Renderer _areaIndicator;

        [BoxGroup("범위 표시"), SerializeField, LabelText("패링 가능 공격 색")]
        private Color _areaColor = new Color(1f, 0.1f, 0.05f, 0.25f);

        [BoxGroup("범위 표시"), SerializeField, LabelText("회피 공격 색")]
        private Color _escapeAreaColor = new Color(1f, 0f, 0f, 0.5f);

        [BoxGroup("범위 표시"), SerializeField, LabelText("바닥에서 띄우는 높이(m)"), MinValue(0f)]
        private float _areaGroundOffset = 0.03f;

        [BoxGroup("범위 표시"), SerializeField, LabelText("펼쳐지는 시간(초)"), MinValue(0.01f)]
        private float _areaGrowDuration = 0.25f;

        [BoxGroup("충돌"), SerializeField, LabelText("충돌 피드백 (Feel)")]
        private MMF_Player _impactFeedbacks;

        [BoxGroup("충돌"), SerializeField, LabelText("발에 깔리는 반경(m) (임시)"), MinValue(0f)]
        private float _underFootRadius = 2f;

        [BoxGroup("그로기"), SerializeField, LabelText("그로기 시작 피드백 (Feel, 선택)")]
        private MMF_Player _groggyFeedbacks;

        [BoxGroup("네트워크"), SerializeField, LabelText("판정 보고 기다리는 시간(초) (임시)"), MinValue(0f)]
        [Tooltip("마지막 충돌 + 늦은 입력 허용이 지난 뒤, 클라이언트 보고가 도착하기를 이만큼 더 기다린다. 핑보다 길어야 한다.")]
        private float _reportWait = 0.5f;

        /// <summary>공격 결과가 나올 때마다 늘어난다(이전, 다음). 호스트에서만 발생한다.</summary>
        public event Action<int, int> StompCountChanged;

        [ShowInInspector, ReadOnly, LabelText("공격 횟수")]
        public int StompCount { get; private set; }

        [ShowInInspector, ReadOnly, LabelText("마지막 공격 패턴")]
        public BossAttackPattern LastPattern { get; private set; }

        [ShowInInspector, ReadOnly, LabelText("마지막 판정: 범위 안 인원")]
        public int LastInRangeCount { get; private set; }

        [ShowInInspector, ReadOnly, LabelText("마지막 판정: 전부 패링한 인원")]
        public int LastParriedCount { get; private set; }

        /// <summary>패링 실패로 그로기를 놓쳤을 때 모두에게 발생한다. 인자는 실패한 사람의 클라이언트 ID 목록.</summary>
        public event Action<ulong[]> ParryBlamed;

        private Vector3[] _legBasePositions;
        private int _activeLeg;
        private Vector3 _flashLocalPosition;
        private Quaternion _flashLocalRotation;
        private Vector3 _orbBaseScale;
        private Color _flashBaseColor;
        private Renderer _orbRenderer;
        private Color _orbBaseColor;
        private MaterialPropertyBlock _block;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private void Awake()
        {
            _legBasePositions = new Vector3[_legs.Length];
            for (int i = 0; i < _legs.Length; i++)
            {
                _legBasePositions[i] = _legs[i].Leg.localPosition;
            }

            // 빛 전조는 다리 기준 같은 자리(발등 앞)에 붙인다. 다리끼리 좌우 대칭이라 같은 로컬 위치를 쓴다.
            _flashLocalPosition = _flashLight.transform.localPosition;
            _flashLocalRotation = _flashLight.transform.localRotation;
            _orbBaseScale = _flashOrb.localScale;
            _flashBaseColor = _flashLight.color;
            _block = new MaterialPropertyBlock();

            _orbRenderer = _flashOrb.GetComponent<Renderer>();
            if (_orbRenderer != null && _orbRenderer.sharedMaterial != null && _orbRenderer.sharedMaterial.HasProperty(BaseColorId))
            {
                _orbBaseColor = _orbRenderer.sharedMaterial.GetColor(BaseColorId);
            }
            else
            {
                _orbRenderer = null;
            }

            HideFlash();
            HideArea();
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                RunAsync(destroyCancellationToken).Forget();
            }
        }

        #endregion

        #region Server

        private int _attackId;
        private int _reportAttackId = -1;
        private readonly Dictionary<ulong, bool> _reports = new Dictionary<ulong, bool>();
        private BossAttackPattern _forcedPattern;

        private double ServerNow => NetworkManager.ServerTime.Time;

        /// <summary>
        /// 다음 공격 패턴을 지정한다(테스트용, 호스트만). None이면 비율대로 고른다.
        /// </summary>
        [Button("다음 패턴 지정 (호스트)"), BoxGroup("테스트")]
        public void ForceNextPattern(BossAttackPattern pattern)
        {
            _forcedPattern = pattern;
        }

        private async UniTaskVoid RunAsync(CancellationToken ct)
        {
            await UniTask.Delay(TimeSpan.FromSeconds(_boss.Data.FirstStompDelay), cancellationToken: ct);

            while (!ct.IsCancellationRequested && !_boss.IsDead && IsSpawned)
            {
                if (_boss.State != BossState.Normal)
                {
                    await UniTask.Yield(PlayerLoopTiming.Update, ct);
                    continue;
                }

                await ServerAttackAsync(PickPattern(), ct);
                if (_boss.IsDead)
                {
                    return;
                }

                float interval = UnityEngine.Random.Range(_boss.Data.StompIntervalMin, _boss.Data.StompIntervalMax);
                await UniTask.Delay(TimeSpan.FromSeconds(interval), cancellationToken: ct);
            }
        }

        /// <summary>BossData의 패턴 비율대로 고른다. 비율이 모두 0이면 발 구르기.</summary>
        private BossAttackPattern PickPattern()
        {
            if (_forcedPattern != BossAttackPattern.None)
            {
                BossAttackPattern forced = _forcedPattern;
                _forcedPattern = BossAttackPattern.None;
                return forced;
            }

            BossData data = _boss.Data;
            float total = data.StompWeight + data.ComboWeight + data.OffBeatWeight + data.EscapeWeight;
            if (total <= 0f)
            {
                return BossAttackPattern.Stomp;
            }

            float roll = UnityEngine.Random.value * total;
            if (roll < data.StompWeight)
            {
                return BossAttackPattern.Stomp;
            }

            roll -= data.StompWeight;
            if (roll < data.ComboWeight)
            {
                return BossAttackPattern.Combo;
            }

            roll -= data.ComboWeight;
            if (roll < data.OffBeatWeight)
            {
                return BossAttackPattern.OffBeat;
            }

            return BossAttackPattern.Escape;
        }

        /// <summary>
        /// 패턴의 내려찍기 타이밍을 만든다. 첫 내려찍기는 지금부터 발 드는 시간 뒤에 시작한다.
        /// </summary>
        private BossStrike[] BuildStrikes(BossAttackPattern pattern)
        {
            BossData data = _boss.Data;
            float window = _combatData.ParryWindow;
            double firstWarnStart = ServerNow + data.StompRaiseDuration;

            switch (pattern)
            {
                case BossAttackPattern.Combo:
                {
                    int count = UnityEngine.Random.Range(data.ComboCountMin, Mathf.Max(data.ComboCountMin, data.ComboCountMax) + 1);

                    // 앞 공격에 누른 입력이 다음 공격의 '성급한 패링'으로 잡히지 않게 최소 간격을 둔다.
                    float minReraise = _combatData.ParryLateGrace + _combatData.ParryEarlyLockout + 0.1f;
                    float reraise = Mathf.Max(data.ComboReraiseDuration, minReraise);

                    var strikes = new BossStrike[count];
                    double impact = firstWarnStart + window;
                    for (int i = 0; i < count; i++)
                    {
                        strikes[i] = MakeParryableStrike(impact, 0f);
                        impact += reraise + window;
                    }

                    return strikes;
                }
                case BossAttackPattern.OffBeat:
                {
                    float pause = UnityEngine.Random.Range(data.OffBeatPauseMin, Mathf.Max(data.OffBeatPauseMin, data.OffBeatPauseMax));
                    float feint = data.OffBeatFeintDuration + pause;
                    return new[] { MakeParryableStrike(firstWarnStart + feint + window, feint) };
                }
                case BossAttackPattern.Escape:
                {
                    var strike = new BossStrike
                    {
                        ImpactTime = firstWarnStart + data.EscapeWarnDuration,
                        WarnDuration = data.EscapeWarnDuration,
                        FeintDuration = 0f,
                        Radius = data.EscapeRadius,
                        IsParryable = false
                    };
                    return new[] { strike };
                }
                default:
                    return new[] { MakeParryableStrike(firstWarnStart + window, 0f) };
            }
        }

        private BossStrike MakeParryableStrike(double impactTime, float feintDuration)
        {
            return new BossStrike
            {
                ImpactTime = impactTime,
                WarnDuration = _combatData.ParryWindow,
                FeintDuration = feintDuration,
                Radius = _boss.Data.StompRadius,
                IsParryable = true
            };
        }

        private async UniTask ServerAttackAsync(BossAttackPattern pattern, CancellationToken ct)
        {
            BossData data = _boss.Data;
            _boss.SetState(BossState.Stomping);

            _attackId++;
            _reportAttackId = _attackId;
            _reports.Clear();

            BossStrike[] strikes = BuildStrikes(pattern);

            // 내려찍기마다 다리를 랜덤으로 고른다(2026-12-11 사용자 결정).
            for (int i = 0; i < strikes.Length; i++)
            {
                strikes[i].LegIndex = (byte)UnityEngine.Random.Range(0, _legs.Length);
            }

            LastPattern = pattern;
            PlayAttackRpc(_attackId, pattern, strikes);

            // 모두의 판정 보고가 도착할 때까지 기다린다.
            // 람다: 이번 공격의 판정 시각(resolveTime)을 캡처해야 해서 쓴다.
            double resolveTime = strikes[strikes.Length - 1].ImpactTime + _combatData.ParryLateGrace + _reportWait;
            await UniTask.WaitUntil(() => ServerNow >= resolveTime || _boss.IsDead, cancellationToken: ct);

            _reportAttackId = -1;
            if (_boss.IsDead)
            {
                return;
            }

            if (TallyReports(pattern))
            {
                await ServerGroggyAsync(ct);
                return;
            }

            SendBlame(pattern);

            await UniTask.Delay(TimeSpan.FromSeconds(data.StompRecoverDuration), cancellationToken: ct);
            _boss.SetState(BossState.Normal);
        }

        /// <summary>
        /// 범위 안에 한 번이라도 들어온 사람이 모두, 들어온 내려찍기를 전부 패링했는지.
        /// 범위 안에 아무도 없거나 회피 공격이면 false. 보고가 늦게 온 사람은 범위 밖으로 본다.
        /// </summary>
        private bool TallyReports(BossAttackPattern pattern)
        {
            int inRange = _reports.Count;
            int parried = 0;
            foreach (bool isAllParried in _reports.Values)
            {
                if (isAllParried)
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
            Debug.Log($"[BossStompPattern] : {pattern} 판정 범위 안 {inRange}명, 전부 패링 {parried}명");
#endif
            return pattern != BossAttackPattern.Escape && inRange > 0 && parried == inRange;
        }

        /// <summary>
        /// 패링 실패로 그로기를 놓쳤으면 실패한 사람 목록을 모두에게 알린다(GDD 제안: 실패 범인 표시).
        /// 회피 공격은 막는 공격이 아니라서 알리지 않는다.
        /// </summary>
        private void SendBlame(BossAttackPattern pattern)
        {
            if (pattern == BossAttackPattern.Escape)
            {
                return;
            }

            List<ulong> failed = new List<ulong>();
            foreach (KeyValuePair<ulong, bool> report in _reports)
            {
                if (!report.Value)
                {
                    failed.Add(report.Key);
                }
            }

            if (failed.Count > 0)
            {
                BlameRpc(failed.ToArray());
            }
        }

        [Rpc(SendTo.Everyone)]
        private void BlameRpc(ulong[] failedClientIds)
        {
            // 결과 화면 "오늘의 범인" 기록: 내 플레이어가 지목됐으면 내가 센다.
            PlayerCombatant local = PlayerCombatant.Local;
            if (local != null && local.Network != null && Array.IndexOf(failedClientIds, local.Network.OwnerClientId) >= 0)
            {
                local.Network.IncreaseBlamedCount();
            }

            ParryBlamed?.Invoke(failedClientIds);
        }

        [Rpc(SendTo.Server)]
        private void ReportStrikeRpc(int attackId, bool isParried, RpcParams rpcParams = default)
        {
            // 이미 판정이 끝난 공격의 늦은 보고는 버린다.
            if (attackId != _reportAttackId)
            {
                return;
            }

            // 한 번이라도 실패하면 그 사람은 실패로 남는다.
            ulong sender = rpcParams.Receive.SenderClientId;
            bool wasAllParried = !_reports.TryGetValue(sender, out bool prev) || prev;
            _reports[sender] = wasAllParried && isParried;
        }

        private async UniTask ServerGroggyAsync(CancellationToken ct)
        {
            _boss.SetState(BossState.Groggy);
            KneelRpc();

            await UniTask.Delay(TimeSpan.FromSeconds(_boss.Data.KneelDuration + _combatData.GroggyDuration), cancellationToken: ct);
            if (_boss.IsDead)
            {
                return;
            }

            StandUpRpc();
            await UniTask.Delay(TimeSpan.FromSeconds(_boss.Data.KneelDuration * 1.5f), cancellationToken: ct);
            _boss.SetState(BossState.Normal);
        }

        #endregion

        #region Client

        private CancellationTokenSource _attackCts;

        public override void OnDestroy()
        {
            CancelAttack();
            base.OnDestroy();
        }

        [Rpc(SendTo.Everyone)]
        private void PlayAttackRpc(int attackId, BossAttackPattern pattern, BossStrike[] strikes)
        {
            CancelAttack();
            _attackCts = CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken);

            // 서버 시간을 내 Time.time으로 바꾸는 차이. 호스트는 0이다.
            float toLocal = Time.time - (float)NetworkManager.ServerTime.Time;
            PlayAttackAsync(attackId, strikes, toLocal, _attackCts.Token).Forget();
        }

        private async UniTaskVoid PlayAttackAsync(int attackId, BossStrike[] strikes, float toLocal, CancellationToken ct)
        {
            for (int i = 0; i < strikes.Length; i++)
            {
                BossStrike strike = strikes[i];
                float impactTime = (float)strike.ImpactTime + toLocal;
                bool isAlive = await PlayStrikeAsync(strike, impactTime, ct);

                // 내려찍는 도중에 보스가 죽었으면 판정하지 않는다(처치 연출 중에 날아가는 것 방지).
                if (!isAlive || _boss.IsDead)
                {
                    return;
                }

                ResolveLocalImpact(attackId, impactTime, strike);
            }
        }

        /// <summary>
        /// 내려찍기 한 번의 연출. 보스가 도중에 죽으면 false.
        /// </summary>
        private async UniTask<bool> PlayStrikeAsync(BossStrike strike, float impactTime, CancellationToken ct)
        {
            BossData data = _boss.Data;
            float warnStart = impactTime - strike.WarnDuration;
            float feintStart = warnStart - strike.FeintDuration;
            float topHeight = data.StompRaiseHeight;

            // 1. 바닥 범위 표시 + 발 올리기. 늦게 받은 만큼 빨리 올린다.
            SelectLeg(strike.LegIndex);
            ShowArea(strike.Radius, strike.IsParryable);
            PlayFeedbacks(_raiseFeedbacks, ImpactPosition);
            await MoveLegAsync(topHeight, feintStart - Time.time, Ease.OutQuad, ct);
            if (_boss.IsDead)
            {
                ResetLeg();
                return false;
            }

            // 2. 엇박: 발을 반쯤 내렸다가 다시 올리고, 빛 없이 잠깐 멈춘다.
            if (strike.FeintDuration > 0f)
            {
                float motion = Mathf.Min(data.OffBeatFeintDuration, strike.FeintDuration);
                await MoveLegAsync(topHeight * 0.4f, motion * 0.45f, Ease.InQuad, ct);
                await MoveLegAsync(topHeight, motion * 0.55f, Ease.OutQuad, ct);
                await WaitUntilAsync(warnStart, ct);
            }

            // 3. 빛 전조. 패링 가능하면 판정 창이 닫힐 때까지(충돌 + 늦은 입력 허용), 회피 공격은 빨간 빛으로 충돌까지.
            float litEnd = strike.IsParryable ? impactTime + _combatData.ParryLateGrace : impactTime;
            Color flashColor = strike.IsParryable ? _flashBaseColor : _escapeFlashColor;
            PlayFlash(litEnd - Time.time, flashColor);
            PlayFeedbacks(_flashFeedbacks, ImpactPosition);

            await WaitUntilAsync(impactTime - data.StompSlamDuration, ct);

            // 4. 내려찍기
            await MoveLegAsync(0f, Mathf.Clamp(impactTime - Time.time, 0.02f, data.StompSlamDuration), Ease.InQuad, ct);
            PlayFeedbacks(_impactFeedbacks, ImpactPosition);
            HideArea();

            // 5. 늦게 누른 패링까지 받아 준다. 판정 기준은 정해진 충돌 시각이다.
            if (strike.IsParryable)
            {
                await UniTask.Delay(TimeSpan.FromSeconds(_combatData.ParryLateGrace), cancellationToken: ct);
            }

            return true;
        }

        /// <summary>지금 공격하는 다리의 충돌 지점(발바닥 중심).</summary>
        private Vector3 ImpactPosition => _legs[_activeLeg].ImpactPoint.position;

        /// <summary>
        /// 공격할 다리를 정하고 빛 전조를 그 다리로 옮긴다. 범위 밖 번호는 0~마지막으로 자른다.
        /// </summary>
        private void SelectLeg(int legIndex)
        {
            _activeLeg = Mathf.Clamp(legIndex, 0, _legs.Length - 1);

            Transform flash = _flashLight.transform;
            flash.SetParent(_legs[_activeLeg].Leg, false);
            flash.localPosition = _flashLocalPosition;
            flash.localRotation = _flashLocalRotation;
        }

        private UniTask MoveLegAsync(float height, float duration, Ease ease, CancellationToken ct)
        {
            return _legs[_activeLeg].Leg
                .DOLocalMove(_legBasePositions[_activeLeg] + Vector3.up * height, Mathf.Max(0.02f, duration))
                .SetEase(ease)
                .SetLink(gameObject)
                .ToUniTask(cancellationToken: ct);
        }

        private static UniTask WaitUntilAsync(float time, CancellationToken ct)
        {
            float wait = Mathf.Max(0f, time - Time.time);
            return UniTask.Delay(TimeSpan.FromSeconds(wait), cancellationToken: ct);
        }

        /// <summary>
        /// 내 플레이어가 범위 안이면 판정을 맡기고 결과를 호스트에 보고한다. 범위 밖이면 보고하지 않는다.
        /// </summary>
        private void ResolveLocalImpact(int attackId, float impactTime, BossStrike strike)
        {
            PlayerCombatant target = PlayerCombatant.Local;
            if (target == null || !target.CanReceiveStomp)
            {
                return;
            }

            Vector3 center = ImpactPosition;
            float distance = Vector3.ProjectOnPlane(target.transform.position - center, Vector3.up).magnitude;
            if (distance > strike.Radius)
            {
                return;
            }

            bool isUnderFoot = distance <= _underFootRadius;
            bool isParried = target.ResolveStomp(center, impactTime, isUnderFoot, strike.IsParryable);
            ReportStrikeRpc(attackId, isParried);
        }

        [Rpc(SendTo.Everyone)]
        private void KneelRpc()
        {
            PlayFeedbacks(_groggyFeedbacks, ImpactPosition);
            _visual.KneelAsync(destroyCancellationToken).Forget();
        }

        [Rpc(SendTo.Everyone)]
        private void StandUpRpc()
        {
            _visual.StandUpAsync(destroyCancellationToken).Forget();
        }

        private void CancelAttack()
        {
            if (_attackCts == null)
            {
                return;
            }

            _attackCts.Cancel();
            _attackCts.Dispose();
            _attackCts = null;
        }

        private void ResetLeg()
        {
            for (int i = 0; i < _legs.Length; i++)
            {
                _legs[i].Leg.localPosition = _legBasePositions[i];
            }

            HideFlash();
            HideArea();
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

        /// <summary>
        /// 빛을 켜서 <paramref name="litDuration"/>초 동안 유지한 뒤 끈다. 패링 가능한 공격은 켜져 있는 시간이 곧 판정 창이다.
        /// </summary>
        private void PlayFlash(float litDuration, Color color)
        {
            if (_flash != null && _flash.IsActive())
            {
                _flash.Kill();
            }

            _flashLight.color = color;
            _flashLight.enabled = true;
            _flashLight.intensity = 0f;
            _flashOrb.gameObject.SetActive(true);
            _flashOrb.localScale = Vector3.zero;
            SetOrbColor(color == _flashBaseColor ? _orbBaseColor : color);

            // 빠르게 켜지고 → 판정 창 동안 최대 밝기 유지 → 창이 닫히면 빠르게 꺼진다.
            float rise = Mathf.Min(_flashRiseTime, Mathf.Max(0.01f, litDuration));
            float hold = Mathf.Max(0f, litDuration - rise);
            _flash = DOTween.Sequence()
                .Append(_flashLight.DOIntensity(_flashIntensity, rise))
                .Join(_flashOrb.DOScale(_orbBaseScale, rise).SetEase(Ease.OutBack))
                .AppendInterval(hold)
                .Append(_flashLight.DOIntensity(0f, _flashFadeTime))
                .Join(_flashOrb.DOScale(Vector3.zero, _flashFadeTime).SetEase(Ease.InQuad))
                .OnComplete(HideFlash)
                .SetLink(gameObject);
        }

        private void SetOrbColor(Color color)
        {
            if (_orbRenderer == null)
            {
                return;
            }

            _orbRenderer.GetPropertyBlock(_block);
            _block.SetColor(BaseColorId, color);
            _orbRenderer.SetPropertyBlock(_block);
        }

        private void HideFlash()
        {
            _flashLight.enabled = false;
            _flashOrb.gameObject.SetActive(false);
        }

        #endregion

        #region Area

        private Tween _areaTween;

        /// <summary>
        /// 충돌 지점 바닥에 반경 <paramref name="radius"/>m 원을 펼친다. 충돌할 때 <see cref="HideArea"/>로 끈다.
        /// </summary>
        private void ShowArea(float radius, bool isParryable)
        {
            if (_areaTween != null && _areaTween.IsActive())
            {
                _areaTween.Kill();
            }

            Transform area = _areaIndicator.transform;
            Vector3 center = ImpactPosition;
            area.position = new Vector3(center.x, transform.position.y + _areaGroundOffset, center.z);

            // 부모 크기와 상관없이 세계 기준 지름이 2r이 되게 한다.
            Vector3 parentScale = area.parent != null ? area.parent.lossyScale : Vector3.one;
            float diameter = radius * 2f;
            var target = new Vector3(diameter / parentScale.x, area.localScale.y, diameter / parentScale.z);
            area.localScale = new Vector3(0f, target.y, 0f);

            _areaIndicator.GetPropertyBlock(_block);
            _block.SetColor(BaseColorId, isParryable ? _areaColor : _escapeAreaColor);
            _areaIndicator.SetPropertyBlock(_block);
            _areaIndicator.gameObject.SetActive(true);

            _areaTween = area.DOScale(target, _areaGrowDuration).SetEase(Ease.OutCubic).SetLink(gameObject);
        }

        private void HideArea()
        {
            if (_areaTween != null && _areaTween.IsActive())
            {
                _areaTween.Kill();
            }

            if (_areaIndicator != null)
            {
                _areaIndicator.gameObject.SetActive(false);
            }
        }

        #endregion
    }
}
