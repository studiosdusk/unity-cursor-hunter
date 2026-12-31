namespace CursorHunter.Contracts
{
    /// <summary>Equipped pet's base values for one run, before combat modifiers.</summary>
    public readonly struct PetCombatSnapshot
    {
        public PetCombatSnapshot(
            string petId,
            int damage,
            float attackInterval,
            int targetCount,
            float moveSpeed,
            float attackRange,
            float detectionRadius,
            float hitRangeMultiplier,
            float approachRatio,
            float impactDelay,
            float attackDuration,
            bool teleports)
        {
            PetId = petId ?? string.Empty;
            Damage = damage;
            AttackInterval = attackInterval;
            TargetCount = targetCount;
            MoveSpeed = moveSpeed;
            AttackRange = attackRange;
            DetectionRadius = detectionRadius;
            HitRangeMultiplier = hitRangeMultiplier;
            ApproachRatio = approachRatio;
            ImpactDelay = impactDelay;
            AttackDuration = attackDuration;
            Teleports = teleports;
        }

        public string PetId { get; }
        public int Damage { get; }
        public float AttackInterval { get; }
        public int TargetCount { get; }
        public float MoveSpeed { get; }
        public float AttackRange { get; }
        public float DetectionRadius { get; }
        public float HitRangeMultiplier { get; }
        public float ApproachRatio { get; }
        public float ImpactDelay { get; }
        public float AttackDuration { get; }
        public bool Teleports { get; }

        public bool IsValid =>
            !string.IsNullOrWhiteSpace(PetId) &&
            Damage > 0 && TargetCount > 0 &&
            IsFinite(AttackInterval) && AttackInterval >= (Teleports ? .1f : .4f) &&
            IsFinite(MoveSpeed) && MoveSpeed > 0f &&
            IsFinite(AttackRange) && AttackRange > 0f &&
            IsFinite(DetectionRadius) && DetectionRadius > 0f &&
            IsFinite(HitRangeMultiplier) && HitRangeMultiplier >= 1f &&
            ApproachRatio > 0f && ApproachRatio <= 1f &&
            IsFinite(AttackDuration) && ImpactDelay >= 0f &&
            ImpactDelay <= AttackDuration && ImpactDelay < AttackInterval;

        private static bool IsFinite(float value) =>
            !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
