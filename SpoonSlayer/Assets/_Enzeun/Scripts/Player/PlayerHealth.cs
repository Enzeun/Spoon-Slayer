using System;
using Enzeun.SO;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Enzeun.Runtime
{
    /// <summary>
    /// 플레이어 체력과 다운. GDD 원문 규칙(제안):
    /// - 체력이 0이 되면 쓰러진다. 동료가 쓰러진 사람을 숟가락으로 몇 번 때리면 일어난다.
    /// - 전원이 다운되면 실패.
    /// </summary>
    public class PlayerHealth : MonoBehaviour
    {
        #region Health

        [SerializeField, Required, LabelText("플레이어 수치")]
        private PlayerData _data;

        /// <summary>체력이 바뀔 때만 발생한다(이전, 다음).</summary>
        public event Action<int, int> HpChanged;

        /// <summary>다운 상태가 바뀔 때만 발생한다(이전, 다음).</summary>
        public event Action<bool, bool> DownChanged;

        [ShowInInspector, ReadOnly, LabelText("현재 체력")]
        public int Hp { get; private set; }

        [ShowInInspector, ReadOnly, LabelText("다운")]
        public bool IsDown { get; private set; }

        /// <summary>성장 보너스가 붙은 최대 체력. 판이 시작될 때 정해진다.</summary>
        [ShowInInspector, ReadOnly, LabelText("최대 체력")]
        public int MaxHp { get; private set; }

        /// <summary>성장 없는 기본 최대 체력(PlayerData).</summary>
        public int BaseMaxHp => _data.MaxHp;

        private void Awake()
        {
            MaxHp = _data.MaxHp;
            Hp = MaxHp;
            IsDown = false;
        }

        /// <summary>
        /// 최대 체력을 정한다(성장 "최대 체력"). <paramref name="isRefill"/>면 체력도 가득 채운다.
        /// </summary>
        public void SetMaxHp(int maxHp, bool isRefill)
        {
            MaxHp = Mathf.Max(1, maxHp);
            if (isRefill)
            {
                SetHp(MaxHp);
            }
            else if (Hp > MaxHp)
            {
                SetHp(MaxHp);
            }
        }

        public void TakeDamage(int damage)
        {
            if (IsDown || damage <= 0)
            {
                return;
            }

            SetHp(Hp - damage);
            if (Hp <= 0)
            {
                SetDown(true);
            }
        }

        /// <summary>
        /// 다운에서 일으킨다. 다운이 아니면 아무것도 하지 않는다.
        /// </summary>
        public void Revive()
        {
            if (!IsDown)
            {
                return;
            }

            SetHp(Mathf.Max(1, Mathf.RoundToInt(MaxHp * _data.ReviveHpRatio)));
            SetDown(false);
        }

        /// <summary>
        /// 다른 사람의 플레이어: 주인 컴퓨터가 보낸 값을 그대로 반영한다. 이벤트는 바뀔 때만 난다.
        /// </summary>
        public void ApplyRemoteState(int hp, bool isDown)
        {
            SetHp(hp);
            SetDown(isDown);
        }

        private void SetHp(int hp)
        {
            int next = Mathf.Clamp(hp, 0, MaxHp);
            if (Hp == next)
            {
                return;
            }

            int prev = Hp;
            Hp = next;
            HpChanged?.Invoke(prev, next);
        }

        private void SetDown(bool isDown)
        {
            if (IsDown == isDown)
            {
                return;
            }

            bool prev = IsDown;
            IsDown = isDown;
            DownChanged?.Invoke(prev, isDown);
        }

        #endregion

        #region DebugTest

        [Button("30 피해 (테스트)"), BoxGroup("테스트")]
        private void DebugDamage()
        {
            if (Application.isPlaying)
            {
                TakeDamage(30);
            }
        }

        #endregion
    }
}
