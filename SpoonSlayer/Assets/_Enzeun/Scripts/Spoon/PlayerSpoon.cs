using System;
using Enzeun.SO;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Enzeun.Runtime
{
    /// <summary>
    /// 플레이어가 지금 든 숟가락 재질. 런타임 상태라 SO가 아니라 여기 둔다.
    /// 재질은 외형 등급이고, 저장된 총 강화 횟수(<see cref="PlayerProgress.TotalUpgrades"/>)로 정한다(2026-12-11 확정).
    /// </summary>
    public class PlayerSpoon : MonoBehaviour
    {
        #region Spoon

        [SerializeField, Required, LabelText("숟가락 수치")]
        private SpoonData _data;

        [SerializeField, LabelText("시작 재질")]
        private SpoonMaterial _startMaterial = SpoonMaterial.Dirt;

        /// <summary>재질이 바뀔 때만 발생한다(이전, 다음).</summary>
        public event Action<SpoonMaterial, SpoonMaterial> MaterialChanged;

        [ShowInInspector, ReadOnly, LabelText("현재 재질")]
        public SpoonMaterial Material { get; private set; }

        public SpoonData Data => _data;
        public Color Color => _data.GetColor(Material);

        private void Awake()
        {
            Material = _data.ResolveMaterial(PlayerProgress.TotalUpgrades, PlayerProgress.IsBossCleared(_data.FinalBossId));
            if (Material == SpoonMaterial.None)
            {
                Material = _startMaterial;
            }
        }

        public void SetMaterial(SpoonMaterial next)
        {
            if (Material == next || next == SpoonMaterial.None)
            {
                return;
            }

            SpoonMaterial prev = Material;
            Material = next;
            MaterialChanged?.Invoke(prev, next);
        }

        /// <summary>
        /// 다음 재질로 올린다. 금수저면 아무것도 하지 않고 false.
        /// </summary>
        public bool Upgrade()
        {
            SpoonMaterial next = _data.GetNextMaterial(Material);
            if (next == SpoonMaterial.None)
            {
                return false;
            }

            SetMaterial(next);
            return true;
        }

        [Button("다음 재질로 (테스트)")]
        private void DebugUpgrade()
        {
            if (Application.isPlaying)
            {
                Upgrade();
            }
        }

        #endregion
    }
}
