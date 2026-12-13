using System.Threading;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Enzeun.Runtime
{
    /// <summary>
    /// 바위 거인 몸. 다리 프리미티브를 트윈으로 올렸다 내려찍고, 자세(무릎 꿇기 등)는 <see cref="BossVisual"/>에 맡긴다.
    /// 보이는 모델(Rock Golem)은 <see cref="BossModelRig"/>가 IK로 이 프리미티브를 따라간다.
    /// 2026-12-12: BossStompPattern 안에 있던 다리 코드를 그대로 옮겼다(동작 같음).
    /// </summary>
    public class GolemBody : BossBody
    {
        #region Legs

        [BoxGroup("참조"), SerializeField, Required, LabelText("보스")]
        private BossController _boss;

        [BoxGroup("참조"), SerializeField, Required, LabelText("자세")]
        private BossVisual _visual;

        [BoxGroup("참조"), SerializeField, LabelText("공격하는 다리")]
        [Tooltip("내려찍기마다 이 중 하나를 랜덤으로 고른다(2026-12-11 사용자 결정).")]
        private BossLeg[] _legs;

        private Vector3[] _legBasePositions;
        private int _activeLeg;

        public override int StrikePointCount => _legs.Length;

        private void Awake()
        {
            _legBasePositions = new Vector3[_legs.Length];
            for (int i = 0; i < _legs.Length; i++)
            {
                _legBasePositions[i] = _legs[i].Leg.localPosition;
            }
        }

        public override Vector3 GetImpactPoint(BossStrike strike)
        {
            return _legs[ClampLeg(strike.PointIndex)].ImpactPoint.position;
        }

        public override Transform GetFlashAnchor(BossStrike strike)
        {
            return _legs[ClampLeg(strike.PointIndex)].Leg;
        }

        public override void PrepareStrike(BossStrike strike)
        {
            _activeLeg = ClampLeg(strike.PointIndex);
        }

        public override UniTask RaiseAsync(BossStrike strike, float duration, CancellationToken ct)
        {
            return MoveLegAsync(_boss.Data.StompRaiseHeight, duration, Ease.OutQuad, ct);
        }

        public override async UniTask FeintAsync(BossStrike strike, float duration, CancellationToken ct)
        {
            float top = _boss.Data.StompRaiseHeight;
            await MoveLegAsync(top * 0.4f, duration * 0.45f, Ease.InQuad, ct);
            await MoveLegAsync(top, duration * 0.55f, Ease.OutQuad, ct);
        }

        public override UniTask SlamAsync(BossStrike strike, float duration, CancellationToken ct)
        {
            return MoveLegAsync(0f, duration, Ease.InQuad, ct);
        }

        public override void ResetPose()
        {
            for (int i = 0; i < _legs.Length; i++)
            {
                _legs[i].Leg.localPosition = _legBasePositions[i];
            }
        }

        public override UniTask KneelAsync(CancellationToken ct)
        {
            return _visual.KneelAsync(ct);
        }

        public override UniTask StandUpAsync(CancellationToken ct)
        {
            return _visual.StandUpAsync(ct);
        }

        public override UniTask FallAsync(CancellationToken ct)
        {
            return _visual.FallAsync(ct);
        }

        private int ClampLeg(int index)
        {
            return Mathf.Clamp(index, 0, _legs.Length - 1);
        }

        private UniTask MoveLegAsync(float height, float duration, Ease ease, CancellationToken ct)
        {
            return _legs[_activeLeg].Leg
                .DOLocalMove(_legBasePositions[_activeLeg] + Vector3.up * height, Mathf.Max(0.02f, duration))
                .SetEase(ease)
                .SetLink(gameObject)
                .ToUniTask(cancellationToken: ct);
        }

        #endregion
    }
}
