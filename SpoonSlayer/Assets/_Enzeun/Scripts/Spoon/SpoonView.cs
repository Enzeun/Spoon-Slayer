using DG.Tweening;
using Enzeun.SO;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Enzeun.Runtime
{
    /// <summary>
    /// 화면 아래 숟가락 든 손(임시 프리미티브). 휘두르기·패링 자세·재질 색만 맡는다.
    /// 내 화면에서만 보이는 연출이다. 다른 플레이어에게 보이는 몸은 2주차에 따로 만든다.
    /// </summary>
    public class SpoonView : MonoBehaviour
    {
        #region View

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [BoxGroup("참조"), SerializeField, Required, LabelText("숟가락")]
        private PlayerSpoon _spoon;

        [BoxGroup("참조"), SerializeField, Required, LabelText("공격")]
        private SpoonAttack _attack;

        [BoxGroup("참조"), SerializeField, Required, LabelText("패링")]
        private PlayerParry _parry;

        [BoxGroup("참조"), SerializeField, Required, LabelText("움직일 손 (자식)")]
        private Transform _hand;

        [BoxGroup("참조"), SerializeField, LabelText("재질 색을 칠할 렌더러")]
        private Renderer[] _spoonRenderers;

        [BoxGroup("연출 (임시)"), SerializeField, LabelText("휘두르기 회전(도)")]
        private Vector3 _swingPunchRotation = new Vector3(55f, -10f, 0f);

        [BoxGroup("연출 (임시)"), SerializeField, LabelText("휘두르기 시간(초)"), MinValue(0.01f)]
        private float _swingDuration = 0.09f;

        [BoxGroup("연출 (임시)"), SerializeField, LabelText("패링 자세 이동(m)")]
        private Vector3 _parryPunchPosition = new Vector3(-0.15f, 0.12f, 0.1f);

        [BoxGroup("연출 (임시)"), SerializeField, LabelText("패링 자세 회전(도)")]
        private Vector3 _parryPunchRotation = new Vector3(0f, 0f, 80f);

        [BoxGroup("연출 (임시)"), SerializeField, LabelText("패링 자세 시간(초)"), MinValue(0.01f)]
        private float _parryDuration = 0.3f;

        private Vector3 _handBasePosition;
        private Quaternion _handBaseRotation;
        private Sequence _motion;
        private MaterialPropertyBlock _block;

        private void Awake()
        {
            _handBasePosition = _hand.localPosition;
            _handBaseRotation = _hand.localRotation;
            _block = new MaterialPropertyBlock();
        }

        private void OnEnable()
        {
            _attack.SwingCountChanged += OnSwingCountChanged;
            _parry.PressCountChanged += OnParryPressCountChanged;
            _spoon.MaterialChanged += OnMaterialChanged;
        }

        private void Start()
        {
            // PlayerSpoon.Awake가 먼저 끝났다는 보장이 OnEnable 시점엔 없어서 Start에서 칠한다.
            ApplyColor(_spoon.Color);
        }

        private void OnDisable()
        {
            _attack.SwingCountChanged -= OnSwingCountChanged;
            _parry.PressCountChanged -= OnParryPressCountChanged;
            _spoon.MaterialChanged -= OnMaterialChanged;
            StopMotion();
        }

        private void OnSwingCountChanged(int prev, int next)
        {
            StopMotion();
            _motion = DOTween.Sequence()
                .Join(_hand.DOPunchRotation(_swingPunchRotation, _swingDuration, 1, 0f))
                .Join(_hand.DOPunchPosition(new Vector3(0f, -0.05f, 0.12f), _swingDuration, 1, 0f))
                .SetLink(gameObject);
        }

        private void OnParryPressCountChanged(int prev, int next)
        {
            StopMotion();
            _motion = DOTween.Sequence()
                .Join(_hand.DOPunchPosition(_parryPunchPosition, _parryDuration, 1, 0f))
                .Join(_hand.DOPunchRotation(_parryPunchRotation, _parryDuration, 1, 0f))
                .SetLink(gameObject);
        }

        private void OnMaterialChanged(SpoonMaterial prev, SpoonMaterial next)
        {
            ApplyColor(_spoon.Color);
        }

        private void StopMotion()
        {
            // 연출이 끝나기 전에 새로 시작하면 원래 자세로 돌린 뒤 시작한다. 안 그러면 손이 점점 틀어진다.
            if (_motion != null && _motion.IsActive())
            {
                _motion.Kill();
            }

            _motion = null;
            _hand.localPosition = _handBasePosition;
            _hand.localRotation = _handBaseRotation;
        }

        private void ApplyColor(Color color)
        {
            if (_spoonRenderers == null)
            {
                return;
            }

            for (int i = 0; i < _spoonRenderers.Length; i++)
            {
                Renderer target = _spoonRenderers[i];
                if (target == null)
                {
                    continue;
                }

                target.GetPropertyBlock(_block);
                _block.SetColor(BaseColorId, color);
                target.SetPropertyBlock(_block);
            }
        }

        #endregion
    }
}
