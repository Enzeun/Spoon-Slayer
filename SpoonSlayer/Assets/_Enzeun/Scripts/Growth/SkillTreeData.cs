using System;
using System.Collections.Generic;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.Localization;

namespace Enzeun.SO
{
    /// <summary>
    /// 스킬 트리 칸이 올리는 능력. 0번은 SO 설정값 규칙에 따라 None(트리 시작 칸처럼 효과 없음).
    /// </summary>
    public enum SkillStat
    {
        None = 0,
        HitDamage = 1,
        AutoAttack = 2,
        WeakpointDamage = 3,
        GroggyGain = 4,
        GroggyDuration = 5,
        GroggyDamage = 6,
        /// <summary>한 대 더 버티기(옛 "최대 체력"). 에셋에는 숫자로 저장되므로 이름만 바꿨다(2026-12-15).</summary>
        ExtraHit = 7,
        FastRecover = 8,
        ReviveHits = 9,
        JumpHeight = 10,
        /// <summary>낙법(옛 "불꽃 견디기", 에셋에는 숫자로 저장되므로 이름만 바꿨다). 2026-12-15.</summary>
        Breakfall = 11,
        DiveCounter = 12,
        // 13은 옛 "더 멀리 날아가기"(2026-12-15 삭제). 번호는 다시 쓰지 않는다.
        MoveSpeed = 14,
        /// <summary>긴 숟가락: 공격 사거리 +m.</summary>
        Reach = 15,
        /// <summary>대박 숟가락: 한 대가 대박이 될 확률.</summary>
        Jackpot = 16,
        /// <summary>받아치기: 패링 성공 뒤 데미지 +비율.</summary>
        Counter = 17,
    }

    /// <summary>
    /// 스킬 트리 가지. 0번은 None(시작 칸).
    /// </summary>
    public enum SkillBranch
    {
        None = 0,
        Attack = 1,
        Parry = 2,
        Survival = 3,
        /// <summary>재주(높이 뛰기 같은 동작 강화 + 웃음용 강화, GDD 병맛 가지 후보). 2026-12-12 임시.</summary>
        Fun = 4,
    }

    /// <summary>
    /// 칸 한 단계. 열 때 드는 비용과 그 단계가 속한 Tier(5T → 1T, 숫자가 작을수록 뒤).
    /// </summary>
    [Serializable]
    public struct SkillLevel
    {
        [SerializeField, LabelText("비용"), MinValue(0), HorizontalGroup("L")]
        private int _cost;

        [SerializeField, LabelText("Tier"), Range(1, 9), HorizontalGroup("L")]
        private int _tier;

        public int Cost => _cost;
        public int Tier => _tier;

        public SkillLevel(int cost, int tier)
        {
            _cost = cost;
            _tier = tier;
        }
    }

    /// <summary>
    /// 스킬 트리 칸 하나(여러 단계를 가진 강화 하나).
    /// </summary>
    [Serializable]
    public class SkillNode
    {
        [SerializeField, LabelText("ID (저장 키, 바꾸지 말 것)")]
        private string _id;

        [SerializeField, LabelText("가지")]
        private SkillBranch _branch;

        [SerializeField, LabelText("능력")]
        private SkillStat _stat;

        [SerializeField, LabelText("1단계 효과량")]
        [Tooltip("능력마다 단위가 다르다. 1타 데미지 +1, 약점 +0.2(=20%), 그로기 배율 +0.1(=10%), 그로기 지속 +0.5초, 그로기 데미지 +0.1, 최대 체력 +10, 빨리 일어나기 0.1(=10%), 부활 타수 2. 자동 공격은 아래 표.")]
        private float _valuePerLevel = 1f;

        [SerializeField, LabelText("이름 (UI 테이블)")]
        private LocalizedString _displayName;

        [SerializeField, LabelText("설명 (UI 테이블, {0} = 1단계 효과)")]
        private LocalizedString _description;

        [SerializeField, LabelText("앞 칸 ID (비면 처음부터)")]
        private string _requiredNodeId;

        [SerializeField, LabelText("앞 칸 필요 단계"), MinValue(0)]
        private int _requiredLevel = 1;

        [SerializeField, LabelText("단계별 비용·Tier"), ListDrawerSettings(ShowFoldout = false)]
        private List<SkillLevel> _levels = new List<SkillLevel>();

        public string Id => _id;
        public SkillBranch Branch => _branch;
        public SkillStat Stat => _stat;
        public float ValuePerLevel => _valuePerLevel;
        public LocalizedString DisplayName => _displayName;
        public LocalizedString Description => _description;
        public string RequiredNodeId => _requiredNodeId;
        public int RequiredLevel => _requiredLevel;
        public IReadOnlyList<SkillLevel> Levels => _levels;
        public int MaxLevel => _levels.Count;

