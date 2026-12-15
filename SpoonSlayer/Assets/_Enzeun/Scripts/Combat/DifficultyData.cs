using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.Localization;

namespace Enzeun.SO
{
    /// <summary>
    /// 난이도 종류. 0번은 SO 설정값 규칙에 따라 None.
    /// </summary>
    public enum GameDifficulty
    {
        None = 0,
        Casual = 1,
        Hard = 2,
        Korean = 3,
    }

    /// <summary>
    /// 보스가 공격을 준비할 때 화면 위 경고 문구를 띄우는 방식(GDD "시야 밖 공격 단서" 제안). 0번은 SO 설정값 규칙에 따라 None.
    /// </summary>
    public enum AttackWarningMode
    {
        None = 0,
        OffScreenOnly = 1,
        Always = 2,
    }

    /// <summary>
    /// 난이도 하나의 수치. 에셋 3개(캐주얼·하드·코리안). 기본값은 GDD "난이도" 표(확정 2026-12-11, 수치는 제안)의 캐주얼.
    /// GDD 원문 규칙:
    /// - 캐주얼은 "웃긴 실패", 하드·코리안은 게임을 많이 하는 사람의 긴장감을 위한 것이다.
    /// - 방장이 방을 만들 때 고르고, 패링 판정을 각자 하므로 모두에게 같은 값이 적용돼야 한다.
    /// - 그로기 최대치는 1인 기준이고, 인원 보정은 CombatData의 인원별 표를 곱한다.
    /// </summary>
    [CreateAssetMenu(fileName = "DifficultyData", menuName = "Enzeun/Difficulty Data")]
    public class DifficultyData : ScriptableObject
    {
        #region Info

        [BoxGroup("정보"), SerializeField, LabelText("난이도")]
        private GameDifficulty _difficulty = GameDifficulty.Casual;

        [BoxGroup("정보"), SerializeField, LabelText("이름 (UI 테이블)")]
        private LocalizedString _displayName;

        [BoxGroup("정보"), SerializeField, LabelText("보상 배율 (미결정, 임시)"), MinValue(0f)]
        [Tooltip("GDD 미결정: 난이도가 높을수록 보상을 더 줄지. 지금은 임시로 하드 1.5, 코리안 2.")]
        private float _rewardMultiplier = 1f;

        public GameDifficulty Difficulty => _difficulty;
        public LocalizedString DisplayName => _displayName;
        public float RewardMultiplier => _rewardMultiplier;

        #endregion

        #region Attack

        [BoxGroup("공격 (제안)"), SerializeField, LabelText("공격 사이 간격 최소(초)"), MinValue(0f)]
        private float _attackIntervalMin = 3.5f;

        [BoxGroup("공격 (제안)"), SerializeField, LabelText("공격 사이 간격 최대(초)"), MinValue(0f)]
        private float _attackIntervalMax = 6f;

        [BoxGroup("공격 (제안)"), SerializeField, LabelText("패링 판정 창 = 빛 켜진 시간(초)"), MinValue(0.05f)]
        private float _parryWindow = 0.6f;

        [BoxGroup("공격 (제안)"), SerializeField, LabelText("충돌 뒤 늦은 입력 허용(초)"), MinValue(0f)]
        private float _parryLateGrace = 0.08f;

        public float AttackIntervalMin => _attackIntervalMin;
        public float AttackIntervalMax => _attackIntervalMax;
        public float ParryWindow => _parryWindow;
        public float ParryLateGrace => _parryLateGrace;

        #endregion

        #region Groggy

        [BoxGroup("그로기 수치 (제안)"), SerializeField, LabelText("그로기 최대치 (1인 기준)"), MinValue(1f)]
        private float _groggyMax = 400f;

        [BoxGroup("그로기 수치 (제안)"), SerializeField, LabelText("패링 실패 시 깎이는 비율 (1인 기준 게이지)"), Range(0f, 1f)]
        [Tooltip("0.1 = 1인 기준 최대치의 10%에 인원별 쌓이는 양 배율을 곱해 깎는다(성공과 같은 배율). 1 이상 = 실패 한 번에 0으로(2026-12-14 사용자 결정).")]
        private float _parryFailPenaltyRatio = 0.1f;

        [BoxGroup("그로기 수치 (제안)"), SerializeField, LabelText("자연 회복(초당, 1인 기준)"), MinValue(0f)]
        private float _groggyDecayPerSecond = 15f;

        public float GroggyMax => _groggyMax;
        public float ParryFailPenaltyRatio => _parryFailPenaltyRatio;
        public float GroggyDecayPerSecond => _groggyDecayPerSecond;

        #endregion

        #region Enrage

        [BoxGroup("발악 (제안)"), SerializeField, LabelText("체력 비율 이하에서 시작"), Range(0f, 1f)]
        private float _enrageHpRatio = 0.3f;

        [BoxGroup("발악 (제안)"), SerializeField, LabelText("공격 간격 배율"), Range(0.1f, 1f)]
        private float _enrageIntervalMultiplier = 0.8f;

        [BoxGroup("발악 (제안)"), SerializeField, LabelText("연속 공격 비율 배율"), MinValue(1f)]
        [Tooltip("발악 중 연속 공격이 뽑힐 비율에 곱한다. 코리안은 '연속 공격 위주'.")]
        private float _enrageComboWeightMultiplier = 2f;

        [BoxGroup("발악 (제안)"), SerializeField, LabelText("연속 공격 횟수 추가"), MinValue(0)]
        private int _enrageComboExtra = 1;

        public float EnrageHpRatio => _enrageHpRatio;
        public float EnrageIntervalMultiplier => _enrageIntervalMultiplier;
        public float EnrageComboWeightMultiplier => _enrageComboWeightMultiplier;
        public int EnrageComboExtra => _enrageComboExtra;

        [BoxGroup("고난도 즉사기 (제안)"), SerializeField, LabelText("즉사기 허용 (드래곤 불바다)")]
        [Tooltip("친구 피드백 \"고난도 즉사기\"(2026-12-11). 2026-12-12 임시: 코리안만 켬.")]
        private bool _allowWipe;

        public bool AllowWipe => _allowWipe;

        [BoxGroup("플레이어 피해"), SerializeField, LabelText("이 횟수만큼 맞으면 다운"), MinValue(1)]
        [Tooltip("보스 공격 1대의 피해 = 기본 체력 ÷ (이 횟수 + 성장 \"한 대 더 버티기\"). 2026-12-15 사용자 결정: 캐주얼 3, 하드 2, 코리안 1.")]
        private int _hitsToDown = 3;

        public int HitsToDown => _hitsToDown;

        [BoxGroup("시야 밖 공격 단서 (제안)"), SerializeField, LabelText("공격 경고 문구")]
        [Tooltip("None: 안 띄움. OffScreenOnly: 내려찍을 자리가 내 화면 밖일 때만. Always: 공격마다.")]
        private AttackWarningMode _attackWarning = AttackWarningMode.OffScreenOnly;

        public AttackWarningMode AttackWarning => _attackWarning;

        #endregion
    }
}
