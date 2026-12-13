using UnityEngine;

namespace Enzeun.Runtime
{
    /// <summary>
    /// 한 프레임 동안 플레이어가 "하려는 것". 입력 장치와 동작 사이의 경계다.
    /// 입력 → 의도 → 동작 구조라서, 나중에 네트워크나 AI가 같은 의도를 만들어 넣을 수 있다.
    /// Pressed 값은 그 프레임에 눌렀을 때만 true다.
    /// </summary>
    public readonly struct PlayerIntent
    {
        /// <summary>이동 방향(x = 좌우, y = 앞뒤). 크기는 0~1.</summary>
        public Vector2 Move { get; }

        /// <summary>시점 회전량(마우스 이동 픽셀). 프레임 시간을 곱하지 않는다.</summary>
        public Vector2 Look { get; }

        public bool IsSprinting { get; }
        public bool JumpPressed { get; }
        public bool AttackPressed { get; }

        /// <summary>공격 버튼을 누르고 있는지. 자동 공격(성장)에 쓴다.</summary>
        public bool IsAttackHeld { get; }

        public bool ParryPressed { get; }

        public PlayerIntent(Vector2 move, Vector2 look, bool isSprinting, bool jumpPressed, bool attackPressed, bool isAttackHeld, bool parryPressed)
        {
            IsAttackHeld = isAttackHeld;
            Move = Vector2.ClampMagnitude(move, 1f);
            Look = look;
            IsSprinting = isSprinting;
            JumpPressed = jumpPressed;
            AttackPressed = attackPressed;
            ParryPressed = parryPressed;
        }
    }
}