        public SkillNode(string id, SkillBranch branch, SkillStat stat, float valuePerLevel, string requiredNodeId, int requiredLevel, params SkillLevel[] levels)
        {
            _id = id;
            _branch = branch;
            _stat = stat;
            _valuePerLevel = valuePerLevel;
            _requiredNodeId = requiredNodeId;
            _requiredLevel = requiredLevel;
            _levels = new List<SkillLevel>(levels);
        }

        public void SetText(LocalizedString displayName, LocalizedString description)
        {
            _displayName = displayName;
            _description = description;
        }
    }

    /// <summary>
    /// 스킬 트리 설정. GDD "성장 시스템"(확정 2026-12-11, 트리 초안·비용·Tier 배치는 제안).
    /// GDD 원문 규칙:
    /// - 보스를 잡을 때마다 보상을 받고, 보상으로 칸을 연다. 앞 칸을 열어야 다음 칸을 열 수 있다.
    /// - 트리를 5T → 1T로 나눈다. 처음에는 5T만, 보스를 하나 처음 깰 때마다 다음 Tier가 열린다.
    /// - 자동 공격은 처음부터 있다(하이브리드, 2026-12-15 사용자 결정): 누르고 있으면 초당 2타, 연타하면 상한(10)까지 더 빠르게.
    ///   강화 단계마다 초당 3 → 4 → 6 → 8 → 10. 5단계는 막바지 강화(1T).
    /// - 그로기 배율은 한 칸마다 패링 1번에 쌓이는 양 +10%(기본값에 더하는 방식).
    /// - 연 칸의 수(총 강화 횟수)가 숟가락 외형(재질)을 정한다.
    /// </summary>
    [CreateAssetMenu(fileName = "SkillTreeData", menuName = "Enzeun/Skill Tree Data")]
    public class SkillTreeData : ScriptableObject
    {
        #region Tree

        [BoxGroup("Tier"), SerializeField, LabelText("Tier 수 (= 계획한 보스 수)"), Range(1, 9)]
        [Tooltip("확정 2026-12-11: Tier 수는 보스 수에 맞춘다. 처음 Tier는 처음부터 열려 있고, 마지막 Tier는 마지막 보스 바로 앞 보스를 깨면 열린다. 보스가 늘면 이 값과 칸 Tier를 같이 늘린다.")]
        private int _tierCount = 5;

        [BoxGroup("자동 공격"), SerializeField, LabelText("강화 전 초당 타수 (확정)")]
        [Tooltip("확정 2026-12-15: 처음부터 좌클릭을 누르고 있으면 이 속도로 때린다. 연타는 초당 상한까지 더 빠르게 때릴 수 있다.")]
        private float _baseAutoAttackRate = 2f;

        [BoxGroup("자동 공격"), SerializeField, LabelText("강화 단계별 초당 타수")]
        [Tooltip("제안 2026-12-15: 기본 2타보다 빨라야 하므로 1단계를 3으로 올렸다.")]
        private float[] _autoAttackRates = { 3f, 4f, 6f, 8f, 10f };

        [BoxGroup("칸"), SerializeField, LabelText("칸 목록"), ListDrawerSettings(ShowFoldout = true, ListElementLabelName = "Id")]
        private List<SkillNode> _nodes = new List<SkillNode>();

        public int TierCount => _tierCount;
        public IReadOnlyList<SkillNode> Nodes => _nodes;
        public float BaseAutoAttackRate => _baseAutoAttackRate;

        /// <summary>자동 공격 강화 단계(1부터)의 초당 타수. 0단계면 0(기본 속도는 <see cref="BaseAutoAttackRate"/>).</summary>
        public float GetAutoAttackRate(int level)
        {
            if (level <= 0 || _autoAttackRates == null || _autoAttackRates.Length == 0)
            {
                return 0f;
            }

            return _autoAttackRates[Mathf.Min(level, _autoAttackRates.Length) - 1];
        }

        public SkillNode FindNode(string id)
        {
            for (int i = 0; i < _nodes.Count; i++)
            {
                if (_nodes[i].Id == id)
                {
                    return _nodes[i];
                }
            }

            return null;
        }

        /// <summary>모든 칸의 단계 합(시작 칸 포함). 숟가락 재질 기준을 정할 때 본다.</summary>
        [ShowInInspector, ReadOnly, BoxGroup("칸"), LabelText("전체 단계 수")]
        public int TotalLevels
        {
            get
            {
                int total = 0;
                for (int i = 0; i < _nodes.Count; i++)
                {
                    total += _nodes[i].MaxLevel;
                }

                return total;
            }
        }

