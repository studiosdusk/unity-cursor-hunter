using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CursorHunter.Progression.ResearchPrototype
{
    [Serializable]
    public sealed class ResearchMapPlacement
    {
        public string id;
        public ResearchDefinition definition;
        public Vector2 position;
        public ResearchCost[] costs = Array.Empty<ResearchCost>();
        public ResearchRankExtraCosts[] extraCosts = Array.Empty<ResearchRankExtraCosts>();
        public List<string> prerequisites = new List<string>();
        public int requiredPrerequisites;

        public ResearchPrice GetPrice(int rankIndex) =>
            new ResearchPrice(costs[rankIndex], ResearchRankExtraCosts.At(extraCosts, rankIndex));
    }

    [CreateAssetMenu(menuName = "Cursor Hunter/Research/Map Version")]
    public sealed class ResearchMapDefinition : ScriptableObject
    {
        public const float GridSpacing = 150f;
        public string versionId;
        public string description;
        [HideInInspector] public bool isolatedTest;
        [HideInInspector] public bool useGridLayout;
        public List<ResearchMapPlacement> nodes = new List<ResearchMapPlacement>();

        public static Vector2Int CellAt(Vector2 position) => Vector2Int.RoundToInt(position / GridSpacing);

        public static Vector2 CellPosition(Vector2Int cell) => (Vector2)cell * GridSpacing;

        public List<string> Validate()
        {
            var errors = new List<string>();
            if (string.IsNullOrWhiteSpace(versionId)) errors.Add("버전 이름을 입력해 주세요.");
            if (nodes == null || nodes.Count == 0) { errors.Add("노드를 하나 이상 추가해 주세요."); return errors; }
            var byId = new Dictionary<string, ResearchMapPlacement>(StringComparer.Ordinal);
            var uniqueEffects = new HashSet<string>(StringComparer.Ordinal);
            var occupiedCells = new HashSet<Vector2Int>();
            foreach (var node in nodes)
            {
                if (node == null) { errors.Add("비어 있는 노드 데이터가 있습니다."); continue; }
                if (string.IsNullOrWhiteSpace(node.id) || byId.ContainsKey(node.id))
                { errors.Add("노드 ID가 비어 있거나 중복됩니다: " + node.id); continue; }
                byId.Add(node.id, node);
                var position = node.position;
                if (float.IsNaN(position.x) || float.IsNaN(position.y) || float.IsInfinity(position.x) || float.IsInfinity(position.y))
                    errors.Add(node.id + ": 위치 좌표를 확인해 주세요.");
                else if (useGridLayout)
                {
                    var cell = CellAt(position);
                    if (position != CellPosition(cell)) errors.Add(node.id + ": 격자 위에 배치해 주세요.");
                    if (!occupiedCells.Add(cell)) errors.Add(node.id + ": 같은 격자에 다른 노드가 이미 있습니다.");
                }
                if (node.definition == null) { errors.Add(node.id + ": 연구가 지정되지 않았습니다. '연구 종류 선택'에서 연구를 선택해 주세요."); continue; }
                if (!node.definition.TryValidate(out _)) errors.Add(node.id + ": 연구 SO의 표시 정보 또는 효과를 확인해 주세요.");
                var game = node.definition.gameplay;
                string uniqueKey = game?.UniquePlacementKey;
                if (uniqueKey != null && !uniqueEffects.Add(uniqueKey))
                    errors.Add(node.id + ": 같은 해금, 생산량 또는 같은 차수의 전투 시간 연구가 중복되었습니다.");
                if (node.costs == null || !node.definition.HasCostRows(node.costs.Length) ||
                    (node.extraCosts != null && node.extraCosts.Length != 0 && node.extraCosts.Length != node.costs.Length))
                    errors.Add(node.definition.UsesUnlockPresentation
                        ? node.id + ": 해금 비용을 설정하려면 연구 종류를 다시 선택해 주세요."
                        : node.id + $": 비용 행이 {node.costs?.Length ?? 0}개입니다. 최대 레벨 {node.definition.MaxRank}개에 맞게 연구 종류를 다시 선택하고 비용을 설정해 주세요.");
                else for (int i = 0; i < node.definition.MaxRank; i++)
                {
                    string level = node.definition.UsesUnlockPresentation ? "해금" : (i + 1) + "레벨";
                    var price = node.GetPrice(i);
                    if (!price.IsValid)
                    {
                        var rows = Enumerable.Range(0, price.Count).Select(index =>
                            (string.IsNullOrEmpty(price[index].currencyId) ? "미선택" : price[index].currencyId) + " " + price[index].amount);
                        errors.Add(node.id + $": {level} 비용 ({string.Join(", ", rows)})을 확인해 주세요. 재화는 중복할 수 없고 수량은 0 이상이어야 합니다.");
                    }
                }
            }
            foreach (var node in byId.Values)
            {
                var dependencies = node.prerequisites ?? new List<string>();
                if (node.requiredPrerequisites < (dependencies.Count == 0 ? 0 : 1) || node.requiredPrerequisites > dependencies.Count)
                    errors.Add(node.id + $": 선행 노드 {dependencies.Count}개 중 필요한 수가 {node.requiredPrerequisites}개입니다. 연결이 있으면 1~{dependencies.Count}, 없으면 0으로 설정해 주세요.");
                var seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (string id in dependencies)
                {
                    if (string.IsNullOrWhiteSpace(id)) errors.Add(node.id + ": 선행 노드가 지정되지 않은 연결을 삭제해 주세요.");
                    else if (id == node.id) errors.Add(node.id + ": 자기 자신으로 연결할 수 없습니다. 해당 연결을 삭제해 주세요.");
                    else if (!byId.ContainsKey(id)) errors.Add(node.id + ": 선행 노드 '" + id + "'를 찾을 수 없습니다. 해당 연결을 삭제해 주세요.");
                    else if (!seen.Add(id)) errors.Add(node.id + ": 선행 노드 '" + id + "'에 중복 연결되어 있습니다. 중복 연결을 삭제해 주세요.");
                }
            }
            var visiting = new HashSet<string>();
            var visited = new HashSet<string>();
            var path = new List<string>();
            List<string> cycle = null;
            bool Visit(string id)
            {
                if (visited.Contains(id)) return false;
                if (!visiting.Add(id)) { int index = path.IndexOf(id); cycle = path.Skip(index).Concat(new[] { id }).ToList(); return true; }
                path.Add(id);
                foreach (string prerequisite in byId[id].prerequisites ?? new List<string>())
                    if (prerequisite != null && byId.ContainsKey(prerequisite) && Visit(prerequisite)) return true;
                path.RemoveAt(path.Count - 1); visiting.Remove(id); visited.Add(id); return false;
            }
            if (byId.Keys.Any(Visit)) errors.Add("선행 연결이 순환합니다: " + string.Join(" → ", cycle) + ". 연결을 하나 이상 삭제해 주세요.");
            var dedicatedUnlockTargets = new HashSet<string>(byId.Values.Select(node => node.definition?.gameplay)
                .Where(game => game?.IsDedicatedMonsterUnlock == true).Select(game => game.targetId), StringComparer.Ordinal);
            foreach (var node in byId.Values)
            {
                var game = node.definition?.gameplay;
                if (game == null) continue;
                bool hasDedicatedUnlock = game.IsMonster && dedicatedUnlockTargets.Contains(game.targetId);
                if (!game.RequiresUnlock(true, hasDedicatedUnlock)) continue;
                var unlockIds = new HashSet<string>(byId.Values
                    .Where(candidate => candidate.definition?.gameplay?.IsUnlockFor(game, hasDedicatedUnlock) == true)
                    .Select(candidate => candidate.id), StringComparer.Ordinal);
                if (!game.RequiresUnlock(unlockIds.Count > 0, hasDedicatedUnlock)) continue;
                if (unlockIds.Count == 0)
                {
                    errors.Add(node.id + (game.IsMonster ? ": 이 몬스터의 해금 연구를 먼저 배치해 주세요." : ": 대상 스킬의 해금 연구가 없습니다."));
                    continue;
                }
                var visitingWithoutUnlock = new HashSet<string>();
                var memo = new Dictionary<string, bool>();
                bool ReachableWithoutUnlock(string id)
                {
                    if (unlockIds.Contains(id) || !byId.TryGetValue(id, out var current)) return false;
                    if (memo.TryGetValue(id, out bool cached)) return cached;
                    if (!visitingWithoutUnlock.Add(id)) return false;
                    var prerequisites = current.prerequisites ?? new List<string>();
                    int count = prerequisites.Count(ReachableWithoutUnlock);
                    visitingWithoutUnlock.Remove(id);
                    bool reachable = prerequisites.Count == 0 || count >= current.requiredPrerequisites;
                    memo[id] = reachable;
                    return reachable;
                }
                if (ReachableWithoutUnlock(node.id))
                    errors.Add(node.id + ": 대상 해금 연구를 구매하지 않고 도달할 수 있습니다. 해금 노드가 필수 선행 조건이 되도록 연결해 주세요.");
            }
            return errors;
        }
    }
}
