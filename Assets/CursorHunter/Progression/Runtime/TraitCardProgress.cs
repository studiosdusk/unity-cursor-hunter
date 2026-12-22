using System;
using System.Collections.Generic;

namespace CursorHunter.Progression
{
    [Serializable]
    public sealed class TraitCardProgressData
    {
        public long points;
        public int remainingRerolls; // Legacy balance retained for pre-v20 saves only.
        public int rerolledSlots; // Bit i belongs to position i until the next deal.
        public string selectedStageId;
        public List<string> purchasedStageIds = new List<string>();
        public bool revealed;
        public List<string> ownedIds = new List<string>();
        public List<string> candidateIds = new List<string>();

        public TraitCardProgressData Copy() => new TraitCardProgressData
        {
            points = points, remainingRerolls = remainingRerolls, rerolledSlots = rerolledSlots,
            revealed = revealed, selectedStageId = selectedStageId,
            purchasedStageIds = new List<string>(purchasedStageIds ?? new List<string>()),
            ownedIds = new List<string>(ownedIds ?? new List<string>()),
            candidateIds = new List<string>(candidateIds ?? new List<string>())
        };
    }

    /// <summary>New, non-repeatable card draft. Save the complete next state before publishing it.</summary>
    public sealed class TraitCardProgress
    {
        private readonly List<string> catalog;
        private readonly Func<int, int> randomIndex;
        private readonly Func<TraitCardProgressData, bool> save;
        private readonly Func<string, int> drawWeight;
        private TraitCardProgressData state;

        public TraitCardProgress(IEnumerable<string> ids, TraitCardProgressData initial,
            Func<int, int> randomIndex, Func<TraitCardProgressData, bool> save,
            Func<string, int> drawWeight = null)
        {
            catalog = new List<string>(ids ?? throw new ArgumentNullException(nameof(ids)));
            if (catalog.Count == 0 || !Unique(catalog)) throw new ArgumentException("Invalid trait card catalog.");
            this.randomIndex = randomIndex ?? throw new ArgumentNullException(nameof(randomIndex));
            this.save = save ?? throw new ArgumentNullException(nameof(save));
            this.drawWeight = drawWeight ?? (_ => 1);
            if (catalog.Exists(id => this.drawWeight(id) < 1))
                throw new ArgumentException("Trait card draw weights must be positive.");
            Restore(initial ?? new TraitCardProgressData());
        }

        public long Points => state.points;
        public int Level => state.ownedIds.Count;
        public long RevealCost => (long)Level + 1;
        public bool Revealed => state.revealed;
        public bool Complete => state.ownedIds.Count == catalog.Count;
        public bool CanAffordReveal => !Complete && !Revealed && Points >= RevealCost;
        public bool CanReveal => CanAffordReveal && state.candidateIds.Count > 0;
        public bool CanReroll(int index) => Revealed && index >= 0 && index < state.candidateIds.Count &&
            (state.rerolledSlots & (1 << index)) == 0 && catalog.Count > Level + state.candidateIds.Count;
        public IReadOnlyList<string> OwnedIds => state.ownedIds.AsReadOnly();
        public IReadOnlyList<string> CandidateIds => state.candidateIds.AsReadOnly();
        public TraitCardProgressData Capture() => state.Copy();

        public void Restore(TraitCardProgressData value)
        {
            var next = value.Copy();
            if (ValidateDraft(next, catalog) != ProgressionLoadStatus.Loaded)
                throw new ArgumentException("Invalid or unsupported trait card progress.");
            state = next;
        }

        internal static ProgressionLoadStatus ValidateDraft(TraitCardProgressData next, ICollection<string> cardIds)
        {
            if (next.points < 0 || next.remainingRerolls < 0 || !Unique(next.ownedIds) || !Unique(next.candidateIds) ||
                next.candidateIds.Count > 3 || (next.revealed && next.candidateIds.Count == 0) ||
                (!next.revealed && next.rerolledSlots != 0) || (next.rerolledSlots >> next.candidateIds.Count) != 0)
                return ProgressionLoadStatus.Corrupt;
            foreach (string id in next.candidateIds)
                if (next.ownedIds.Contains(id)) return ProgressionLoadStatus.Corrupt;
            foreach (string id in next.ownedIds)
                if (!cardIds.Contains(id)) return ProgressionLoadStatus.Unsupported;
            foreach (string id in next.candidateIds)
                if (!cardIds.Contains(id)) return ProgressionLoadStatus.Unsupported;
            return ProgressionLoadStatus.Loaded;
        }

        // Called inside the existing experience/reward transaction, which saves or rolls this back.
        public void AddLevelPoints(int levels)
        {
            if (levels <= 0) return;
            state.points = state.points > long.MaxValue - levels ? long.MaxValue : state.points + levels;
        }

