using Enzeun.SO;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Enzeun.Runtime
{
    /// <summary>
    /// 1인칭 시점. 좌우(yaw)는 몸 전체를, 위아래(pitch)는 카메라 받침만 돌린다.
    /// 이동 방향이 같은 프레임의 시점을 따르도록 이동(<see cref="PlayerMotor"/>)보다 먼저 실행한다.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class PlayerLook : MonoBehaviour
    {
        #region Look

        [BoxGroup("참조"), SerializeField, Required, LabelText("플레이어 수치")]
        private PlayerData _data;

        [BoxGroup("참조"), SerializeField, Required, LabelText("입력")]
        private PlayerInputReader _input;

        [BoxGroup("참조"), SerializeField, Required, LabelText("카메라 받침")]
        private Transform _cameraPivot;

        [ShowInInspector, ReadOnly, LabelText("현재 상하 각도")]
        public float Pitch { get; private set; }

        private void Update()
        {
            Vector2 look = _input.Intent.Look * (_data.LookSensitivity * GameSettings.MouseSensitivity);

            transform.Rotate(0f, look.x, 0f, Space.Self);

            // 마우스를 위로 올리면(y 양수) 위를 봐야 하므로 x축 회전은 음수 방향이다.
            Pitch = Mathf.Clamp(Pitch - look.y, -_data.MaxLookPitch, _data.MaxLookPitch);
            _cameraPivot.localRotation = Quaternion.Euler(Pitch, 0f, 0f);
        }

        #endregion
    }
}
