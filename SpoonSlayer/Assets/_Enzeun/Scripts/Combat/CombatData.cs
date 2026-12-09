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
    /// - 발 구르기를 전원이 패링하면 보스가 무릎을 꿇는다(그로기). 그동안 받는 데미지에 배율이 붙는다.
    /// "(제안)" 표시 값은 프로토타입에서 조정한다.
    /// </summary>
    [CreateAssetMenu(fileName = "CombatData", menuName = "Enzeun/Combat Data")]
    public class CombatData : ScriptableObject
    {
        #region Hit

        [BoxGroup("타격"), SerializeField, LabelText("초당 타수 상한"), MinValue(1)]
        private int _maxHitsPerSecond = 10;

        [BoxGroup("타격"), SerializeField, LabelText("타격 사거리(m) (임시)"), MinValue(0.1f)]
        private float _hitRange = 2.5f;

        public int MaxHitsPerSecond => _maxHitsPerSecond;
        public float HitRange => _hitRange;

        #endregion

        #region Parry

        [BoxGroup("패링"), SerializeField, LabelText("판정 창(초) (제안)"), MinValue(0.01f)]
        private float _parryWindow = 0.35f;

        [BoxGroup("패링"), SerializeField, LabelText("실패 피해 (제안)"), MinValue(0)]
        private int _parryFailDamage = 10;

        [BoxGroup("패링"), SerializeField, LabelText("빛 전조 → 충돌까지(초) (임시)"), MinValue(0.05f)]
        [Tooltip("빛이 번쩍인 뒤 발이 땅에 닿기까지. 판정 창보다 길어야 반응할 시간이 생긴다.")]
        private float _parryFlashLeadTime = 0.6f;

        [BoxGroup("패링"), SerializeField, LabelText("충돌 뒤 늦은 입력 허용(초) (임시)"), MinValue(0f)]
        [Tooltip("충돌 순간보다 살짝 늦게 눌러도 인정한다. 프레임·온라인 지연 보정.")]
        private float _parryLateGrace = 0.08f;

        [BoxGroup("패링"), SerializeField, LabelText("재입력 대기(초) (임시)"), MinValue(0f)]
        [Tooltip("우클릭을 한 번 누르면 이 시간 동안 다시 눌러도 무시한다. 연타로 패링을 때우지 못하게.")]
        private float _parryCooldown = 0.5f;

        [BoxGroup("패링"), SerializeField, LabelText("실패 시 날아가는 속도(m/s) (임시)"), MinValue(0f)]
        private float _knockbackForce = 25f;

        [BoxGroup("패링"), SerializeField, LabelText("날아가는 각도(도) (임시)"), Range(0f, 89f)]
        private float _knockbackAngle = 50f;

        public float ParryWindow => _parryWindow;
        public int ParryFailDamage => _parryFailDamage;
        public float ParryFlashLeadTime => _parryFlashLeadTime;
        public float ParryLateGrace => _parryLateGrace;
        public float ParryCooldown => _parryCooldown;
        public float KnockbackForce => _knockbackForce;
        public float KnockbackAngle => _knockbackAngle;

        #endregion

        #region Groggy

        [BoxGroup("전원 패링 그로기"), SerializeField, LabelText("지속 시간(초) (제안)"), MinValue(0f)]
        private float _groggyDuration = 4f;

        [BoxGroup("전원 패링 그로기"), SerializeField, LabelText("받는 데미지 배율 (제안)"), MinValue(1f)]
        private float _groggyDamageMultiplier = 3f;

        public float GroggyDuration => _groggyDuration;
        public float GroggyDamageMultiplier => _groggyDamageMultiplier;

        #endregion
    }
}
