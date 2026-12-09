using System;
using Enzeun.SO;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Enzeun.Runtime
{
    /// <summary>
    /// 우클릭 패링 입력 기록과 판정. GDD 원문 규칙:
    /// - 우클릭을 누르는 순간이 판정 창 안이면 패링 성공. 막기는 없다.
    /// - 판정은 각자 자기 화면에서 한다(온라인 지연 때문). 호스트는 공격이 떨어지는 시각만 알려 준다.
    /// 판정 창 = [충돌 시각 - 판정 창, 충돌 시각 + 늦은 입력 허용].
    /// 재입력 대기는 GDD에 없는 임시 규칙이다. 우클릭 연타로 패링을 때우지 못하게 한다.
    /// </summary>
    public class PlayerParry : MonoBehaviour
    {
        #region Parry

        [BoxGroup("참조"), SerializeField, Required, LabelText("전투 수치")]
        private CombatData _combatData;

        [BoxGroup("참조"), SerializeField, Required, LabelText("입력")]
        private PlayerInputReader _input;

        /// <summary>받아들인 패링 입력 횟수가 바뀔 때만 발생한다(이전, 다음). 손 연출용.</summary>
        public event Action<int, int> PressCountChanged;

        [ShowInInspector, ReadOnly, LabelText("받아들인 입력 횟수")]
        public int PressCount { get; private set; }

        [ShowInInspector, ReadOnly, LabelText("마지막 입력 시각")]
        public float LastPressTime { get; private set; } = float.NegativeInfinity;

        private void OnDisable()
        {
            LastPressTime = float.NegativeInfinity;
        }

        private void Update()
        {
            if (_input.Intent.ParryPressed)
            {
                Press();
            }
        }

        private void Press()
        {
            if (Time.time < LastPressTime + _combatData.ParryCooldown)
            {
                return;
            }

            LastPressTime = Time.time;
            int prev = PressCount;
            PressCount = prev + 1;
            PressCountChanged?.Invoke(prev, PressCount);
        }

        /// <summary>
        /// 충돌 시각 기준으로 패링이 성공했는지. 늦은 입력 허용 시간이 지난 뒤에 불러야 정확하다.
        /// </summary>
        public bool IsParrySuccess(float impactTime)
        {
            float windowStart = impactTime - _combatData.ParryWindow;
            float windowEnd = impactTime + _combatData.ParryLateGrace;
            return LastPressTime >= windowStart && LastPressTime <= windowEnd;
        }

        #endregion
    }
}
