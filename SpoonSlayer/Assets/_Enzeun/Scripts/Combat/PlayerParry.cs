using System;
using System.Collections.Generic;
using Enzeun.SO;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Enzeun.Runtime
{
    /// <summary>
    /// 우클릭 패링 입력 기록과 판정. GDD 원문 규칙:
    /// - 우클릭을 누르는 순간이 판정 창 안이면 패링 성공. 막기는 없다.
    /// - 판정은 각자 자기 화면에서 한다(온라인 지연 때문). 호스트는 공격이 떨어지는 시각만 알려 준다.
    /// 판정 창 = [충돌 시각 - 판정 창, 충돌 시각 + 늦은 입력 허용]. 두 값은 난이도마다 달라서 공격(BossStrike)이 들고 온다.
    /// 재입력 대기는 GDD에 없는 임시 규칙이다. 우클릭 연타로 패링을 때우지 못하게 한다.
    /// 성급한 패링(2026-12-11 사용자 결정): 판정 창이 열리기 전 ParryEarlyLockout초 안에 누른 적이 있으면
    /// (재입력 대기로 무시된 입력 포함) 창 안에서 다시 눌러도 실패.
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

        /// <summary>성급한 입력 검사용. 재입력 대기로 무시된 것까지 모든 누름 시각. 오래된 것은 지운다.</summary>
        private readonly List<float> _rawPressTimes = new List<float>();

        /// <summary>오래된 누름 기록을 지우는 기준(초). 판정 창 + 성급한 입력 구간보다 넉넉하면 된다.</summary>
        private const float RawPressKeepTime = 3f;

        [ShowInInspector, ReadOnly, LabelText("마지막 판정이 성급한 입력 실패")]
        public bool LastResultWasEarly { get; private set; }

        private void OnDisable()
        {
            LastPressTime = float.NegativeInfinity;
            _rawPressTimes.Clear();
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
            RecordRawPress(Time.time);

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
        public bool IsParrySuccess(float impactTime, float window, float lateGrace)
        {
            float windowStart = impactTime - window;
            float windowEnd = impactTime + lateGrace;
            LastResultWasEarly = HasPressBetween(windowStart - _combatData.ParryEarlyLockout, windowStart);
            if (LastResultWasEarly)
            {
#if UNITY_EDITOR
                Debug.Log("[PlayerParry] : 성급한 패링 — 빛이 켜지기 직전에 눌러서 실패");
#endif
                return false;
            }

            return LastPressTime >= windowStart && LastPressTime <= windowEnd;
        }

        private void RecordRawPress(float time)
        {
            _rawPressTimes.Add(time);

            // 앞쪽이 가장 오래된 기록이다.
            int removeCount = 0;
            while (removeCount < _rawPressTimes.Count && _rawPressTimes[removeCount] < time - RawPressKeepTime)
            {
                removeCount++;
            }

            if (removeCount > 0)
            {
                _rawPressTimes.RemoveRange(0, removeCount);
            }
        }

        /// <summary>[from, to) 구간에 누른 기록이 있는지. from == to면 항상 false(구간 0 = 끔).</summary>
        private bool HasPressBetween(float from, float to)
        {
            for (int i = 0; i < _rawPressTimes.Count; i++)
            {
                float t = _rawPressTimes[i];
                if (t >= from && t < to)
                {
                    return true;
                }
            }

            return false;
        }

        #endregion
    }
}
