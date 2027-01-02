using Spine.Unity;
using UnityEngine;

namespace CursorHunter.Combat
{
    // Keep the Spine visual below the standard raid root so movement, hit testing and rewards stay shared.
    public sealed class DragonRaidVisual : MonoBehaviour
    {
        [SerializeField] private SkeletonDataAsset dragon;
        private MeshRenderer mesh;
        private Camera view;
        private static readonly Color BossTint = new Color(.53f, .52f, .72f);
        private const float HitSeconds = .22f;
        private Spine.Skeleton skeleton;
        private Color cursorTint = Color.white;
        private Transform body;
        private Vector3 restScale;
        private CombatRunController hitClock;
        private float hitStartedAt;

        private void Awake()
        {
            var model = SkeletonAnimation.NewSkeletonAnimationGameObject(dragon);
            var rig = model.skeletonRenderer;
            rig.transform.SetParent(transform, false);
            rig.transform.localScale = Vector3.one * (1.36f / Mathf.Max(.1f, dragon.GetSkeletonData(false).Height * dragon.scale));
            skeleton = rig.Skeleton;
            skeleton.SetColor(BossTint);
            body = rig.transform;
            restScale = body.localScale;
            model.skeletonAnimation.AnimationState.SetAnimation(0, "Idle", true);
            mesh = rig.GetComponent<MeshRenderer>();
            view = Camera.main;
        }

        // The pet rig has no Hit clip. Recoil only the visual, never the collider.
        internal void PlayHit(CombatRunController clock)
        {
            if (defeated || clock == null || hitClock != null) return;
            hitClock = clock;
            hitStartedAt = clock.ElapsedSeconds;
            SetRecoil(1f);
        }

        internal void SetCursorTint(Color tint)
        {
            cursorTint = tint;
            if (skeleton != null && hitClock == null) skeleton.SetColor(BossTint * cursorTint);
        }

        private void SetRecoil(float strength)
        {
            body.localRotation = Quaternion.Euler(0f, 0f, -9f * strength);
            body.localScale = Vector3.Scale(restScale,
                new Vector3(1f + .09f * strength, 1f - .14f * strength, 1f));
            skeleton.SetColor(Color.Lerp(BossTint * cursorTint, Color.white, .55f * strength));
        }

        public const float DeathSeconds = .72f;
        public float DeathProgress { get; private set; }
        private bool defeated;
        private Vector3 original;
        public void PlayDefeat()
        {
            hitClock = null;
            SetRecoil(0f);
            original = transform.localScale;
            defeated = true;
        }

        private void LateUpdate()
        {
            if (defeated)
            {
                DeathProgress = Mathf.Min(1f, DeathProgress + Time.unscaledDeltaTime / DeathSeconds);
                transform.localScale = original * (1f - DeathProgress * DeathProgress);
                transform.localRotation = Quaternion.Euler(0, 0, -24f * DeathProgress);
            }
            else if (hitClock != null)
            {
                float progress = Mathf.Clamp01((hitClock.ElapsedSeconds - hitStartedAt) / HitSeconds);
                SetRecoil((1f - progress) * Mathf.Cos(progress * Mathf.PI));
                if (progress >= 1f) hitClock = null;
            }
            if (view != null && mesh != null)
                mesh.sortingOrder = ViewportVisualSorting.OrderAt(view, transform.position);
        }
    }
}
