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
        private const string Components = "Assets/DownLoadAssets/Casual_GUI/GUI Pro-SimpleCasual/ResourcesData/Sprites/Components/";
        private const string RoundedPath = Components + "Frame/Frame_Custom/ListFrame00_White.png";
        private const string CheckPath = Components + "Icon_PictoIcons/128/PictoIcon_Symbol_Check.Png";
        private static readonly Color Green = new Color32(184, 245, 138, 255);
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
                RectTransform card = Node("SettingsCard", menu, 0, 0, 1000, 920);
                Assign(controller, "settingsCard", card);

                var title = Text("Title", card, Caption("title"), 88, Gold, 0, 378, 680, 124);
                title.transform.localRotation = Quaternion.Euler(0, 0, 3);
                Assign(controller, "titleText", title);
                var mushroom = ImageAt("Mushroom", title.transform, Load<Sprite>(MushroomPath),
                    Color.white, 154, 8, 110, 110);
                mushroom.rectTransform.localRotation = Quaternion.Euler(0, 0, -13);
                Assign(controller, "mushroom", mushroom.rectTransform);

                Assign(controller, "music", Row(card, "Music", Caption("music"), 240));
                Assign(controller, "sound", Row(card, "Sound", Caption("sound"), 144));
                Assign(controller, "fullscreen", Row(card, "Fullscreen", Caption("fullscreen"), 48));
                Assign(controller, "resolution", Row(card, "Resolution", Caption("resolution"), -48, "1920 × 1080"));
                Assign(controller, "language", Row(card, "Language", Caption("language"), -144, Caption("language.name.ko")));

                var back = ActionButton(controller, card, "close", Caption("back"), -292, -410, 229, 48, Gold);
                var apply = ActionButton(controller, card, "apply", Caption("display.apply"), 0, -410, 229, 48, Muted);
                ActionButton(controller, card, "quit", Caption("quit"), 292, -410, 264, 48, Coral);
                var reset = ActionButton(controller, menu, "reset", Caption("reset"), -159, 57, 260, 30, Muted);
                reset.anchorMin = reset.anchorMax = new Vector2(1, 0);

                // Automatic navigation skips the checkbox because its center differs from the fields.
                var controls = card.GetComponentsInChildren<SettingsMenuRow>().Select(row => row.Control).ToArray();
                for (int i = 0; i < controls.Length; i++)
                    controls[i].navigation = new Navigation
                    {
                        mode = Navigation.Mode.Explicit,
                        selectOnUp = i > 0 ? controls[i - 1] : null,
                        selectOnDown = i + 1 < controls.Length ? controls[i + 1] : back.GetComponent<Button>()
                    };

                BuildDropdown(root, controller, apply, Caption);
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
            if (name == "Fullscreen")
            {
                var toggle = rect.gameObject.AddComponent<Toggle>();
                var border = FieldFrame("Checkbox", rect, -84, 62, 62, 10);
                float rightPadding = rect.rect.xMax - border.rectTransform.anchoredPosition.x - 48f;
                rect.GetComponent<Image>().raycastPadding = new Vector4(0, 0, rightPadding, 0);
                toggle.transition = Selectable.Transition.None;
                toggle.toggleTransition = Toggle.ToggleTransition.None;
                toggle.targetGraphic = border;
                toggle.graphic = ImageAt("Check", border.transform, Load<Sprite>(CheckPath), Green, 0, 0, 44, 44);
                toggle.isOn = true;
                Assign(serialized, "toggle", toggle);
                Assign(serialized, "border", border);
            }
            else if (option == null)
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
                var frame = FieldFrame(name + "Field", rect, 169, 568, 84, 14);
                var value = Text(name + "Value", frame.transform, option, 44, Color.white, -30, 0, 452, 76);
                value.alignment = TextAlignmentOptions.MidlineLeft;
                var arrow = Node("Expand", frame.transform, 234, 0, 36, 22);
                foreach (int side in new[] { -1, 1 })
                {
                    var line = Rounded(side < 0 ? "Downstroke" : "Upstroke", arrow, Muted,
                        side * 7.5f, 0, 24, 5, 2.5f);
                    line.rectTransform.localRotation = Quaternion.Euler(0, 0, side * 42f);
                }
                Assign(serialized, "field", MakeButton(frame, false));
                Assign(serialized, "border", frame);
                Assign(serialized, "chevron", arrow);
                Assign(serialized, "value", value);
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return row;
        }

        private static Image Rounded(string name, Transform parent, Color color,
            float x, float y, float width, float height, float radius)
        {
            var image = ImageAt(name, parent, Load<Sprite>(RoundedPath), color, x, y, width, height);
            image.type = Image.Type.Sliced;
            image.preserveAspect = false;
            image.pixelsPerUnitMultiplier = image.sprite.border.x / radius;
            return image;
        }

        private static Image FieldFrame(string name, Transform parent, float x, float width, float height, float radius)
        {
            var frame = Rounded(name, parent, SettingsMenuRow.BorderColor, x, 0, width, height, radius);
            var face = Rounded("Face", frame.transform, new Color32(20, 35, 48, 255),
                0, 0, width - 6, height - 6, radius - 3);
            Stretch(face.rectTransform);
            face.rectTransform.sizeDelta = new Vector2(-6, -6);
            return frame;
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

        private static void BuildDropdown(Transform root, SerializedObject controller, RectTransform footer,
            Func<string, string> caption)
        {
            var overlay = Node("Dropdown", root);
            Stretch(overlay);
            var shade = ImageAt("Backdrop", overlay, null, Color.clear);
            Stretch(shade.rectTransform);
            var backdrop = MakeButton(shade, false);
            backdrop.transition = Selectable.Transition.None;
            backdrop.navigation = new Navigation { mode = Navigation.Mode.None };
            var picker = overlay.gameObject.AddComponent<SettingsDropdown>();
            Assign(controller, "dropdown", picker);
            var view = new SerializedObject(picker);
            Assign(view, "backdrop", backdrop);
            Assign(view, "footer", footer);
            var panel = FieldFrame("List", overlay, -115, 568, 252, 14);
            panel.raycastTarget = true;
            panel.rectTransform.pivot = Vector2.up;
            panel.rectTransform.anchoredPosition = new Vector2(-115, -96);
            Assign(view, "panel", panel.rectTransform);

            var viewport = ImageAt("Viewport", panel.transform, null, Color.clear);
            Stretch(viewport.rectTransform);
            viewport.rectTransform.offsetMin = new Vector2(6, 6);
            viewport.rectTransform.offsetMax = new Vector2(-18, -6);
            viewport.raycastTarget = true;
            viewport.gameObject.AddComponent<RectMask2D>();
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            Assign(view, "scroll", scroll);
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 60;
            scroll.viewport = viewport.rectTransform;
            var content = Node("Options", viewport.transform);
            scroll.content = content;
            content.pivot = new Vector2(.5f, 1);
            content.anchorMin = Vector2.up;
            content.anchorMax = Vector2.one;

            var track = ImageAt("Track", panel.transform, null, new Color32(50, 73, 91, 255));
            track.rectTransform.anchorMin = Vector2.right;
            track.rectTransform.anchorMax = Vector2.one;
            track.rectTransform.sizeDelta = new Vector2(7, -26);
            track.rectTransform.anchoredPosition = new Vector2(-12, 0);
            track.raycastTarget = true;
            track.raycastPadding = new Vector4(-4, -6, -7, -6);
            var bar = track.gameObject.AddComponent<Scrollbar>();
            bar.navigation = new Navigation { mode = Navigation.Mode.None };
            var handle = Rounded("Handle", track.transform, Sky, 0, 0, 7, 30, 3.5f);
            Stretch(handle.rectTransform);
            bar.targetGraphic = handle;
            bar.handleRect = handle.rectTransform;
            bar.direction = Scrollbar.Direction.BottomToTop;
            scroll.verticalScrollbar = bar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;

            var row = Rounded("Option", content, Color.white, 0, -30, 544, 60, 8);
            row.rectTransform.anchorMin = row.rectTransform.anchorMax = new Vector2(.5f, 1);
            var button = MakeButton(row, false);
            Assign(view, "itemTemplate", button);
            var colors = button.colors;
            colors.fadeDuration = .08f;
            colors.normalColor = Color.clear;
            colors.highlightedColor = new Color32(54, 89, 125, 255);
            colors.selectedColor = new Color32(46, 75, 109, 255);
            colors.pressedColor = new Color32(37, 61, 92, 255);
            button.colors = colors;
            ImageAt("Selected", row.transform, Load<Sprite>(CheckPath), Green, -244, 0, 30, 30);
            Text("OptionSize", row.transform, "1920 × 1080", 32, Color.white, -105, 0, 220, 56)
                .alignment = TextAlignmentOptions.MidlineLeft;
            Text("OptionAspect", row.transform, "16:9", 24, Muted, 45, 0, 80, 52);
            Text("OptionCurrent", row.transform, caption("resolution.current"), 21, Sky, 176, 13, 156, 26)
                .alignment = TextAlignmentOptions.MidlineRight;
            Text("OptionRecommended", row.transform, caption("resolution.recommended"), 21, Green, 176, -13, 156, 26)
                .alignment = TextAlignmentOptions.MidlineRight;
            var option = Text("OptionLanguage", row.transform, caption("language.name.ko"), 34, Color.white,
                15, 0, 460, 56);
            option.alignment = TextAlignmentOptions.MidlineLeft;
            option.gameObject.SetActive(false);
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
