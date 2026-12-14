using Sirenix.OdinInspector;
using UnityEngine;

namespace Enzeun.SO
{
    /// <summary>
    /// 전투 수치 설정. 기본값은 GDD "초기 수치" 표를 따른다.
    /// GDD 원문 규칙:
    /// - 좌클릭 연타 = 공격. 클릭 1번 = 1타. 초당 타수 상한(제안 10)을 넘는 클릭은 버린다.
    /// - 우클릭을 누르는 순간이 판정 창 안이면 패링 성공. 막기는 없다.
    /// - 패링에 실패하면 피해를 조금 받고 래그돌로 멀리 날아간다.
    /// - 패링할 때마다 그로기 수치가 쌓이고(타격은 조금), 최대치가 차면 보스가 무릎을 꿇는다(그로기, 2026-12-11 확정). 그동안 받는 데미지에 배율이 붙는다.
    /// "(제안)" 표시 값은 프로토타입에서 조정한다.
    /// </summary>
    [CreateAssetMenu(fileName = "CombatData", menuName = "Enzeun/Combat Data")]
    public class CombatData : ScriptableObject
    {
        #region Hit

        [BoxGroup("타격"), SerializeField, LabelText("초당 타수 상한"), MinValue(1)]
        [Tooltip("연타와 자동 공격을 합쳐도 이 값을 넘지 않는다(GDD 제안).")]
        private int _maxHitsPerSecond = 10;

        [BoxGroup("타격"), SerializeField, LabelText("기본 1타 데미지"), MinValue(1)]
        [Tooltip("재질은 외형이고 데미지는 스킬 트리(1타 데미지)가 올린다(2026-12-11 확정).")]
        private int _baseHitDamage = 1;

        [BoxGroup("타격"), SerializeField, LabelText("타격 사거리(m) (임시)"), MinValue(0.1f)]
        private float _hitRange = 2.5f;

        public int MaxHitsPerSecond => _maxHitsPerSecond;
        public int BaseHitDamage => _baseHitDamage;
        public float HitRange => _hitRange;

        [BoxGroup("타격"), SerializeField, LabelText("대박 숟가락 데미지 배율"), MinValue(1f)]
        [Tooltip("성장 \"대박 숟가락\"이 터졌을 때 한 대에 곱한다(2026-12-15 사용자 결정 10배).")]
        private float _jackpotMultiplier = 10f;

        [BoxGroup("타격"), SerializeField, LabelText("받아치기 지속(초)"), MinValue(0f)]
        [Tooltip("성장 \"받아치기\": 패링에 성공한 뒤 이 시간 동안 데미지가 오른다(2026-12-15 사용자 결정 2초).")]
        private float _counterDuration = 2f;

        public float JackpotMultiplier => _jackpotMultiplier;
        public float CounterDuration => _counterDuration;

        #endregion

        #region Parry

        [BoxGroup("패링"), SerializeField, LabelText("판정 창 = 빛 켜진 시간(초) (난이도가 없을 때만)"), MinValue(0.05f)]
        [Tooltip("빛은 충돌 이만큼 전에 켜져서 충돌(+늦은 입력 허용)까지 켜져 있다. 빛이 보이는 동안 누르면 패링 성공(2026-12-11 사용자 결정).")]
        private float _parryWindow = 0.6f;

        [BoxGroup("패링"), SerializeField, LabelText("충돌 뒤 늦은 입력 허용(초) (난이도가 없을 때만)"), MinValue(0f)]
        [Tooltip("충돌 순간보다 살짝 늦게 눌러도 인정한다. 빛도 이때까지 켜져 있다. 프레임·온라인 지연 보정.")]
        private float _parryLateGrace = 0.08f;

        [BoxGroup("패링"), SerializeField, LabelText("재입력 대기(초) (임시)"), MinValue(0f)]
        [Tooltip("우클릭을 한 번 누르면 이 시간 동안 다시 눌러도 무시한다. 연타로 패링을 때우지 못하게.")]
        private float _parryCooldown = 0.5f;

        [BoxGroup("패링"), SerializeField, LabelText("성급한 입력 실패 구간(초) (임시)"), MinValue(0f)]
        [Tooltip("빛이 켜지기 전 이 시간 안에 우클릭을 한 번이라도 눌렀으면(재입력 대기로 무시된 입력 포함), 빛이 켜진 뒤 다시 눌러도 실패. 우클릭 연타 방지. 0이면 끈다(2026-12-11 사용자 결정).")]
        private float _parryEarlyLockout = 0.5f;

        [BoxGroup("패링"), SerializeField, LabelText("실패 시 날아가는 속도(m/s) (임시)"), MinValue(0f)]
        private float _knockbackForce = 17.5f;

        [BoxGroup("패링"), SerializeField, LabelText("날아가는 각도(도) (임시)"), Range(0f, 89f)]
        private float _knockbackAngle = 50f;

        public float ParryWindow => _parryWindow;
        public float ParryLateGrace => _parryLateGrace;
        public float ParryCooldown => _parryCooldown;
        public float ParryEarlyLockout => _parryEarlyLockout;
        public float KnockbackForce => _knockbackForce;
        public float KnockbackAngle => _knockbackAngle;

        #endregion

        #region Groggy

