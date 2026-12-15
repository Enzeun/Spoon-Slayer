using MoreMountains.Feedbacks;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Enzeun.Runtime
{
    /// <summary>
    /// 약점 몰이 실험(2026-12-15)의 다리 색 표시. 열린 다리는 밝게 빛나고, 보호막 다리는 푸르게 어두워진다.
    /// 약점 몰이 모드가 아니면 아무것도 바꾸지 않는다. 그로기 중에는 모든 다리를 원래 색으로 둔다(어디든 맞음).
    /// </summary>
    public class BossHerdView : MonoBehaviour
    {
        #region HerdView

        [SerializeField, Required, LabelText("보스")]
        private BossController _boss;

        [SerializeField, LabelText("다리 (공격 지점 번호 순서)")]
        [Tooltip("BossBody 공격 지점 번호와 같은 순서. 각 다리 아래 렌더러의 색을 바꾼다.")]
        private Transform[] _legRoots;

        [SerializeField, LabelText("열린 다리 색")]
        private Color _openColor = new Color(1f, 0.85f, 0.2f);

        [SerializeField, LabelText("보호막 다리 색")]
        private Color _shieldColor = new Color(0.25f, 0.45f, 0.9f);

        [SerializeField, LabelText("열린 다리가 바뀔 때 연출 (소리)")]
        [Tooltip("\"저쪽이야\" 신호. 새로 열린 다리 자리에서 재생한다. 비어 있으면 없음.")]
        private MMF_Player _openLegFeedbacks;

        private Renderer[][] _renderers;
        private Color[][] _baseColors;
        private MaterialPropertyBlock _block;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private void Awake()
        {
            _block = new MaterialPropertyBlock();
            _renderers = new Renderer[_legRoots.Length][];
            _baseColors = new Color[_legRoots.Length][];
            for (int i = 0; i < _legRoots.Length; i++)
            {
                _renderers[i] = _legRoots[i].GetComponentsInChildren<Renderer>(true);
                _baseColors[i] = new Color[_renderers[i].Length];
                for (int j = 0; j < _renderers[i].Length; j++)
                {
                    Material material = _renderers[i][j].sharedMaterial;
                    _baseColors[i][j] = material != null && material.HasProperty(BaseColorId) ? material.GetColor(BaseColorId) : Color.white;
                }
            }
        }

        private void OnEnable()
        {
            _boss.OpenLegChanged += OnOpenLegChanged;
            _boss.StateChanged += OnStateChanged;
            Refresh();
        }

        private void OnDisable()
        {
            _boss.OpenLegChanged -= OnOpenLegChanged;
            _boss.StateChanged -= OnStateChanged;
        }

        private void OnOpenLegChanged(int prev, int next)
        {
            Refresh();

            // 처음 정해질 때(prev < 0)는 울리지 않고, 옮겨 갈 때만 울린다.
            if (_openLegFeedbacks == null || prev < 0 || !_boss.IsHerdMode || next < 0 || next >= _legRoots.Length)
            {
                return;
            }

            _openLegFeedbacks.PlayFeedbacks(_legRoots[next].position);
        }

        private void OnStateChanged(BossState prev, BossState next)
        {
            Refresh();
        }

        private void Refresh()
        {
            if (_renderers == null)
            {
                return;
            }

            bool isActive = _boss.IsHerdMode && _boss.State != BossState.Groggy;
            for (int i = 0; i < _renderers.Length; i++)
            {
                for (int j = 0; j < _renderers[i].Length; j++)
                {
                    Color color = _baseColors[i][j];
                    if (isActive)
                    {
                        color = i == _boss.OpenLeg ? _openColor : _shieldColor;
                    }

                    _renderers[i][j].GetPropertyBlock(_block);
                    _block.SetColor(BaseColorId, color);
                    _renderers[i][j].SetPropertyBlock(_block);
                }
            }
        }

        #endregion
    }
}
