using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace CursorHunter.App
{
    /// <summary>One pre-authored, non-interactive quad covers the outgoing frame until the wave passes.</summary>
    [DisallowMultipleComponent]
    public sealed class StarWipe : Graphic
    {
        private enum WipeStyle { SimpleCasual, Starlight }

        [SerializeField] private WipeStyle style = WipeStyle.SimpleCasual;
        [SerializeField] private Material starlightMaterial;
        [SerializeField] private RenderTexture snapshot;
        [SerializeField, Min(.01f)] private float duration = .25f;
        private Action pending;
        private Vector2 click;
        private bool captured, showSnapshot;
        private float progress;
        public Vector2 Origin { get; private set; }
        public float Duration => duration;
        public override Texture mainTexture => showSnapshot ? snapshot : Texture2D.blackTexture;
        public override Material materialForRendering =>
            style == WipeStyle.Starlight && starlightMaterial != null ? starlightMaterial : base.materialForRendering;

        // Only an input-driven navigation needs a copy of the back buffer. Direct calls
        // (initialization, tools, tests) keep the synchronous screen API.
        internal void Navigate(Action navigate)
        {
            if (!gameObject.activeInHierarchy || Application.isBatchMode || snapshot == null ||
                !TryGetInput(out Vector2 point))
            {
                navigate();
                return;
            }

            // A rapid second click must not bake the first ring into the new snapshot.
            enabled = false;
            bool queued = pending != null;
            click = point;
            pending = navigate;
            if (!queued) CaptureAndNavigate();
        }

        private static bool TryGetInput(out Vector2 point)
        {
            var pointer = Pointer.current;
            if (pointer != null && pointer.press.wasReleasedThisFrame)
            {
                point = Normalize(pointer.position.ReadValue());
                return true;
            }

            point = new Vector2(.5f, .5f);
            var events = EventSystem.current;
            if (events == null || !(events.currentInputModule is InputSystemUIInputModule input)
                || input.submit?.action?.WasPressedThisFrame() != true) return false;
            if (events.currentSelectedGameObject != null)
            {
                point = Normalize(RectTransformUtility.WorldToScreenPoint(null, events.currentSelectedGameObject.transform.position));
            }
            return true;
        }

        private static Vector2 Normalize(Vector2 point) => new Vector2(
            Mathf.Clamp01(point.x / Mathf.Max(1, Screen.width)), Mathf.Clamp01(point.y / Mathf.Max(1, Screen.height)));

        private async void CaptureAndNavigate()
        {
            // Screen Space Overlay UI is only in the back buffer after all cameras and canvases render.
            await Awaitable.EndOfFrameAsync();
            if (this == null || pending == null) return;
            var navigate = pending;
            pending = null;
            // A failed GPU copy must never swallow a menu command.
            try { captured = gameObject.activeInHierarchy && Capture(); }
            catch (UnityException error) { Debug.LogWarning(error.Message, this); }
            try { navigate(); }
            finally { captured = false; }
        }

        private bool Capture()
        {
            if (Screen.width < 1 || Screen.height < 1 || Screen.width > SystemInfo.maxTextureSize ||
                Screen.height > SystemInfo.maxTextureSize) return false;
            // Unity copies the display pixels without rescaling. Keep the same texture asset,
            // changing its backing storage only when the display dimensions change.
            if (snapshot.width != Screen.width || snapshot.height != Screen.height)
            {
                snapshot.Release();
                snapshot.width = Screen.width;
                snapshot.height = Screen.height;
            }
            ScreenCapture.CaptureScreenshotIntoRenderTexture(snapshot);
            return snapshot.IsCreated();
        }

        // Only a successful change commits the wipe. Rejected entries do not flash.
        internal void Play()
        {
            if (!Application.isPlaying || !gameObject.activeInHierarchy) return;
            if (!captured) TryGetInput(out click);
            Origin = click;
            showSnapshot = captured;
            progress = 0f;
            enabled = true;
            SetMaterialDirty();
            SetVerticesDirty();
        }

        internal void Cancel()
        {
            pending = null;
            enabled = false;
        }

        private void Update()
        {
            if (!Application.isPlaying) return;
            float step = Time.unscaledDeltaTime;
            // The first frame can include an expensive activation of a previously hidden menu.
            if (progress == 0f) step = Mathf.Min(step, .025f);
            progress += step / duration;
            if (progress >= 1f) enabled = false;
            else SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var bounds = GetPixelAdjustedRect();
            var vertex = UIVertex.simpleVert;
            vertex.uv1 = new Vector4(Origin.x, Origin.y, progress, bounds.width / Mathf.Max(1f, bounds.height));
            vertex.uv2 = new Vector4(showSnapshot ? 1f : 0f, SystemInfo.graphicsUVStartsAtTop ? 1f : 0f, 0f, 0f);
            void Corner(float u, float v)
            {
                vertex.position = new Vector3(bounds.xMin + u * bounds.width, bounds.yMin + v * bounds.height);
                vertex.uv0 = new Vector4(u, v);
                mesh.AddVert(vertex);
            }
            Corner(0f, 0f);
            Corner(0f, 1f);
            Corner(1f, 1f);
            Corner(1f, 0f);
            mesh.AddTriangle(0, 1, 2);
            mesh.AddTriangle(2, 3, 0);
        }
    }
}