        // Called as part of a larger saved cheat transaction; the caller rolls back on failure.
        internal void SetPointsForTesting(long value)
        {
            if (value < 0) throw new ArgumentOutOfRangeException(nameof(value));
            state.points = value;
        }

        internal string SelectedStageId => state.selectedStageId;
        internal bool OwnsStage(string id) => state.purchasedStageIds.Contains(id);

        internal bool GrantStagesForTesting(IEnumerable<string> ids)
        {
            var next = state.Copy();
            foreach (string id in ids)
                if (!next.purchasedStageIds.Contains(id)) next.purchasedStageIds.Add(id);
            return next.purchasedStageIds.Count == state.purchasedStageIds.Count || Commit(next);
        }

        internal bool CommitStage(string id, bool purchase)
        {
            var next = state.Copy();
            if (purchase)
            {
                if (next.purchasedStageIds.Contains(id)) return false;
                next.purchasedStageIds.Add(id);
            }
            next.selectedStageId = id;
            return Commit(next);
        }

        public bool Prepare()
        {
            if (Complete || state.candidateIds.Count > 0) return true;
            var next = state.Copy();
            Deal(next);
            return Commit(next);
        }

        public bool Reveal()
        {
            if (!CanReveal) return false;
            var next = state.Copy();
            next.points -= RevealCost;
            next.revealed = true;
            return Commit(next);
        }

        public bool Select(string id)
        {
            if (!Revealed || !state.candidateIds.Contains(id) || state.ownedIds.Contains(id)) return false;
            var next = state.Copy();
            next.ownedIds.Add(id);
            next.revealed = false;
            Deal(next);
            return Commit(next);
        }

        public bool Reroll(int index) => Reroll(index, null);

        internal bool Reroll(int index, string guaranteedId)
        {
            if (!CanReroll(index)) return false;
            // Keep the outgoing card in the exclusions until its replacement has been picked.
            var pool = Available(state);
            if (guaranteedId != null && !pool.Contains(guaranteedId)) return false;
            var next = state.Copy();
            next.candidateIds[index] = guaranteedId ?? Draw(pool);
            next.rerolledSlots |= 1 << index;
            return Commit(next);
        }

        internal bool GrantCardsForTesting(IEnumerable<string> ids)
        {
            var next = state.Copy();
            bool changed = false;
            foreach (string id in ids)
            {
                if (!catalog.Contains(id)) return false;
                if (next.ownedIds.Contains(id)) continue;
                next.ownedIds.Add(id);
                changed = true;
            }
            if (!changed) return true;
            var pool = Available(next);
            for (int i = 0; i < next.candidateIds.Count && pool.Count > 0; i++)
                if (next.ownedIds.Contains(next.candidateIds[i])) next.candidateIds[i] = Draw(pool);
            next.candidateIds.RemoveAll(next.ownedIds.Contains);
            next.rerolledSlots &= (1 << next.candidateIds.Count) - 1;
            if (next.candidateIds.Count == 0) next.revealed = false;
            return Commit(next);
        }

        public bool Reset(bool resetStages = false)
        {
            var next = new TraitCardProgressData();
            if (!resetStages)
            {
                next.selectedStageId = state.selectedStageId;
                next.purchasedStageIds = new List<string>(state.purchasedStageIds);
            }
            Deal(next);
            return Commit(next);
        }

        private void Deal(TraitCardProgressData next)
        {
            next.candidateIds.Clear();
            next.rerolledSlots = 0;
            var pool = Available(next);
            while (pool.Count > 0 && next.candidateIds.Count < 3)
                next.candidateIds.Add(Draw(pool));
        }

        private List<string> Available(TraitCardProgressData draft)
        {
            var pool = new List<string>(catalog);
            pool.RemoveAll(draft.ownedIds.Contains);
            pool.RemoveAll(draft.candidateIds.Contains);
            return pool;
        }

        private string Draw(List<string> pool)
        {
            int total = 0;
            foreach (string id in pool) total = checked(total + drawWeight(id));
            int roll = NextIndex(total);
            int index = 0;
            while (roll >= drawWeight(pool[index])) roll -= drawWeight(pool[index++]);
            string result = pool[index];
            pool.RemoveAt(index);
            return result;
        }

        private int NextIndex(int count)
        {
            int index = randomIndex(count);
            if (index < 0 || index >= count) throw new InvalidOperationException("Invalid random index.");
            return index;
        }

        private bool Commit(TraitCardProgressData next)
        {
            if (!save(next.Copy())) return false;
            state = next;
            return true;
        }

        private static bool Unique(List<string> ids)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (string id in ids)
                if (string.IsNullOrWhiteSpace(id) || !seen.Add(id)) return false;
            return true;
        }
    }
}
