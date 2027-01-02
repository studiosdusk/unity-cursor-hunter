using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using static CursorHunter.Audio.SoundEffects;

namespace CursorHunter.Audio.Editor
{
    public sealed class SoundEffectsMonitorWindow : EditorWindow
    {
        private readonly List<CueStatistics> _rows = new List<CueStatistics>();
        private Vector2 _scroll;
        private int _active;
        private int _peak;
        private bool _requestedOnly;

        [MenuItem("Tools/Cursor Hunter/Audio/Sound Effects Monitor")]
        public static void Open()
        {
            GetWindow<SoundEffectsMonitorWindow>("효과음 모니터").minSize = new Vector2(500, 240);
        }

        // Unity calls this at 10 Hz while the window is open. Sample independently of GUI events.
        private void OnInspectorUpdate()
        {
            if (!EditorApplication.isPlaying)
            {
                if (_rows.Count == 0) return;
                _rows.Clear();
                _active = _peak = 0;
            }
            else
            {
                _active = GetStatistics(_rows);
                _peak = PeakVoices;
            }
            Repaint();
        }

        private void OnGUI()
        {
            bool playing = EditorApplication.isPlaying;
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                if (GUILayout.Button("효과음 카탈로그 선택", EditorStyles.toolbarButton))
                {
                    var catalog = Resources.Load<SoundCatalog>("Audio/SoundCatalog");
                    Selection.activeObject = catalog;
                    EditorGUIUtility.PingObject(catalog);
                }
                GUILayout.FlexibleSpace();
                _requestedOnly = GUILayout.Toggle(_requestedOnly, "요청한 효과음만", EditorStyles.toolbarButton);
                using (new EditorGUI.DisabledScope(!playing))
                    if (GUILayout.Button("통계 초기화", EditorStyles.toolbarButton))
                    {
                        ResetStatistics();
                        OnInspectorUpdate();
                    }
            }

            if (!playing)
            {
                EditorGUILayout.HelpBox("플레이 모드에서 효과음별 채널 점유와 재생 결과를 확인할 수 있습니다.", MessageType.Info);
                return;
            }

            EditorGUI.ProgressBar(EditorGUILayout.GetControlRect(false, 22f), (float)_active / VoiceCount,
                $"채널 점유  {_active} / {VoiceCount}     최대 점유  {_peak}");
            int requests = 0, played = 0, limit = 0, interval = 0, full = 0, displaced = 0;
            using var scroll = new EditorGUILayout.ScrollViewScope(_scroll);
            _scroll = scroll.scrollPosition;
            DrawRow(new GUIContent("효과음"), "점유", "공유 그룹", "요청", "재생", "한도 초과", "간격 제한", "채널 부족", "교체됨", true);
            foreach (var row in _rows)
            {
                requests += row.requests;
                played += row.played;
                limit += row.limitDrops;
                interval += row.intervalDrops;
                full += row.poolDrops;
                displaced += row.displaced;
                if (_requestedOnly && row.requests == 0 && row.active == 0) continue;

                bool shared = !string.IsNullOrEmpty(row.group);
                string occupancy = shared ? row.active.ToString() : $"{row.active} / {row.limit}";
                string group = shared ? $"{row.group}  {row.groupActive} / {row.limit}" : "—";
                var cue = new GUIContent(row.cue.ToString(), $"우선순위 {row.priority} · 최소 간격 {row.minPlayInterval:0.###}초");
                DrawRow(cue, occupancy, group, row.requests.ToString(), row.played.ToString(),
                    row.limitDrops.ToString(), row.intervalDrops.ToString(), row.poolDrops.ToString(), row.displaced.ToString());
            }
            DrawRow(new GUIContent("합계"), $"{_active} / {VoiceCount}", "", requests.ToString(), played.ToString(),
                limit.ToString(), interval.ToString(), full.ToString(), displaced.ToString(), true);
            EditorGUILayout.HelpBox("공유 그룹은 그룹 전체 점유와 한도를 표시합니다. 교체됨은 재생 도중 우선순위가 높은 소리에 채널을 넘긴 횟수입니다.", MessageType.None);
        }

        private static void DrawRow(GUIContent cue, string active, string group, string requests, string played,
            string limit, string interval, string full, string displaced, bool bold = false)
        {
            GUIStyle style = bold ? EditorStyles.boldLabel : EditorStyles.label;
            using var row = new EditorGUILayout.HorizontalScope();
            GUILayout.Label(cue, style, GUILayout.Width(142));
            GUILayout.Label(active, style, GUILayout.Width(52));
            GUILayout.Label(group, style, GUILayout.MinWidth(110));
            GUILayout.Label(requests, style, GUILayout.Width(55));
            GUILayout.Label(played, style, GUILayout.Width(55));
            GUILayout.Label(limit, style, GUILayout.Width(64));
            GUILayout.Label(interval, style, GUILayout.Width(64));
            GUILayout.Label(full, style, GUILayout.Width(64));
            GUILayout.Label(displaced, style, GUILayout.Width(56));
        }
    }
}
