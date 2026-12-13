using Sirenix.OdinInspector;
using UnityEngine;

namespace Enzeun.Runtime
{
    /// <summary>
    /// 프리미티브 보스(다리·상체 Transform)를 보이지 않는 뼈대로 두고, 그 위에 휴머노이드 모델을 IK로 따라 움직이게 한다.
    /// 판정(히트박스)과 패턴 코드는 프리미티브를 그대로 쓰므로, 이 컴포넌트를 끄면 원래 프리미티브 모습으로 돌아간다.
    /// 2026-12-12 임시: 모델은 에셋스토어 무료 "Rock Golem - Humanoid FREE"(Imports, git 제외). 애니메이션 클립이 없어 IK만 쓴다.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public class BossModelRig : MonoBehaviour
    {
        #region Rig

        [BoxGroup("뼈대"), SerializeField, Required, LabelText("상체 (골반 기준점)")]
        private Transform _upperBody;

        [BoxGroup("뼈대"), SerializeField, Required, LabelText("왼발")]
        private Transform _leftFoot;

        [BoxGroup("뼈대"), SerializeField, Required, LabelText("오른발")]
        private Transform _rightFoot;

        [BoxGroup("뼈대"), SerializeField, LabelText("숨길 프리미티브 렌더러 루트")]
        private Transform[] _primitiveRoots;

        [BoxGroup("맞춤"), SerializeField, LabelText("골반 위치 보정(상체 기준, 로컬)")]
        private Vector3 _hipOffset = new Vector3(0f, 2.8f, 0f);

        [BoxGroup("맞춤"), SerializeField, LabelText("발바닥 높이 보정(월드 Y)")]
        private float _footHeightOffset = 0.3f;

        [BoxGroup("맞춤"), SerializeField, LabelText("무릎 방향 힌트 거리(앞)")]
        private float _kneeHintForward = 6f;

        private Animator _animator;
        private Renderer[] _hiddenRenderers;

        private void Awake()
        {
            _animator = GetComponent<Animator>();
        }

        private void OnEnable()
        {
            SetPrimitivesVisible(false);
        }

        private void OnDisable()
        {
            SetPrimitivesVisible(true);
        }

        /// <summary>프리미티브 렌더러를 켜고 끈다. 콜라이더(히트박스)는 그대로 둔다.</summary>
        private void SetPrimitivesVisible(bool isVisible)
        {
            if (_hiddenRenderers == null)
            {
                var list = new System.Collections.Generic.List<Renderer>();
                if (_primitiveRoots != null)
                {
                    foreach (Transform root in _primitiveRoots)
                    {
                        if (root == null)
                        {
                            continue;
                        }

                        foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
                        {
                            // 빛 전조 구슬은 계속 보여야 한다.
                            if (r.GetComponentInParent<Light>() != null)
                            {
                                continue;
                            }

                            list.Add(r);
                        }
                    }
                }

                _hiddenRenderers = list.ToArray();
            }

            foreach (Renderer r in _hiddenRenderers)
            {
                if (r != null)
                {
                    r.enabled = isVisible;
                }
            }
        }

        private void OnAnimatorIK(int layerIndex)
        {
            Vector3 hip = _upperBody.TransformPoint(_hipOffset);
            _animator.bodyPosition = hip;
            _animator.bodyRotation = _upperBody.rotation;

            SetFoot(AvatarIKGoal.LeftFoot, AvatarIKHint.LeftKnee, _leftFoot);
            SetFoot(AvatarIKGoal.RightFoot, AvatarIKHint.RightKnee, _rightFoot);
        }

        private void SetFoot(AvatarIKGoal goal, AvatarIKHint hint, Transform foot)
        {
            Vector3 position = foot.position + Vector3.up * _footHeightOffset;
            _animator.SetIKPositionWeight(goal, 1f);
            _animator.SetIKRotationWeight(goal, 1f);
            _animator.SetIKPosition(goal, position);
            _animator.SetIKRotation(goal, foot.rotation);

            _animator.SetIKHintPositionWeight(hint, 1f);
            _animator.SetIKHintPosition(hint, position + Vector3.up * 3f + foot.forward * _kneeHintForward);
        }

        #endregion
    }
}
