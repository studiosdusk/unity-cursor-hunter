using UnityEditor;
using UnityEngine;

namespace CursorHunter.Audio.Editor
{
    [CustomPropertyDrawer(typeof(SoundCatalog.Entry))]
    public sealed class SoundCatalogEntryDrawer : PropertyDrawer
    {
        private static readonly string[] CommonFields =
        {
            nameof(SoundCatalog.Entry.cue),
            nameof(SoundCatalog.Entry.clip),
            nameof(SoundCatalog.Entry.volume),
            nameof(SoundCatalog.Entry.priority),
            nameof(SoundCatalog.Entry.concurrencyGroup)
        };

        private static float RowHeight => EditorGUIUtility.singleLineHeight + EditorGUIUtility.standardVerticalSpacing;

        private static SoundConcurrencyGroup Group(SerializedProperty entry) =>
            entry.FindPropertyRelative(nameof(SoundCatalog.Entry.concurrencyGroup)).objectReferenceValue as SoundConcurrencyGroup;

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            if (!property.isExpanded) return EditorGUIUtility.singleLineHeight;
            int detailRows = CommonFields.Length + (Group(property) != null ? 1 : 2);
            return EditorGUIUtility.singleLineHeight + detailRows * RowHeight;
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            var cue = property.FindPropertyRelative(nameof(SoundCatalog.Entry.cue));
            if (!cue.hasMultipleDifferentValues) label = new GUIContent(((SoundCue)cue.intValue).ToString());
            using var scope = new EditorGUI.PropertyScope(position, label, property);
            position.height = EditorGUIUtility.singleLineHeight;
            property.isExpanded = EditorGUI.Foldout(position, property.isExpanded, scope.content, true);
            if (!property.isExpanded) return;

            using var indent = new EditorGUI.IndentLevelScope();
            foreach (string field in CommonFields)
            {
                position.y += RowHeight;
                EditorGUI.PropertyField(position, property.FindPropertyRelative(field));
            }

            position.y += RowHeight;
            var group = Group(property);
            if (group != null)
            {
                EditorGUI.LabelField(position,
                    $"그룹 적용 · 최대 {group.maxConcurrentVoices}개 · 최소 {group.minPlayInterval:0.###}초 (그룹 에셋에서 수정)",
                    EditorStyles.miniLabel);
                return;
            }

            EditorGUI.PropertyField(position, property.FindPropertyRelative(nameof(SoundCatalog.Entry.maxConcurrentVoices)));
            position.y += RowHeight;
            EditorGUI.PropertyField(position, property.FindPropertyRelative(nameof(SoundCatalog.Entry.minPlayInterval)));
        }
    }
}
