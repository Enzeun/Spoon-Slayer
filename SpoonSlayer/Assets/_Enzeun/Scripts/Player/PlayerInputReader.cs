using Sirenix.OdinInspector;
using UnityEngine;

namespace Enzeun.Runtime
{
    /// <summary>
    /// 로컬 입력(키보드·마우스)을 읽어 매 프레임 <see cref="PlayerIntent"/>를 만든다.
    /// 이동·시점·공격 컴포넌트는 입력 장치를 직접 읽지 않고 이 의도만 읽는다.
    /// 멀티플레이에서는 내 플레이어에만 이 컴포넌트를 켠다.
    /// 다른 컴포넌트보다 먼저 실행돼야 같은 프레임의 의도를 읽을 수 있다.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class PlayerInputReader : MonoBehaviour
    {
        #region Intent

        [ShowInInspector, ReadOnly, LabelText("이번 프레임 의도")]
        public PlayerIntent Intent { get; private set; }

        private SpoonSlayerInput _input;

        private void Awake()
        {
            _input = new SpoonSlayerInput();
        }

        private void OnEnable()
        {
            _input.Player.Enable();
            SetCursorLocked(true);
        }

        private void OnDisable()
        {
            _input.Player.Disable();
            Intent = default;
            SetCursorLocked(false);
        }

        private void OnDestroy()
        {
            _input.Dispose();
        }

        private void Update()
        {
            var player = _input.Player;
            Intent = new PlayerIntent(
                player.Move.ReadValue<Vector2>(),
                player.Look.ReadValue<Vector2>(),
                player.Sprint.IsPressed(),
                player.Jump.WasPressedThisFrame(),
                player.Attack.WasPressedThisFrame(),
                player.Attack.IsPressed(),
                player.Parry.WasPressedThisFrame());
        }

        #endregion

        #region Cursor

        private void SetCursorLocked(bool isLocked)
        {
            if (isLocked)
            {
                Cursor.lockState = CursorLockMode.Locked;
            }
            else
            {
                Cursor.lockState = CursorLockMode.None;
            }

            Cursor.visible = !isLocked;
        }

        #endregion
    }
}
