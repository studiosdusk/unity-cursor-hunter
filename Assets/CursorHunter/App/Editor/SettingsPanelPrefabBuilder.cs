using System;
using System.Linq;
using CursorHunter.Data;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CursorHunter.App.Editor
{
    /// <summary>Build the menu in the editor so that scene instances keep an editable prefab.</summary>
    public static class SettingsPanelPrefabBuilder
    {
        internal const string PrefabPath = "Assets/CursorHunter/App/Prefabs/SettingsPanel.prefab";
        private const string MainScenePath = "Assets/CursorHunter/App/Scenes/Main.unity";
        private const string BackdropPath = "Assets/CursorHunter/Progression/Prefabs/ProgressionUiBackdrop.prefab";
        private const string MushroomPath = "Assets/DownLoadAssets/MonsterAsset/2D Minimal-EnemyMonster/EnemyMonster 2/ResourcesData/Sprites/Walker/Walker_Mushroom/Body.png";
        private const string PopupPath = "Assets/DownLoadAssets/Casual_GUI/GUI Pro-SimpleCasual/ResourcesData/Sprites/Components/Popup/Popup_Demo_Dark/Popup03_Frame1.png";
        private const string IconRoot = "Assets/DownLoadAssets/IconPack/2D Minimal-IconPack/Icons/512/";
        private static readonly Color Gold = new Color32(255, 194, 82, 255);
        private static readonly Color Sky = new Color32(120, 199, 242, 255);
        private static readonly Color Muted = new Color32(197, 215, 236, 255);
        private static readonly Color Coral = new Color32(255, 160, 135, 255);

        [MenuItem("Tools/Cursor Hunter/Build Settings Screen")]
        public static void BuildSettingsScreen()
        {
            BuildPrefab();
            BindPrefabToMainScene();
        }

        public static void BuildPrefab()
        {
            var preview = SettingsTextWorkbook.ReadValidated(SettingsTextWorkbook.Path)
                .ToDictionary(row => row.Key, row => row.Values[CursorHunter.Data.GameLanguages.Default]);
            string Caption(string key) => preview["settings." + key];

            RectTransform root = Node("SettingsPanel", null);
            try
            {
                Stretch(root);
                var controller = new SerializedObject(root.gameObject.AddComponent<SettingsPanelController>());
                var backdrop = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(BackdropPath), root);
                Stretch((RectTransform)backdrop.transform);
                var shade = ImageAt("Shade", root, null, new Color32(4, 15, 33, 128));
                Stretch(shade.rectTransform);
                shade.raycastTarget = true;

                RectTransform menu = Node("Menu", root);
                Stretch(menu);
                Assign(controller, "menu", menu.gameObject.AddComponent<CanvasGroup>());
                RectTransform card = Node("SettingsCard", menu, 0, 0, 1000, 840);
                Assign(controller, "settingsCard", card);

                var title = Text("Title", card, Caption("title"), 88, Gold, 0, 345, 680, 124);
                title.transform.localRotation = Quaternion.Euler(0, 0, 3);
                Assign(controller, "titleText", title);
                var mushroom = ImageAt("Mushroom", title.transform, Load<Sprite>(MushroomPath),
                    Color.white, 154, 8, 110, 110);
                mushroom.rectTransform.localRotation = Quaternion.Euler(0, 0, -13);
                Assign(controller, "mushroom", mushroom.rectTransform);

                Assign(controller, "music", Row(card, "Music", Caption("music"), 209));
                Assign(controller, "sound", Row(card, "Sound", Caption("sound"), 107));
                Assign(controller, "fullscreen", Row(card, "Fullscreen", Caption("display.mode"), 5, Caption("fullscreen")));
                Assign(controller, "resolution", Row(card, "Resolution", Caption("resolution"), -97, "1920 × 1080"));
                Assign(controller, "language", Row(card, "Language", Caption("language"), -199, Caption("language.name.ko")));

                ActionButton(controller, card, "close", Caption("back"), -292, -345, 229, 48, Gold);
                ActionButton(controller, card, "apply", Caption("display.apply"), 0, -345, 229, 48, Muted);
                ActionButton(controller, card, "quit", Caption("quit"), 292, -345, 264, 48, Coral);
                var reset = ActionButton(controller, menu, "reset", Caption("reset"), -159, 57, 260, 30, Muted);
                reset.anchorMin = reset.anchorMax = new Vector2(1, 0);

                BuildResolutionPicker(root, controller, Caption);
                BuildConfirmation(root, controller, Caption);
                controller.ApplyModifiedPropertiesWithoutUndo();
                if (PrefabUtility.SaveAsPrefabAsset(root.gameObject, PrefabPath) == null)
                    throw new InvalidOperationException("Could not save " + PrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(root.gameObject);
            }
        }

        private static SettingsMenuRow Row(Transform card, string name, string caption, float y, string option = null)
        {
            var rect = Node(name + "Row", card, 0, y, 952, 96);
            rect.gameObject.AddComponent<Image>().color = Color.clear;
            var row = rect.gameObject.AddComponent<SettingsMenuRow>();
            var serialized = new SerializedObject(row);
            var label = Text(name + "Label", rect, caption, 46, Color.white, -462, 0, 312, 74);
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.rectTransform.pivot = new Vector2(0, 0.5f);
            Assign(serialized, "label", label);
            if (option == null)
            {
                var track = Node(name + "VolumeSlider", rect, 95, 0, 420, 82);
                var slider = track.gameObject.AddComponent<Slider>();
                slider.transition = Selectable.Transition.None;
                var bar = track.gameObject.AddComponent<SettingsVolumeBar>();
                bar.color = Sky;
                slider.targetGraphic = bar;
                // Slider uses the parent of fillRect for pointer-to-value conversion.
                slider.fillRect = Node("Range", track);
                slider.value = 1;
                Assign(serialized, "slider", slider);
                var percent = Text(name + "Value", rect, "100%", 40, Sky, 387, 0, 130, 72);
                percent.alignment = TextAlignmentOptions.MidlineRight;
                Assign(serialized, "value", percent);
            }
            else
            {
                var value = Text(name + "Value", rect, option, 44, Color.white, 168, 0, 380, 80);
                Assign(serialized, "value", value);
                bool dropdown = name == "Resolution";
                Assign(serialized, "cycle", MakeButton(value, dropdown));
                if (dropdown)
                {
                    value.rectTransform.sizeDelta = new Vector2(540, 82);
                    var arrow = ImageAt("Expand", value.transform, Load<Sprite>(IconRoot + "UI_Common_Arrow_04_Yellow_Right.png"),
                        Color.white, 240, 0, 50, 50);
                    arrow.rectTransform.localRotation = Quaternion.Euler(0, 0, -90);
                }
                else
                {
                    Assign(serialized, "previous", Arrow(rect, "Left", -72));
                    Assign(serialized, "next", Arrow(rect, "Right", 408));
                }
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return row;
        }

        private static Button Arrow(Transform parent, string direction, float x)
        {
            var arrow = ImageAt(direction, parent, Load<Sprite>(IconRoot + "UI_Common_Arrow_04_Yellow_" +
                direction + ".png"), Color.white, x, 0, 50, 50);
            arrow.raycastPadding = new Vector4(-18, -16, -18, -16);
            return MakeButton(arrow, true);
        }

        private static Button MakeButton(Graphic target, bool hover)
        {
            target.raycastTarget = true;
            var button = target.gameObject.AddComponent<Button>();
            button.targetGraphic = target;
            ColorBlock colors = button.colors;
            colors.disabledColor = Color.white;
            colors.highlightedColor = Color.white;
            colors.pressedColor = new Color(0.75f, 0.82f, 0.92f);
            colors.selectedColor = Color.white;
            colors.fadeDuration = 0.075f;
            button.colors = colors;
            if (hover) button.gameObject.AddComponent<MenuButtonHoverScale>();
            return button;
        }

        private static RectTransform ActionButton(SerializedObject controller, Transform parent, string key,
            string caption, float x, float y, float width, float size, Color color)
        {
            var name = char.ToUpperInvariant(key[0]) + key.Substring(1);
            var label = Text(name + "Button", parent, caption, size, color, x, y, width, 82);
            Assign(controller, key + "ButtonText", label);
            Assign(controller, key + "Button", MakeButton(label, key != "apply"));
            return label.rectTransform;
        }

        private static void BuildResolutionPicker(Transform root, SerializedObject controller, Func<string, string> caption)
        {
            var overlay = Node("ResolutionPicker", root);
            Stretch(overlay);
            var shade = ImageAt("Backdrop", overlay, null, new Color32(3, 10, 21, 120));
            Stretch(shade.rectTransform);
            var backdrop = MakeButton(shade, false);
            backdrop.transition = Selectable.Transition.None;
            backdrop.navigation = new Navigation { mode = Navigation.Mode.None };
            var picker = overlay.gameObject.AddComponent<ResolutionPicker>();
            Assign(controller, "resolutionPicker", picker);
            var view = new SerializedObject(picker);
            Assign(view, "backdrop", backdrop);
            var card = ImageAt("ResolutionCard", overlay, Load<Sprite>(PopupPath), Color.white, 0, 0, 940, 730);
            card.type = Image.Type.Sliced;
            card.raycastTarget = true;
            Assign(view, "panel", card.rectTransform);
            Assign(controller, "resolutionTitle", Text("ResolutionTitle", card.transform, caption("resolution.choose"),
                51, Gold, 0, 292, 790, 86));
            var back = Text("ResolutionBack", card.transform, caption("back"), 41, Gold, 0, -293, 260, 80);
            Assign(controller, "resolutionBack", back);
            Assign(view, "back", MakeButton(back, true));

            var viewport = ImageAt("Viewport", card.transform, null, Color.clear, -10, 0, 844, 468);
            viewport.raycastTarget = true;
            viewport.gameObject.AddComponent<RectMask2D>();
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            Assign(view, "scroll", scroll);
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 64;
            scroll.viewport = viewport.rectTransform;
            var content = Node("Options", viewport.transform);
            scroll.content = content;
            content.pivot = new Vector2(.5f, 1);
            content.anchorMin = Vector2.up;
            content.anchorMax = Vector2.one;

            var track = ImageAt("Track", card.transform, null, new Color32(14, 26, 43, 200), 426, 0, 12, 456);
            track.raycastTarget = true;
            var bar = track.gameObject.AddComponent<Scrollbar>();
            bar.navigation = new Navigation { mode = Navigation.Mode.None };
            var handle = ImageAt("Handle", track.transform, null, Sky);
            handle.raycastTarget = true;
            Stretch(handle.rectTransform);
            bar.targetGraphic = handle;
            bar.handleRect = handle.rectTransform;
            bar.direction = Scrollbar.Direction.BottomToTop;
            scroll.verticalScrollbar = bar;

            var row = ImageAt("ResolutionOption", content,
                Load<Sprite>("Assets/DownLoadAssets/Casual_GUI/GUI Pro-SimpleCasual/ResourcesData/Sprites/Components/Frame/Frame_Custom/ListFrame00_White.png"),
                Color.white, 0, -39, 840, 72);
            row.rectTransform.anchorMin = row.rectTransform.anchorMax = new Vector2(.5f, 1);
            row.type = Image.Type.Sliced;
            row.pixelsPerUnitMultiplier = 3f;
            var button = MakeButton(row, false);
            Assign(view, "itemTemplate", button);
            var colors = button.colors;
            colors.fadeDuration = .08f;
            colors.normalColor = new Color32(22, 38, 57, 220);
            colors.highlightedColor = new Color32(54, 89, 125, 255);
            colors.selectedColor = new Color32(46, 75, 109, 255);
            colors.pressedColor = new Color32(37, 61, 92, 255);
            button.colors = colors;
            ImageAt("Selected", row.transform, Load<Sprite>(IconRoot + "UI_Common_Check_01_Green.png"),
                Color.white, -375, 0, 44, 44);
            Text("OptionSize", row.transform, "1920 × 1080", 36, Color.white, -202, 0, 290, 65);
            Text("OptionAspect", row.transform, "16:9", 27, Muted, 14, 0, 120, 60);
            Text("OptionCurrent", row.transform, caption("resolution.current"), 26, Sky, 135, 0, 116, 60);
            Text("OptionRecommended", row.transform, caption("resolution.recommended"), 26,
                new Color32(184, 245, 138, 255), 300, 0, 208, 60);
            row.gameObject.SetActive(false);
            view.ApplyModifiedPropertiesWithoutUndo();
            overlay.gameObject.SetActive(false);
        }

        private static void BuildConfirmation(Transform root, SerializedObject controller, Func<string, string> caption)
        {
            var overlay = ImageAt("ConfirmationRoot", root, null, new Color32(3, 10, 21, 190));
            overlay.raycastTarget = true;
            Stretch(overlay.rectTransform);
            var card = ImageAt("ConfirmationCard", overlay.transform, Load<Sprite>(PopupPath), Color.white,
                0, 0, 812, 420);
            card.type = Image.Type.Sliced;
            var warning = ImageAt("WarningIcon", card.transform,
                Load<Sprite>(IconRoot + "UI_Common_Warning_01_Red.png"), Color.white, -312, 121, 65, 65);
            Assign(controller, "confirmationRoot", overlay.gameObject);
            Assign(controller, "confirmationWarningIcon", warning.gameObject);
            Assign(controller, "confirmationTitleText", Text("ConfirmationTitle", card.transform,
                caption("quit.confirm_title"), 51, Gold, 0, 120, 540, 78));
            var body = Text("ConfirmationBody", card.transform, caption("quit.confirm_body"), 35, Color.white,
                0, 0, 700, 140);
            body.textWrappingMode = TextWrappingModes.Normal;
            Assign(controller, "confirmationBodyText", body);
            ActionButton(controller, card.transform, "confirmationCancel", caption("confirm.cancel"), -172, -131, 270, 41, Muted);
            ActionButton(controller, card.transform, "confirmationConfirm", caption("confirm.quit"), 172, -131, 270, 41, Gold);
            foreach (RectTransform child in card.transform)
                if (child != body.rectTransform) AnchorPromptElement(child);
            overlay.gameObject.SetActive(false);
        }

        // The card grows around the body. Titles and actions follow its top and bottom edges.
        internal static void AnchorPromptElement(RectTransform child)
        {
            var pos = child.anchoredPosition;
            float height = ((RectTransform)child.parent).rect.height;
            float edge = pos.y > 0 ? 1 : 0;
            child.anchorMin = child.anchorMax = new Vector2(0.5f, edge);
            child.anchoredPosition = new Vector2(pos.x, pos.y - (edge - .5f) * height);
        }

        private static TMP_Text Text(string name, Transform parent, string caption, float size,
            Color color, float x, float y, float width, float height)
        {
            var text = Node(name, parent, x, y, width, height).gameObject.AddComponent<TextMeshProUGUI>();
            LocalizedTypography.ApplyKoreanTheme(text);
            text.text = caption;
            text.color = color;
            text.alignment = TextAlignmentOptions.Midline;
            text.fontSize = size;
            text.enableAutoSizing = true;
            text.fontSizeMin = size * 0.9f;
            text.fontSizeMax = size;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.raycastTarget = false;
            return text;
        }

        private static Image ImageAt(string name, Transform parent, Sprite sprite, Color color,
            float x = 0, float y = 0, float width = 0, float height = 0)
        {
            var image = Node(name, parent, x, y, width, height).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.preserveAspect = sprite != null;
            image.raycastTarget = false;
            return image;
        }

        private static RectTransform Node(string name, Transform parent, float x = 0, float y = 0,
            float width = 0, float height = 0)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.gameObject.layer = 5;
            rect.SetParent(parent, false);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static T Load<T>(string path) where T : Object =>
            AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new InvalidOperationException("Missing " + path);

        private static void Assign(SerializedObject target, string field, Object value) =>
            target.FindProperty(field).objectReferenceValue = value;

        private static void BindPrefabToMainScene()
        {
            if (SceneManager.GetActiveScene().path != MainScenePath)
                EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);

            var scene = SceneManager.GetActiveScene();
            Transform canvas = FindByName(scene, "UICanvas").transform;
            var appRoot = Object.FindFirstObjectByType<AppUiRootController>(FindObjectsInactive.Include);
            var settingsButton = FindByName(scene, "SettingButton").GetComponent<Button>();
            var existing = canvas.Find("SettingsPanel_Root");
            var instance = existing != null ? existing.gameObject :
                (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(PrefabPath), canvas);
            instance.name = "SettingsPanel_Root";
            Stretch((RectTransform)instance.transform);
            instance.SetActive(false);
            if (settingsButton.GetComponent<MenuButtonHoverScale>() == null)
                settingsButton.gameObject.AddComponent<MenuButtonHoverScale>();
            settingsButton.onClick = new Button.ButtonClickedEvent();
            UnityEventTools.AddPersistentListener(settingsButton.onClick, appRoot.ShowSettings);
            PrefabUtility.RecordPrefabInstancePropertyModifications(instance);

            var serialized = new SerializedObject(appRoot);
            var bindings = serialized.FindProperty("screenBindings");
            int index = 0;
            while (index < bindings.arraySize && bindings.GetArrayElementAtIndex(index)
                .FindPropertyRelative("screenId").intValue != (int)UiScreenId.Settings) index++;
            if (index == bindings.arraySize) bindings.arraySize++;
            SerializedProperty binding = bindings.GetArrayElementAtIndex(index);
            binding.FindPropertyRelative("screenId").intValue = (int)UiScreenId.Settings;
            binding.FindPropertyRelative("root").objectReferenceValue = instance;
            binding.FindPropertyRelative("additionalRoots").arraySize = 0;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static GameObject FindByName(Scene scene, string name)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
                    if (child.name == name) return child.gameObject;
            throw new InvalidOperationException("Missing " + name + " in Main");
        }
    }
}
