using System;
using System.Collections.Generic;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Enzeun.SO
{
    /// <summary>
    /// 숟가락 재질. 0번은 SO 설정값 규칙에 따라 None.
    /// </summary>
    public enum SpoonMaterial
    {
        None = 0,
        Dirt = 1,
        Bronze = 2,
        Iron = 3,
        Silver = 4,
        Gold = 5,
    }

    /// <summary>
    /// 재질 하나의 수치.
    /// </summary>
    [Serializable]
    public struct SpoonTier
    {
        [SerializeField, LabelText("재질")]
        private SpoonMaterial _material;

        [SerializeField, LabelText("1타 데미지"), MinValue(1)]
        private int _damage;

        [SerializeField, LabelText("임시 색")]
        private Color _color;

        public SpoonMaterial Material => _material;
        public int Damage => _damage;
        public Color Color => _color;

        public SpoonTier(SpoonMaterial material, int damage, Color color)
        {
            _material = material;
            _damage = damage;
            _color = color;
        }
    }

    /// <summary>
    /// 숟가락 재질별 수치. 기본값은 GDD "숟가락 강화" 표(제안)를 따른다.
    /// GDD 원문 규칙: 재질은 흙 → 동 → 철 → 은 → 금. 강화하면 1타 데미지가 오른다.
    /// 공격 속도는 클릭 속도가 정하므로 강화로 올리지 않는다.
    /// </summary>
    [CreateAssetMenu(fileName = "SpoonData", menuName = "Enzeun/Spoon Data")]
    public class SpoonData : ScriptableObject
    {
        [SerializeField, LabelText("재질별 수치 (제안)"), ListDrawerSettings(ShowFoldout = false)]
        private List<SpoonTier> _tiers = new List<SpoonTier>
        {
            new SpoonTier(SpoonMaterial.Dirt, 1, new Color(0.45f, 0.32f, 0.2f)),
            new SpoonTier(SpoonMaterial.Bronze, 2, new Color(0.8f, 0.5f, 0.25f)),
            new SpoonTier(SpoonMaterial.Iron, 4, new Color(0.25f, 0.25f, 0.28f)),
            new SpoonTier(SpoonMaterial.Silver, 8, new Color(0.85f, 0.87f, 0.9f)),
            new SpoonTier(SpoonMaterial.Gold, 16, new Color(1f, 0.82f, 0.2f)),
        };

        public IReadOnlyList<SpoonTier> Tiers => _tiers;

        /// <summary>
        /// 재질의 1타 데미지. 목록에 없는 재질이면 경고를 남기고 1을 돌려준다.
        /// </summary>
        public int GetDamage(SpoonMaterial material)
        {
            if (TryGetTier(material, out SpoonTier tier))
            {
                return tier.Damage;
            }

            Debug.LogWarning($"[SpoonData] : {material} 재질의 수치가 없어 데미지 1을 사용합니다.");
            return 1;
        }

        /// <summary>
        /// 재질의 임시 색. 목록에 없으면 흰색.
        /// </summary>
        public Color GetColor(SpoonMaterial material)
        {
            if (TryGetTier(material, out SpoonTier tier))
            {
                return tier.Color;
            }

            return Color.white;
        }

        /// <summary>
        /// 다음 재질. 금수저이거나 목록에 없으면 None.
        /// </summary>
        public SpoonMaterial GetNextMaterial(SpoonMaterial material)
        {
            for (int i = 0; i < _tiers.Count - 1; i++)
            {
                if (_tiers[i].Material == material)
                {
                    return _tiers[i + 1].Material;
                }
            }

            return SpoonMaterial.None;
        }

        private bool TryGetTier(SpoonMaterial material, out SpoonTier tier)
        {
            for (int i = 0; i < _tiers.Count; i++)
            {
                if (_tiers[i].Material == material)
                {
                    tier = _tiers[i];
                    return true;
                }
            }

            tier = default;
            return false;
        }
    }
}
