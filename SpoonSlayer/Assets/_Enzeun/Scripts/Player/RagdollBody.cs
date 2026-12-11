using Sirenix.OdinInspector;
using UnityEngine;

namespace Enzeun.Runtime
{
    /// <summary>
    /// 날아갈 때 쓰는 래그돌 몸(임시 프리미티브). <see cref="PlayerRagdoll"/>이 만들고 지운다.
    /// 멀티플레이에서는 골반 위치만 동기화하고 팔다리는 각자 계산한다(GDD 동기화 원칙).
    /// </summary>
    public class RagdollBody : MonoBehaviour
    {
        #region Body

        [SerializeField, Required, LabelText("골반")]
        private Rigidbody _pelvis;

        [SerializeField, LabelText("모든 몸 조각")]
        private Rigidbody[] _bodies;

        [SerializeField, LabelText("회전 무작위 세기(rad/s)"), MinValue(0f)]
        private float _randomSpin = 6f;

        public Rigidbody Pelvis => _pelvis;

        /// <summary>쓰러진 동안 부활 타격을 받을 주인.</summary>
        public PlayerCombatant Owner { get; private set; }

        public void Launch(PlayerCombatant owner, Vector3 velocity)
        {
            Owner = owner;
            for (int i = 0; i < _bodies.Length; i++)
            {
                Rigidbody body = _bodies[i];
                body.linearVelocity = velocity;
                body.angularVelocity = Random.insideUnitSphere * _randomSpin;
            }
        }

        /// <summary>
        /// 몸 조각 전체를 같은 만큼 옮긴다(관절이 끊어지지 않게). 속도는 유지한다.
        /// </summary>
        public void Shift(Vector3 offset)
        {
            for (int i = 0; i < _bodies.Length; i++)
            {
                // Rigidbody.position은 월드 좌표라 부모·자식 구조와 상관없이 조각마다 한 번씩만 옮긴다.
                _bodies[i].position += offset;
            }
        }

        #endregion
    }
}
