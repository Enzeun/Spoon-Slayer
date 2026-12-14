using System;
using Enzeun.SO;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Enzeun.Runtime
{
    /// <summary>
    /// CharacterController로 걷기·달리기·점프·중력을 처리한다(GDD 결정 2026-12-10).
    /// 입력 장치를 직접 읽지 않고 <see cref="PlayerInputReader.Intent"/>만 읽는다.
    /// 패링에 실패해 래그돌로 날아갈 때는 이 컴포넌트를 끈다(래그돌은 다음 단계).
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerMotor : MonoBehaviour
    {
        #region Move

        /// <summary>땅에 붙어 있을 때 아래로 누르는 속도. 0이면 경사에서 isGrounded가 깜빡인다.</summary>
        private const float GroundStickVelocity = -2f;

        [BoxGroup("참조"), SerializeField, Required, LabelText("플레이어 수치")]
        private PlayerData _data;

        [BoxGroup("참조"), SerializeField, Required, LabelText("입력")]
        private PlayerInputReader _input;

        /// <summary>땅에 붙음 상태가 바뀔 때만 발생한다(이전, 다음). 착지 = (false, true).</summary>
        public event Action<bool, bool> GroundedChanged;

        [ShowInInspector, ReadOnly, LabelText("땅에 있음")]
        public bool IsGrounded { get; private set; }

        [ShowInInspector, ReadOnly, LabelText("수직 속도")]
        public float VerticalVelocity { get; private set; }

        /// <summary>점프 높이 배율(성장 "높이 뛰기"). 판이 시작될 때 PlayerGrowth가 정한다.</summary>
        public float JumpHeightMultiplier { get; private set; } = 1f;

        public void SetJumpHeightMultiplier(float multiplier)
        {
            JumpHeightMultiplier = Mathf.Max(0.1f, multiplier);
        }

        /// <summary>걷기·달리기 속도 배율(성장 "발 빠르기"). 판이 시작될 때 PlayerGrowth가 정한다.</summary>
        [ShowInInspector, ReadOnly, LabelText("이동 속도 배율")]
        public float MoveSpeedMultiplier { get; private set; } = 1f;

        public void SetMoveSpeedMultiplier(float multiplier)
        {
            MoveSpeedMultiplier = Mathf.Max(0.1f, multiplier);
        }

        /// <summary>마지막으로 착지할 때 떨어지던 속도(양수, m/s). 착지 연출이 세기를 정할 때 쓴다.</summary>
        [ShowInInspector, ReadOnly, LabelText("마지막 착지 속도")]
        public float LastLandingSpeed { get; private set; }

        private CharacterController _controller;

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
        }

        private void OnDisable()
        {
            VerticalVelocity = 0f;
            SetGrounded(false);
        }

        private void Update()
        {
            PlayerIntent intent = _input.Intent;
            float deltaTime = Time.deltaTime;

            // 착지 속도는 땅에 붙이는 속도로 덮어쓰기 전에 읽어야 한다.
            if (!IsGrounded && _controller.isGrounded)
            {
                LastLandingSpeed = Mathf.Max(0f, -VerticalVelocity);
            }
            SetGrounded(_controller.isGrounded);

            if (IsGrounded && VerticalVelocity < 0f)
            {
                VerticalVelocity = GroundStickVelocity;
            }

            if (IsGrounded && intent.JumpPressed)
            {
                // v = √(2gh). 중력은 음수라 -2를 곱한다. 올라갈 때는 기본 중력이라 점프 높이가 그대로 맞는다.
                VerticalVelocity = Mathf.Sqrt(_data.JumpHeight * JumpHeightMultiplier * -2f * _data.Gravity);
            }

            // 떨어질 때만 중력을 키워 정점에서 둥둥 뜨는 느낌을 없앤다.
            float gravity = _data.Gravity;
            if (VerticalVelocity < 0f)
            {
                gravity *= _data.FallGravityMultiplier;
            }
            VerticalVelocity = Mathf.Max(VerticalVelocity + gravity * deltaTime, -_data.MaxFallSpeed);

            float speed = _data.WalkSpeed;
            if (intent.IsSprinting)
            {
                speed = _data.RunSpeed;
            }

            speed *= MoveSpeedMultiplier;
            Vector3 horizontal = (transform.right * intent.Move.x + transform.forward * intent.Move.y) * speed;
            Vector3 velocity = horizontal + Vector3.up * VerticalVelocity;

            CollisionFlags flags = _controller.Move(velocity * deltaTime);

            // 천장에 머리를 박으면 위로 가던 속도를 버린다. 안 그러면 천장에 붙어 있다 떨어진다.
            if ((flags & CollisionFlags.Above) != 0 && VerticalVelocity > 0f)
            {
                VerticalVelocity = 0f;
            }
        }

        private void SetGrounded(bool isGrounded)
        {
            if (IsGrounded == isGrounded)
            {
                return;
            }

            bool prev = IsGrounded;
            IsGrounded = isGrounded;
            GroundedChanged?.Invoke(prev, isGrounded);
        }

        #endregion
    }
}
