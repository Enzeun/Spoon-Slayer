using Enzeun.SO;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Enzeun.Runtime
{
    /// <summary>
    /// 같은 모델을 쓰는 변형 보스(얼음·용암·흑요석 거인)의 색을 BossData 값으로 바꾼다.
    /// 2026-12-12 임시: 2~4번 보스(거대 트롤·크라켄 등)가 생기기 전까지 Tier 진행을 시험하려고 바위 거인을 색만 바꿔 쓴다.
    /// </summary>
    public class BossVariantLook : MonoBehaviour
    {
        #region Look

        [SerializeField, Required, LabelText("보스")]
        private BossController _boss;

        [SerializeField, LabelText("색을 바꿀 렌더러")]
        private Renderer[] _renderers;

        private MaterialPropertyBlock _block;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private void OnEnable()
        {
            _boss.DataResolved += Apply;
            Apply(_boss.Data);
        }

        private void OnDisable()
        {
            _boss.DataResolved -= Apply;
        }

        private void Apply(BossData data)
        {
            if (data == null)
            {
                return;
            }

            _block ??= new MaterialPropertyBlock();
            bool hasEmission = data.EmissionTint.maxColorComponent > 0f;
            for (int i = 0; i < _renderers.Length; i++)
            {
                Renderer target = _renderers[i];
                if (target == null)
                {
                    continue;
                }

                target.GetPropertyBlock(_block);
                _block.SetColor(BaseColorId, data.Tint);
                if (hasEmission)
                {
                    _block.SetColor(EmissionColorId, data.EmissionTint);
                }

                target.SetPropertyBlock(_block);
            }
        }

        #endregion
    }
}
