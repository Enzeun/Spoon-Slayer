using Sirenix.OdinInspector;
using UnityEngine;

namespace Enzeun.SO
{
    /// <summary>
    /// 플레이어 수치 설정. 체력은 GDD "초기 수치" 표(100)를 따른다.
    /// 이동 수치는 GDD에 없는 임시값이라 프로토타입에서 조정한다.
    /// 이동은 CharacterController로 직접 구현한다(GDD 결정 2026-12-10).
    /// </summary>
    [CreateAssetMenu(fileName = "PlayerData", menuName = "Enzeun/Player Data")]
    public class PlayerData : ScriptableObject
    {
        #region Health

        [BoxGroup("체력"), SerializeField, LabelText("최대 체력"), MinValue(1)]
        private int _maxHp = 100;

        [BoxGroup("체력"), SerializeField, LabelText("부활에 필요한 동료 타격 수"), MinValue(1)]
        private int _reviveHits = 10;

        [BoxGroup("체력"), SerializeField, LabelText("부활 시 체력 비율 (임시)"), Range(0.01f, 1f)]
        private float _reviveHpRatio = 0.5f;

        [BoxGroup("체력"), SerializeField, LabelText("혼자일 때 자동 부활(초, 0=끔)"), MinValue(0f)]
        [Tooltip("플레이어가 1명뿐이면 다운돼도 패배하지 않고 이 시간 뒤 일어난다. 혼자 테스트하기 위한 값.")]
        private float _soloAutoReviveDelay = 5f;

        public int MaxHp => _maxHp;
        public int ReviveHits => _reviveHits;
        public float ReviveHpRatio => _reviveHpRatio;
        public float SoloAutoReviveDelay => _soloAutoReviveDelay;

        #endregion

        #region ReviveBounce

        [BoxGroup("과격한 부활 (제안)"), SerializeField, LabelText("맞을 때 튀는 위 속도(m/s)"), MinValue(0f)]
        private float _reviveBounceUpSpeed = 4f;

        [BoxGroup("과격한 부활 (제안)"), SerializeField, LabelText("때린 방향으로 밀리는 속도(m/s)"), MinValue(0f)]
        private float _reviveBouncePushSpeed = 0.8f;

        [BoxGroup("과격한 부활 (제안)"), SerializeField, LabelText("무작위 회전 세기(rad/s)"), MinValue(0f)]
        private float _reviveBounceSpin = 8f;

        public float ReviveBounceUpSpeed => _reviveBounceUpSpeed;
        public float ReviveBouncePushSpeed => _reviveBouncePushSpeed;
        public float ReviveBounceSpin => _reviveBounceSpin;

        #endregion

        #region Ragdoll

        [BoxGroup("래그돌 (임시)"), SerializeField, LabelText("최소 날아가는 시간(초)"), MinValue(0f)]
        private float _ragdollMinDuration = 1.5f;

        [BoxGroup("래그돌 (임시)"), SerializeField, LabelText("최대 날아가는 시간(초)"), MinValue(0f)]
        private float _ragdollMaxDuration = 5f;

        [BoxGroup("래그돌 (임시)"), SerializeField, LabelText("멈췄다고 볼 속도(m/s)"), MinValue(0f)]
        private float _ragdollSettleSpeed = 1f;

        [BoxGroup("래그돌 (임시)"), SerializeField, LabelText("이보다 낮으면 시작 위치로(m)")]
        private float _killHeight = -30f;

        public float RagdollMinDuration => _ragdollMinDuration;
        public float RagdollMaxDuration => _ragdollMaxDuration;
        public float RagdollSettleSpeed => _ragdollSettleSpeed;
        public float KillHeight => _killHeight;

        #endregion

        #region Move

        [BoxGroup("이동 (임시)"), SerializeField, LabelText("걷기 속도(m/s)"), MinValue(0f)]
        private float _walkSpeed = 5f;

        [BoxGroup("이동 (임시)"), SerializeField, LabelText("달리기 속도(m/s)"), MinValue(0f)]
        private float _runSpeed = 8f;

        [BoxGroup("이동 (임시)"), SerializeField, LabelText("점프 높이(m)"), MinValue(0f)]
        private float _jumpHeight = 1.2f;

        [BoxGroup("이동 (임시)"), SerializeField, LabelText("중력(m/s²)"), MaxValue(0f)]
        private float _gravity = -20f;

        [BoxGroup("이동 (임시)"), SerializeField, LabelText("낙하 중력 배율"), MinValue(1f)]
        [Tooltip("떨어질 때만 중력에 곱한다. 1이면 둥둥 뜨고, 클수록 빨리 떨어진다. 점프 높이에는 영향이 없다.")]
        private float _fallGravityMultiplier = 2f;

        [BoxGroup("이동 (임시)"), SerializeField, LabelText("최대 낙하 속도(m/s)"), MinValue(1f)]
        private float _maxFallSpeed = 40f;

        [BoxGroup("이동 (임시)"), SerializeField, LabelText("마우스 감도(도/픽셀)"), MinValue(0.01f)]
        private float _lookSensitivity = 0.1f;

        [BoxGroup("이동 (임시)"), SerializeField, LabelText("위아래 시점 한계(도)"), Range(10f, 89f)]
        private float _maxLookPitch = 85f;

        public float WalkSpeed => _walkSpeed;
        public float RunSpeed => _runSpeed;
        public float JumpHeight => _jumpHeight;
        public float Gravity => _gravity;
        public float FallGravityMultiplier => _fallGravityMultiplier;
        public float MaxFallSpeed => _maxFallSpeed;
        public float LookSensitivity => _lookSensitivity;
        public float MaxLookPitch => _maxLookPitch;

        #endregion

        #region Landing

        [BoxGroup("착지 연출 (임시)"), SerializeField, LabelText("연출 시작 낙하 속도(m/s)"), MinValue(0f)]
        [Tooltip("이보다 느리게 떨어지면 카메라가 눌리지 않는다. 턱에서 내려올 때마다 흔들리지 않게.")]
        private float _landingMinSpeed = 4f;

        [BoxGroup("착지 연출 (임시)"), SerializeField, LabelText("낙하 속도 1당 눌림(m)"), MinValue(0f)]
        private float _landingDipPerSpeed = 0.02f;

        [BoxGroup("착지 연출 (임시)"), SerializeField, LabelText("최대 눌림(m)"), MinValue(0f)]
        private float _landingMaxDip = 0.35f;

        [BoxGroup("착지 연출 (임시)"), SerializeField, LabelText("눌림 시간(초)"), MinValue(0.01f)]
        private float _landingDipDuration = 0.25f;

        public float LandingMinSpeed => _landingMinSpeed;
        public float LandingDipPerSpeed => _landingDipPerSpeed;
        public float LandingMaxDip => _landingMaxDip;
        public float LandingDipDuration => _landingDipDuration;

        #endregion
    }
}
