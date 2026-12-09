using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.Localization;

namespace Enzeun.SO
{
    /// <summary>
    /// 보스 한 마리의 설정. 기본값은 첫 보스(바위 거인) 기준.
    /// GDD 원문 규칙:
    /// - 첫 보스 체력은 4인·흙수저 기준 약 5,000(초안).
    /// - 모든 공격에 크게 보이는 준비 동작과 소리, 맞기 직전의 빛 전조가 있다.
    /// - 보스는 끝까지 진지하게 연기한다. 이름·대사를 웃기게 만들지 않는다.
    /// "(임시)" 값은 GDD에 없는 값이라 프로토타입에서 조정한다.
    /// </summary>
    [CreateAssetMenu(fileName = "BossData", menuName = "Enzeun/Boss Data")]
    public class BossData : ScriptableObject
    {
        #region Info

        [BoxGroup("정보"), SerializeField, LabelText("이름 (Boss 테이블)")]
        private LocalizedString _displayName;

        [BoxGroup("정보"), SerializeField, LabelText("최대 체력 (초안)"), MinValue(1)]
        private int _maxHp = 5000;

        public LocalizedString DisplayName => _displayName;
        public int MaxHp => _maxHp;

        #endregion

        #region Stomp

        [BoxGroup("발 구르기 (임시)"), SerializeField, LabelText("첫 공격까지(초)"), MinValue(0f)]
        private float _firstStompDelay = 5f;

        [BoxGroup("발 구르기 (임시)"), SerializeField, LabelText("공격 간격 최소(초)"), MinValue(0f)]
        private float _stompIntervalMin = 6f;

        [BoxGroup("발 구르기 (임시)"), SerializeField, LabelText("공격 간격 최대(초)"), MinValue(0f)]
        private float _stompIntervalMax = 10f;

        [BoxGroup("발 구르기 (임시)"), SerializeField, LabelText("발 들어 올리는 시간(초)"), MinValue(0.1f)]
        private float _stompRaiseDuration = 1.4f;

        [BoxGroup("발 구르기 (임시)"), SerializeField, LabelText("발 들어 올리는 높이(m)"), MinValue(0f)]
        private float _stompRaiseHeight = 5f;

        [BoxGroup("발 구르기 (임시)"), SerializeField, LabelText("내려찍는 시간(초)"), MinValue(0.05f)]
        [Tooltip("빛 전조 → 충돌 시간(CombatData)보다 짧아야 빛이 발이 내려오기 전에 보인다.")]
        private float _stompSlamDuration = 0.25f;

        [BoxGroup("발 구르기 (임시)"), SerializeField, LabelText("충격 반경(m)"), MinValue(0f)]
        private float _stompRadius = 9f;

        [BoxGroup("발 구르기 (임시)"), SerializeField, LabelText("발 되돌리는 시간(초)"), MinValue(0.05f)]
        private float _stompRecoverDuration = 1f;

        public float FirstStompDelay => _firstStompDelay;
        public float StompIntervalMin => _stompIntervalMin;
        public float StompIntervalMax => _stompIntervalMax;
        public float StompRaiseDuration => _stompRaiseDuration;
        public float StompRaiseHeight => _stompRaiseHeight;
        public float StompSlamDuration => _stompSlamDuration;
        public float StompRadius => _stompRadius;
        public float StompRecoverDuration => _stompRecoverDuration;

        #endregion

        #region Groggy

        [BoxGroup("그로기 연출 (임시)"), SerializeField, LabelText("무릎 꿇는 시간(초)"), MinValue(0.05f)]
        private float _kneelDuration = 0.6f;

        [BoxGroup("그로기 연출 (임시)"), SerializeField, LabelText("몸이 내려가는 깊이(m)"), MinValue(0f)]
        private float _kneelDepth = 10f;

        [BoxGroup("그로기 연출 (임시)"), SerializeField, LabelText("앞으로 숙이는 각도(도)"), Range(0f, 90f)]
        private float _kneelPitch = 40f;

        public float KneelDuration => _kneelDuration;
        public float KneelDepth => _kneelDepth;
        public float KneelPitch => _kneelPitch;

        #endregion
    }
}
