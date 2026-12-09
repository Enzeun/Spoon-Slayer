using System.Threading;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using Enzeun.SO;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Enzeun.Runtime
{
    /// <summary>
    /// 임시 프리미티브 보스의 자세(무릎 꿇기, 일어나기, 쓰러지기). 애니메이션이 있는 모델로 바꾸면 이 클래스만 바꾼다.
    /// 보스는 진지하게 연기한다(GDD 톤). 과장된 코믹 동작을 넣지 않는다.
    /// </summary>
    public class BossVisual : MonoBehaviour
    {
        #region Pose

        [BoxGroup("참조"), SerializeField, Required, LabelText("보스 설정")]
        private BossData _data;

        [BoxGroup("참조"), SerializeField, Required, LabelText("상체 (골반 기준점)")]
        private Transform _upperBody;

        [BoxGroup("쓰러짐 (임시)"), SerializeField, LabelText("쓰러지는 시간(초)"), MinValue(0.1f)]
        private float _fallDuration = 2.5f;

        private Vector3 _upperBodyBasePosition;
        private Quaternion _upperBodyBaseRotation;
        private Sequence _pose;

        private void Awake()
        {
            _upperBodyBasePosition = _upperBody.localPosition;
            _upperBodyBaseRotation = _upperBody.localRotation;
        }

        /// <summary>그로기: 무릎을 꿇고 머리를 앞으로 떨군다. 머리가 플레이어 손이 닿는 높이까지 내려온다.</summary>
        public UniTask KneelAsync(CancellationToken ct)
        {
            Vector3 target = _upperBodyBasePosition + Vector3.down * _data.KneelDepth;
            Quaternion rotation = _upperBodyBaseRotation * Quaternion.Euler(_data.KneelPitch, 0f, 0f);
            return PlayPose(target, rotation, _data.KneelDuration, Ease.InQuad, ct);
        }

        /// <summary>그로기가 끝나 일어난다.</summary>
        public UniTask StandUpAsync(CancellationToken ct)
        {
            return PlayPose(_upperBodyBasePosition, _upperBodyBaseRotation, _data.KneelDuration * 1.5f, Ease.OutQuad, ct);
        }

        /// <summary>처치: 앞으로 천천히 쓰러진다.</summary>
        public UniTask FallAsync(CancellationToken ct)
        {
            Vector3 target = _upperBodyBasePosition + Vector3.down * _data.KneelDepth;
            Quaternion rotation = _upperBodyBaseRotation * Quaternion.Euler(80f, 0f, 0f);
            return PlayPose(target, rotation, _fallDuration, Ease.InCubic, ct);
        }

        private UniTask PlayPose(Vector3 position, Quaternion rotation, float duration, Ease ease, CancellationToken ct)
        {
            if (_pose != null && _pose.IsActive())
            {
                _pose.Kill();
            }

            _pose = DOTween.Sequence()
                .Join(_upperBody.DOLocalMove(position, duration).SetEase(ease))
                .Join(_upperBody.DOLocalRotateQuaternion(rotation, duration).SetEase(ease))
                .SetLink(gameObject);

            return _pose.ToUniTask(cancellationToken: ct);
        }

        #endregion
    }
}
