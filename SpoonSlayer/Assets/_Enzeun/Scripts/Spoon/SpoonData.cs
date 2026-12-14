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
        /// <summary>용수저. 마지막 보스(레드 드래곤)를 처음 잡으면 받는 특별 외형(2026-12-12 임시, GDD 특별 보상 미결정).</summary>
        Dragon = 6,
    }

    /// <summary>
    /// 재질 하나의 수치.
    /// </summary>
    [Serializable]
    public struct SpoonTier
    {
        [SerializeField, LabelText("재질")]
        private SpoonMaterial _material;

        [SerializeField, LabelText("1타 데미지 (2026-12-11부터 안 씀, 데미지는 스킬 트리)"), MinValue(1)]
        private int _damage;

        [SerializeField, LabelText("필요한 총 강화 횟수"), MinValue(0)]
        [Tooltip("확정: 흙 0, 동 10, 철 20. 은·금은 미결정(임시 28, 36 = 트리 전체).")]
        private int _requiredUpgrades;

        [SerializeField, LabelText("임시 색")]
        private Color _color;

        public SpoonMaterial Material => _material;
        public int Damage => _damage;
        public Color Color => _color;
        public int RequiredUpgrades => _requiredUpgrades;

        public SpoonTier(SpoonMaterial material, int damage, Color color, int requiredUpgrades)
        {
            _material = material;
            _damage = damage;
            _color = color;
            _requiredUpgrades = requiredUpgrades;
        }
    }

    /// <summary>
    /// 숟가락 재질별 수치. GDD "숟가락 강화"(확정 2026-12-11):
    /// - 재질은 흙 → 동 → 철 → 은 → 금. 재질은 외형 등급이다. 성장 시스템의 총 강화 횟수가 정해진 수에 이르면 올라간다.
    /// - 데미지·자동 공격 같은 실제 능력은 각 강화 항목(스킬 트리)이 정한다.
    /// </summary>
    [CreateAssetMenu(fileName = "SpoonData", menuName = "Enzeun/Spoon Data")]
    public class SpoonData : ScriptableObject
    {
        [SerializeField, LabelText("재질별 수치 (제안)"), ListDrawerSettings(ShowFoldout = false)]
        private List<SpoonTier> _tiers = new List<SpoonTier>
        {
            new SpoonTier(SpoonMaterial.Dirt, 1, new Color(0.45f, 0.32f, 0.2f), 0),
            new SpoonTier(SpoonMaterial.Bronze, 2, new Color(0.8f, 0.5f, 0.25f), 10),
            new SpoonTier(SpoonMaterial.Iron, 4, new Color(0.25f, 0.25f, 0.28f), 20),
            new SpoonTier(SpoonMaterial.Silver, 8, new Color(0.85f, 0.87f, 0.9f), 28),
            new SpoonTier(SpoonMaterial.Gold, 16, new Color(1f, 0.82f, 0.2f), 53),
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

        [BoxGroup("용수저 (임시)"), SerializeField, LabelText("받는 조건: 이 보스 처치 (ID)")]
        private string _finalBossId = "reddragon";

        [BoxGroup("용수저 (임시)"), SerializeField, LabelText("용수저 색")]
        private Color _dragonColor = new Color(0.75f, 0.08f, 0.05f);

        public string FinalBossId => _finalBossId;

        /// <summary>
        /// 내 숟가락 재질. 마지막 보스를 잡았으면 강화 횟수와 상관없이 용수저, 아니면 강화 횟수로 정한다.
        /// </summary>
        public SpoonMaterial ResolveMaterial(int totalUpgrades, bool hasClearedFinalBoss)
        {
            if (hasClearedFinalBoss)
            {
                return SpoonMaterial.Dragon;
            }

            return GetMaterialForUpgrades(totalUpgrades);
        }

        /// <summary>
        /// 재질의 임시 색. 목록에 없으면 흰색.
        /// </summary>
        public Color GetColor(SpoonMaterial material)
        {
            if (material == SpoonMaterial.Dragon)
            {
                return _dragonColor;
            }

            if (TryGetTier(material, out SpoonTier tier))
            {
                return tier.Color;
            }

            return Color.white;
        }

        /// <summary>
        /// 총 강화 횟수로 정해지는 재질. 기준을 넘은 가장 높은 재질.
        /// </summary>
        public SpoonMaterial GetMaterialForUpgrades(int totalUpgrades)
        {
            SpoonMaterial result = SpoonMaterial.Dirt;
            for (int i = 0; i < _tiers.Count; i++)
            {
                if (totalUpgrades >= _tiers[i].RequiredUpgrades)
                {
                    result = _tiers[i].Material;
                }
            }

            return result;
        }

        /// <summary>
        /// 다음 재질까지 필요한 총 강화 횟수. 금수저면 -1.
        /// </summary>
        public int GetNextRequiredUpgrades(SpoonMaterial material)
        {
            SpoonMaterial next = GetNextMaterial(material);
            if (next == SpoonMaterial.None || !TryGetTier(next, out SpoonTier tier))
            {
                return -1;
            }

            return tier.RequiredUpgrades;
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
