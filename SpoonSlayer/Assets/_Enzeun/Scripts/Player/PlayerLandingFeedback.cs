using DG.Tweening;
using Enzeun.SO;
using MoreMountains.Feedbacks;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Enzeun.Runtime
{
    /// <summary>
    /// 착지 연출. 떨어진 속도에 비례해 카메라 받침을 아래로 눌렀다 돌려놓는다.
    /// 내 화면에서만 도는 연출이라 이동(<see cref="PlayerMotor"/>)과 분리했다. 멀티플레이에서는 내 플레이어에만 켠다.
    /// 착지 소리·먼지는 나중에 Feel 플레이어에 담아 연결한다(선택).
    /// </summary>
    public class PlayerLandingFeedback : MonoBehaviour
    {
        #region Landing

        [BoxGroup("참조"), SerializeField, Required, LabelText("플레이어 수치")]
        private PlayerData _data;

        [BoxGroup("참조"), SerializeField, Required, LabelText("이동")]
        private PlayerMotor _motor;

        [BoxGroup("참조"), SerializeField, Required, LabelText("카메라 받침")]
        private Transform _cameraPivot;

        [BoxGroup("참조"), SerializeField, LabelText("착지 피드백 (선택, 소리·먼지)")]
        private MMF_Player _landFeedbacks;

        private Vector3 _pivotBasePosition;
        private Tween _dipTween;

        private void Awake()
        {
            _pivotBasePosition = _cameraPivot.localPosition;
        }

        private void OnEnable()
        {
            _motor.GroundedChanged += OnGroundedChanged;
        }

        private void OnDisable()
        {
            _motor.GroundedChanged -= OnGroundedChanged;
            StopDip();
        }

        private void OnGroundedChanged(bool prev, bool next)
        {
            bool isLanding = !prev && next;
            if (!isLanding)
            {
                return;
            }

            float speed = _motor.LastLandingSpeed;
            if (speed < _data.LandingMinSpeed)
            {
                return;
            }

            float dip = Mathf.Min(speed * _data.LandingDipPerSpeed, _data.LandingMaxDip);
            PlayDip(dip);

            if (_landFeedbacks != null)
            {
                _landFeedbacks.PlayFeedbacks();
            }
        }

        private void PlayDip(float dip)
        {
            // 이전 눌림이 끝나기 전에 또 착지하면, 위치를 원래대로 돌린 뒤 새로 누른다.
            // 안 그러면 눌린 위치가 기준이 되어 카메라가 점점 내려간다.
            StopDip();

            _dipTween = _cameraPivot
                .DOPunchPosition(Vector3.down * dip, _data.LandingDipDuration, 1, 0f)
                .SetLink(gameObject);
        }

        private void StopDip()
        {
            if (_dipTween != null && _dipTween.IsActive())
            {
                _dipTween.Kill();
            }

            _dipTween = null;
            _cameraPivot.localPosition = _pivotBasePosition;
        }

        #endregion
    }
}