        /// <summary>
        /// GDD 트리 초안(36칸)으로 칸 목록을 다시 채운다. 이름·설명 키는 UI 테이블 ui.skill.&lt;id&gt;.name|desc.
        /// 비용과 Tier 배치는 GDD 미결정이라 임시값이다(작업메모 2026-12-12).
        /// </summary>
        [Button("GDD 초안으로 채우기 (덮어씀)"), BoxGroup("칸")]
        public void FillDraft()
        {
            // 비용: Tier가 뒤로 갈수록 비싸다(5T 20, 4T 40, 3T 70, 2T 110, 1T 160). 자동 공격 5단계만 250.
            // 앞 칸 조건이 "5단계"인 칸(약점·그로기 데미지·심폐소생)은 앞 칸 5단계가 2T라서 2T부터 시작한다.
            _nodes = new List<SkillNode>
            {
                new SkillNode("grip", SkillBranch.None, SkillStat.None, 0f, "", 0, L(0, 5)),
                new SkillNode("damage", SkillBranch.Attack, SkillStat.HitDamage, 1f, "grip", 1, L(20, 5), L(20, 5), L(40, 4), L(70, 3), L(110, 2)),
                new SkillNode("auto", SkillBranch.Attack, SkillStat.AutoAttack, 1f, "damage", 2, L(20, 5), L(40, 4), L(70, 3), L(110, 2), L(250, 1)),
                new SkillNode("weak", SkillBranch.Attack, SkillStat.WeakpointDamage, 0.2f, "damage", 5, L(110, 2), L(110, 2), L(160, 1)),
                new SkillNode("groggy", SkillBranch.Parry, SkillStat.GroggyGain, 0.1f, "grip", 1, L(20, 5), L(20, 5), L(40, 4), L(70, 3), L(110, 2)),
                new SkillNode("groggytime", SkillBranch.Parry, SkillStat.GroggyDuration, 0.5f, "groggy", 3, L(40, 4), L(70, 3), L(110, 2)),
                new SkillNode("groggydmg", SkillBranch.Parry, SkillStat.GroggyDamage, 0.1f, "groggy", 5, L(110, 2), L(110, 2), L(160, 1)),
                // 2026-12-15 사용자 결정: 체력 강화는 1단계(한 대 더 버티기)만. 뒤 칸 조건도 그에 맞춰 옮겼다.
                new SkillNode("hp", SkillBranch.Survival, SkillStat.ExtraHit, 1f, "grip", 1, L(70, 3)),
                new SkillNode("getup", SkillBranch.Survival, SkillStat.FastRecover, 0.1f, "hp", 1, L(40, 4), L(70, 3), L(110, 2)),
                new SkillNode("cpr", SkillBranch.Survival, SkillStat.ReviveHits, 2f, "getup", 3, L(110, 2), L(110, 2), L(160, 1)),

                // 2026-12-12 추가: 보스 대응 칸(Tier마다 그 Tier를 연 보스를 공략하는 칸)과 웃음 가지. 작업메모 2026-12-12.
                new SkillNode("jump", SkillBranch.Fun, SkillStat.JumpHeight, 0.15f, "grip", 1, L(70, 3), L(110, 2), L(160, 1)),
                new SkillNode("resist", SkillBranch.Survival, SkillStat.Breakfall, 0.1f, "getup", 1, L(70, 3), L(110, 2), L(160, 1)),
                new SkillNode("dive", SkillBranch.Parry, SkillStat.DiveCounter, 0.3f, "groggytime", 1, L(110, 2), L(160, 1), L(160, 1)),
// 2026-12-15 사용자 결정: "더 멀리 날아가기"를 빼고 긴 숟가락·대박 숟가락·받아치기를 넣는다(낙법과 반대라 헷갈림).
                new SkillNode("reach", SkillBranch.Fun, SkillStat.Reach, 0.3f, "grip", 1, L(20, 5), L(40, 4), L(70, 3)),
                new SkillNode("jackpot", SkillBranch.Attack, SkillStat.Jackpot, 0.02f, "damage", 1, L(40, 4), L(70, 3), L(110, 2)),
                new SkillNode("counter", SkillBranch.Parry, SkillStat.Counter, 0.5f, "groggy", 1, L(40, 4), L(70, 3), L(110, 2)),

                // 2026-12-15 사용자 컨펌: 날아간 뒤 보스에게 돌아오는 시간을 줄인다. 회피가 너무 쉬워지지 않게 최대 +15%.
                new SkillNode("move", SkillBranch.Fun, SkillStat.MoveSpeed, 0.05f, "grip", 1, L(20, 5), L(40, 4), L(70, 3)),
            };

            for (int i = 0; i < _nodes.Count; i++)
            {
                string id = _nodes[i].Id;
                _nodes[i].SetText(new LocalizedString("UI", $"ui.skill.{id}.name"), new LocalizedString("UI", $"ui.skill.{id}.desc"));
            }
        }

        private static SkillLevel L(int cost, int tier)
        {
            return new SkillLevel(cost, tier);
        }

        #endregion
    }
}