        [BoxGroup("그로기"), SerializeField, LabelText("지속 시간(초) (제안)"), MinValue(0f)]
        private float _groggyDuration = 8f;

        [BoxGroup("그로기"), SerializeField, LabelText("받는 데미지 배율 (제안)"), MinValue(1f)]
        private float _groggyDamageMultiplier = 3f;

        public float GroggyDuration => _groggyDuration;
        public float GroggyDamageMultiplier => _groggyDamageMultiplier;

        #endregion

        #region GroggyGauge

        [BoxGroup("그로기 수치 (확정 2026-12-11, 값은 제안)"), SerializeField, LabelText("패링 1번에 쌓이는 양"), MinValue(0f)]
        private float _parryGroggy = 100f;

        [BoxGroup("그로기 수치 (확정 2026-12-11, 값은 제안)"), SerializeField, LabelText("숟가락 1타에 쌓이는 양"), MinValue(0f)]
        private float _hitGroggy = 0.5f;

        [BoxGroup("그로기 수치 (확정 2026-12-11, 값은 제안)"), SerializeField, LabelText("마지막 패링 뒤 회복 시작까지(초)"), MinValue(0f)]
        [Tooltip("타격은 이 대기 시간을 늘리지 않는다(GDD).")]
        private float _groggyDecayDelay = 4f;

        public float ParryGroggy => _parryGroggy;
        public float HitGroggy => _hitGroggy;
        public float GroggyDecayDelay => _groggyDecayDelay;

        #endregion

        #region PlayerScaling

        [BoxGroup("인원 보정 (제안, 1~4명 순서)"), SerializeField, LabelText("보스 체력 배율")]
        private float[] _hpScaleByPlayers = { 1f, 1.7f, 2.3f, 2.8f };

        [BoxGroup("인원 보정 (제안, 1~4명 순서)"), SerializeField, LabelText("그로기 최대치 배율")]
        private float[] _groggyMaxScaleByPlayers = { 1f, 1.4f, 1.8f, 2.2f };

        [BoxGroup("인원 보정 (제안, 1~4명 순서)"), SerializeField, LabelText("그로기 회복 배율")]
        private float[] _groggyDecayScaleByPlayers = { 1f, 1.3f, 1.6f, 2f };

        [BoxGroup("인원 보정 (제안, 1~4명 순서)"), SerializeField, LabelText("패링 그로기 쌓이는 양 배율")]
        [Tooltip("여럿이 같은 공격을 함께 패링하면 사람 수만큼 쌓이므로 1명당 양을 줄인다(2026-12-14 사용자 요청).")]
        private float[] _groggyGainScaleByPlayers = { 1f, 0.8f, 0.7f, 0.6f };

        public float GetHpScale(int playerCount)
        {
            return PickScale(_hpScaleByPlayers, playerCount);
        }

        public float GetGroggyMaxScale(int playerCount)
        {
            return PickScale(_groggyMaxScaleByPlayers, playerCount);
        }

        public float GetGroggyGainScale(int playerCount)
        {
            return PickScale(_groggyGainScaleByPlayers, playerCount);
        }

        public float GetGroggyDecayScale(int playerCount)
        {
            return PickScale(_groggyDecayScaleByPlayers, playerCount);
        }

        /// <summary>인원(1부터)에 맞는 배율. 표가 비었으면 1, 표보다 많으면 마지막 값.</summary>
        private static float PickScale(float[] table, int playerCount)
        {
            if (table == null || table.Length == 0)
            {
                return 1f;
            }

            int index = Mathf.Clamp(playerCount - 1, 0, table.Length - 1);
            return table[index];
        }

        #endregion

        #region Bowling

        [BoxGroup("래그돌 볼링 (제안)"), SerializeField, LabelText("켜기")]
        private bool _bowlingEnabled = true;

        [BoxGroup("래그돌 볼링 (제안)"), SerializeField, LabelText("이 속도 이상으로 날아오면 맞음(m/s)"), MinValue(0f)]
        private float _bowlingMinSpeed = 6f;

        [BoxGroup("래그돌 볼링 (제안)"), SerializeField, LabelText("맞는 거리 (골반~내 몸 중심, m)"), MinValue(0.1f)]
        private float _bowlingRadius = 1.2f;

        [BoxGroup("래그돌 볼링 (제안)"), SerializeField, LabelText("받는 속도 비율"), Range(0f, 2f)]
        private float _bowlingSpeedTransfer = 0.8f;

        [BoxGroup("래그돌 볼링 (제안)"), SerializeField, LabelText("최소 위 속도(m/s)"), MinValue(0f)]
        private float _bowlingMinUpSpeed = 4f;

        [BoxGroup("래그돌 볼링 (제안)"), SerializeField, LabelText("데미지"), MinValue(0)]
        private int _bowlingDamage = 0;

        public bool BowlingEnabled => _bowlingEnabled;
        public float BowlingMinSpeed => _bowlingMinSpeed;
        public float BowlingRadius => _bowlingRadius;
        public float BowlingSpeedTransfer => _bowlingSpeedTransfer;
        public float BowlingMinUpSpeed => _bowlingMinUpSpeed;
        public int BowlingDamage => _bowlingDamage;

        #endregion
    }
}
