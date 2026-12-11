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

        [SerializeField, LabelText("바닥 레이어 (부활 튀기기용)")]
        private LayerMask _groundMask = 1;

        [SerializeField, LabelText("바닥으로 볼 골반 높이(m)"), MinValue(0.05f)]
        private float _groundCheckDistance = 0.5f;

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
        /// 몸 전체를 위로 튀긴다. 골반이 바닥 가까이 있을 때만 튀기고 밀며, 공중이면 회전만 준다.
        /// 연타(초당 10회)로 공중에서도 속도를 주면 계단처럼 떠오르고 옆으로 미끄러져 숟가락이 안 닿으므로, 바닥에 닿을 때마다 튀게 해 통통 튀는 박자를 만든다.
        /// </summary>
        public void Bounce(Vector3 push, float upSpeed, float spin)
        {
            bool canBounceUp = Physics.Raycast(_pelvis.position, Vector3.down, _groundCheckDistance, _groundMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < _bodies.Length; i++)
            {
                Rigidbody body = _bodies[i];
                Vector3 velocity = body.linearVelocity;
                if (canBounceUp)
                {
                    velocity += push;
                    velocity.y = Mathf.Max(velocity.y, upSpeed);
                }

                body.linearVelocity = velocity;
                body.angularVelocity += Random.insideUnitSphere * spin;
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
