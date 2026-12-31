using System.Collections.Generic;
using UnityEngine;

namespace CursorHunter.Combat
{
    /// <summary>
    /// Trigger circle of one trait flame zone. It only remembers which monsters are touching it;
    /// the combat controller applies the damage on the combat clock.
    /// </summary>
    public sealed class TraitFlameZone : MonoBehaviour
    {
        private readonly Dictionary<Collider2D, MonsterCombatTarget> _contacts =
            new Dictionary<Collider2D, MonsterCombatTarget>();
        private LayerMask _targetLayers;

        public int ContactCount => _contacts.Count;

        internal void Setup(float radius, LayerMask targetLayers)
        {
            _targetLayers = targetLayers;
            // Monsters have colliders without a Rigidbody2D and move by transform, so the zone owns
            // the body and asks for contacts with those static colliders.
            Rigidbody2D body = gameObject.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Kinematic;
            body.useFullKinematicContacts = true;
            body.sleepMode = RigidbodySleepMode2D.NeverSleep;
            CircleCollider2D circle = gameObject.AddComponent<CircleCollider2D>();
            circle.isTrigger = true;
            circle.radius = radius;
        }

        /// <summary>Appends the touching monsters; one with several colliders can appear twice.</summary>
        internal void CollectTargets(List<MonsterCombatTarget> results)
        {
            foreach (MonsterCombatTarget target in _contacts.Values)
                if (target != null) results.Add(target);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if ((_targetLayers.value & (1 << other.gameObject.layer)) == 0) return;
            MonsterCombatTarget target = other.GetComponentInParent<MonsterCombatTarget>();
            if (target != null && !target.IsTraitBomb) _contacts[other] = target;
        }

        private void OnTriggerExit2D(Collider2D other) => _contacts.Remove(other);
    }
}
