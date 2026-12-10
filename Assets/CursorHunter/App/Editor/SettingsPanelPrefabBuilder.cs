using System;
using CursorHunter.App;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CursorHunter.App.Editor
{
    /// <summary>Builds the app-owned settings screen from the project's UI and icon packs.</summary>
    public static class SettingsPanelPrefabBuilder
    {
        private const string PrefabPath = "Assets/CursorHunter/App/Prefabs/SettingsPanel.prefab";
        private const string MainScenePath = "Assets/CursorHunter/App/Scenes/Main.unity";
        private const string PopupPath = "Assets/DownLoadAssets/Casual_GUI/GUI Pro-SimpleCasual/ResourcesData/Sprites/Components/Popup/Popup_Demo_Dark/Popup03_Frame1.png";
        private const string SliderPath = "Assets/DownLoadAssets/Casual_GUI/GUI Pro-SimpleCasual/ResourcesData/Sprites/Components/Slider/Slider_Demo_Dark/Slider15_Frame.png";
        private const string BlueButtonPath = "Assets/DownLoadAssets/Casual_GUI/GUI Pro-SimpleCasual/ResourcesData/Sprites/Components/Button/Button_Demo_Common/Btn_Rectangle00_n_Blue.png";
        private const string RedButtonPath = "Assets/DownLoadAssets/Casual_GUI/GUI Pro-SimpleCasual/ResourcesData/Sprites/Components/Button/Button_Demo_Common/Btn_Rectangle00_n_Red.png";
        private const string DarkButtonPath = "Assets/DownLoadAssets/Casual_GUI/GUI Pro-SimpleCasual/ResourcesData/Sprites/Components/Button/Button_Demo_Dark/Btn_MenuButton_Rectangle00_n.png";
        private const string CircleButtonPath = "Assets/DownLoadAssets/Casual_GUI/GUI Pro-SimpleCasual/ResourcesData/Sprites/Components/Button/Button_Demo_Dark/Btn_IconButton_Circle_90.png";
        private const string SettingsFontPath = "Assets/CursorHunter/Data/Resources/GameData/KoreanNotoBold.asset";
        private const string IconRoot = "Assets/DownLoadAssets/IconPack/2D Minimal-IconPack/Icons/512/";
        private static TMP_FontAsset _settingsFont;

        private static readonly Color32 White = new Color32(244, 247, 252, 255);
        private static readonly Color32 Muted = new Color32(173, 190, 211, 255);
        private static readonly Color32 RowBlue = new Color32(112, 132, 158, 255);
        private static readonly Color32 AccentBlue = new Color32(87, 151, 245, 255);
        private const float SettingsCardScale = 0.88f;

        [MenuItem("Tools/Cursor Hunter/Build Settings Screen")]
        public static void BuildSettingsScreen()
        {
            Sprite panelSprite = LoadSprite(PopupPath);
            Sprite sliderSprite = LoadSprite(SliderPath);
            Sprite blueButtonSprite = LoadSprite(BlueButtonPath);
            Sprite redButtonSprite = LoadSprite(RedButtonPath);
            Sprite darkButtonSprite = LoadSprite(DarkButtonPath);
            Sprite circleButtonSprite = LoadSprite(CircleButtonPath);
            _settingsFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(SettingsFontPath);
            Sprite gearIcon = LoadIcon("UI_System_Setting_01.png");
            Sprite musicIcon = LoadIcon("Misc_Note_01_Blue.png");
            Sprite soundIcon = LoadIcon("UI_System_Sound_On_01.png");
            Sprite fullscreenIcon = LoadIcon("UI_System_Setting_02.png");
            Sprite languageIcon = LoadIcon("Item_Flag_02_Blue.png");
            Sprite resetIcon = LoadIcon("Prop_TrashBin_01.png");
            Sprite warningIcon = LoadIcon("UI_Common_Warning_01_Red.png");
            Sprite closeIcon = LoadIcon("UI_Common_Close_01_Red.png");
            Sprite checkIcon = LoadIcon("UI_Common_Check_01_Green.png");
            Sprite offIcon = LoadIcon("UI_Common_Close_01_Red.png");
            Sprite dropdownArrowIcon = LoadIcon("UI_Common_Arrow_04_Blue_Down.png");

            if (panelSprite == null || sliderSprite == null || blueButtonSprite == null ||
                redButtonSprite == null || darkButtonSprite == null || gearIcon == null ||
                musicIcon == null || soundIcon == null || _settingsFont == null ||
                fullscreenIcon == null || languageIcon == null || resetIcon == null ||
                warningIcon == null || closeIcon == null || checkIcon == null)
            {
                Debug.LogError("Settings screen could not be built because a source UI or icon sprite is missing.");
                return;
            }

            GameObject prefabRoot = BuildPrefabRoot(
                panelSprite, sliderSprite, blueButtonSprite, redButtonSprite, darkButtonSprite,
                circleButtonSprite, gearIcon, musicIcon, soundIcon,
                fullscreenIcon, languageIcon, resetIcon, warningIcon, closeIcon,
                checkIcon, offIcon, dropdownArrowIcon);

            PrefabUtility.SaveAsPrefabAsset(prefabRoot, PrefabPath);
            UnityEngine.Object.DestroyImmediate(prefabRoot);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            if (!BindPrefabToMainScene()) return;
            Debug.Log("Built and connected the app-owned settings screen: " + PrefabPath);
        }

        private static GameObject BuildPrefabRoot(
            Sprite panelSprite, Sprite sliderSprite, Sprite blueButtonSprite, Sprite redButtonSprite,
            Sprite darkButtonSprite, Sprite circleButtonSprite, Sprite gearIcon, Sprite musicIcon,
            Sprite soundIcon, Sprite fullscreenIcon, Sprite languageIcon, Sprite resetIcon,
            Sprite warningIcon, Sprite closeIcon, Sprite checkIcon, Sprite offIcon, Sprite dropdownArrowIcon)
        {
            GameObject root = CreateNode("SettingsPanel", null, Vector2.zero, Vector2.zero);
            Stretch(root.GetComponent<RectTransform>());
            Image overlay = root.AddComponent<Image>();
            overlay.color = new Color32(3, 10, 19, 160);
            overlay.raycastTarget = true;
            SettingsPanelController controller = root.AddComponent<SettingsPanelController>();

            Image panelImage;
            GameObject panel = CreateImageNode("SettingsCard", root.transform, panelSprite, Color.white,
                Vector2.zero, new Vector2(1080f, 840f), true, out panelImage);
            panel.transform.localScale = Vector3.one * SettingsCardScale;
            panelImage.raycastTarget = true;

            CreateIcon("SettingsIcon", panel.transform, gearIcon,
                new Vector2(-462f, 358f), new Vector2(44f, 44f));
            TMP_Text title = CreateText("Title", panel.transform, "설정", 32f, White,
                new Vector2(-230f, 358f), new Vector2(300f, 52f), TextAlignmentOptions.MidlineLeft, true);
            AddCloseButton(panel.transform, darkButtonSprite, circleButtonSprite, closeIcon, out Button closeButton);
            CreateImageNode("HeaderDivider", panel.transform, null, new Color32(91, 115, 151, 255),
                new Vector2(0f, 310f), new Vector2(940f, 2f), false, out _);

            CreateIcon("MusicIcon", panel.transform, musicIcon,
                new Vector2(-432f, 214f), new Vector2(50f, 50f));
            TMP_Text musicLabel = CreateText("MusicLabel", panel.transform, "배경 음악", 22f, White,
                new Vector2(-235f, 214f), new Vector2(210f, 42f), TextAlignmentOptions.MidlineLeft, true);
            TMP_Text musicValue = CreateText("MusicValue", panel.transform, "100%", 18f, Muted,
                new Vector2(330f, 214f), new Vector2(72f, 36f), TextAlignmentOptions.MidlineRight, false);
            Slider musicSlider = CreateSlider("MusicVolumeSlider", panel.transform, sliderSprite,
                circleButtonSprite, new Vector2(40f, 214f), 400f);

            CreateIcon("SoundIcon", panel.transform, soundIcon,
                new Vector2(-432f, 100f), new Vector2(50f, 50f));
            TMP_Text soundLabel = CreateText("SoundLabel", panel.transform, "효과음", 22f, White,
                new Vector2(-235f, 100f), new Vector2(210f, 42f), TextAlignmentOptions.MidlineLeft, true);
            TMP_Text soundValue = CreateText("SoundValue", panel.transform, "100%", 18f, Muted,
                new Vector2(330f, 100f), new Vector2(72f, 36f), TextAlignmentOptions.MidlineRight, false);
            Slider soundSlider = CreateSlider("SoundVolumeSlider", panel.transform, sliderSprite,
                circleButtonSprite, new Vector2(40f, 100f), 400f);

            GameObject resolutionRow = CreateNode("ResolutionRow", panel.transform,
                new Vector2(100f, -20f), Vector2.zero);
            TMP_Text resolutionLabel = CreateText("ResolutionLabel", resolutionRow.transform, "해상도", 22f, White,
                new Vector2(-335f, 0f), new Vector2(210f, 44f), TextAlignmentOptions.MidlineLeft, true);
            TMP_Dropdown resolutionDropdown = CreateValueDropdown("ResolutionDropdown", resolutionRow.transform,
                darkButtonSprite, dropdownArrowIcon, checkIcon, "1920 × 1080", Vector2.zero,
                new Vector2(390f, 58f), 230f);

            GameObject fullscreenRow = CreateNode("FullscreenRow", panel.transform,
                new Vector2(0f, -144f), Vector2.zero);
            CreateIcon("FullscreenIcon", fullscreenRow.transform,
                fullscreenIcon, new Vector2(-432f, 0f), new Vector2(46f, 46f));
            TMP_Text fullscreenLabel = CreateText("FullscreenLabel", fullscreenRow.transform, "전체 화면", 22f, White,
                new Vector2(-235f, 0f), new Vector2(210f, 44f), TextAlignmentOptions.MidlineLeft, true);
            GameObject toggleObject = CreateNode("FullscreenToggle", fullscreenRow.transform,
                new Vector2(420f, 0f), new Vector2(60f, 56f));
            Image toggleImage = toggleObject.AddComponent<Image>();
            toggleImage.sprite = darkButtonSprite;
            toggleImage.type = darkButtonSprite != null && darkButtonSprite.border != Vector4.zero
                ? Image.Type.Sliced : Image.Type.Simple;
            toggleImage.color = new Color32(30, 47, 70, 255);
            Toggle fullscreenToggle = toggleObject.AddComponent<Toggle>();
            fullscreenToggle.targetGraphic = toggleImage;
            fullscreenToggle.graphic = null;
            fullscreenToggle.transition = Selectable.Transition.ColorTint;
            fullscreenToggle.isOn = true;
            GameObject fullscreenOn = CreateIcon("OnIcon", toggleObject.transform, checkIcon,
                Vector2.zero, new Vector2(38f, 38f));
            GameObject fullscreenOff = CreateIcon("OffIcon", toggleObject.transform, offIcon,
                Vector2.zero, new Vector2(34f, 34f));
            fullscreenOff.SetActive(false);

            GameObject languageRow = CreateNode("LanguageRow", panel.transform,
                new Vector2(100f, -260f), Vector2.zero);
            CreateIcon("LanguageIcon", languageRow.transform, languageIcon,
                new Vector2(-532f, 0f), new Vector2(48f, 48f));
            TMP_Text languageLabel = CreateText("LanguageLabel", languageRow.transform, "언어", 22f, White,
                new Vector2(-335f, 0f), new Vector2(210f, 44f), TextAlignmentOptions.MidlineLeft, true);
            TMP_Dropdown languageDropdown = CreateValueDropdown("LanguageDropdown", languageRow.transform,
                darkButtonSprite, dropdownArrowIcon, checkIcon, "한국어", Vector2.zero,
                new Vector2(390f, 58f), 230f);

            CreateImageNode("FooterDivider", panel.transform, null, new Color32(74, 96, 127, 255),
                new Vector2(0f, -328f), new Vector2(940f, 2f), false, out _);
            GameObject resetObject = CreateNode("ResetButton", panel.transform,
                new Vector2(390f, -372f), new Vector2(190f, 46f));
            Image resetImage = resetObject.AddComponent<Image>();
            resetImage.sprite = darkButtonSprite;
            resetImage.type = darkButtonSprite != null && darkButtonSprite.border != Vector4.zero
                ? Image.Type.Sliced : Image.Type.Simple;
            resetImage.color = Color.white;
            Button resetButton = resetObject.AddComponent<Button>();
            resetButton.targetGraphic = resetImage;
            resetButton.transition = Selectable.Transition.ColorTint;
            SetButtonColors(resetButton, new Color32(125, 147, 174, 255));
            CreateIcon("ResetIcon", resetObject.transform, resetIcon,
                new Vector2(-62f, 0f), new Vector2(24f, 24f));
            TMP_Text resetText = CreateText("ResetLabel", resetObject.transform, "데이터 초기화", 15f,
                Muted, new Vector2(24f, 0f), new Vector2(124f, 38f),
                TextAlignmentOptions.MidlineLeft, true);

            CreateButton("QuitButton", panel.transform, redButtonSprite, "게임 종료", 25f,
                new Vector2(-38f, -372f), new Vector2(350f, 66f), out Button quitButton,
                out TMP_Text quitText, White);

            BuildConfirmation(panel.transform, panelSprite, blueButtonSprite,
                darkButtonSprite, warningIcon, out GameObject confirmationRoot,
                out TMP_Text confirmationTitle, out TMP_Text confirmationBody,
                out TMP_Text confirmationConfirmText, out TMP_Text confirmationCancelText,
                out Button confirmationConfirm, out Button confirmationCancel,
                out GameObject confirmationWarning);

            SerializedObject serialized = new SerializedObject(controller);
            Assign(serialized, "musicVolumeSlider", musicSlider);
            Assign(serialized, "musicVolumeText", musicValue);
            Assign(serialized, "soundVolumeSlider", soundSlider);
            Assign(serialized, "soundVolumeText", soundValue);
            Assign(serialized, "resolutionDropdown", resolutionDropdown);
            Assign(serialized, "fullscreenToggle", fullscreenToggle);
            Assign(serialized, "fullscreenToggleText", null);
            Assign(serialized, "fullscreenIconOn", fullscreenOn);
            Assign(serialized, "fullscreenIconOff", fullscreenOff);
            Assign(serialized, "languageDropdown", languageDropdown);
            Assign(serialized, "languageHintText", null);
            Assign(serialized, "titleText", title);
            Assign(serialized, "audioHeadingText", null);
            Assign(serialized, "musicLabelText", musicLabel);
            Assign(serialized, "soundLabelText", soundLabel);
            Assign(serialized, "displayHeadingText", null);
            Assign(serialized, "resolutionLabelText", resolutionLabel);
            Assign(serialized, "fullscreenLabelText", fullscreenLabel);
            Assign(serialized, "languageHeadingText", languageLabel);
            Assign(serialized, "closeButtonText", null);
            Assign(serialized, "quitButtonText", quitText);
            Assign(serialized, "resetButtonText", resetText);
            Assign(serialized, "closeButton", closeButton);
            Assign(serialized, "quitButton", quitButton);
            Assign(serialized, "resetButton", resetButton);
            Assign(serialized, "confirmationRoot", confirmationRoot);
            Assign(serialized, "confirmationTitleText", confirmationTitle);
            Assign(serialized, "confirmationBodyText", confirmationBody);
            Assign(serialized, "confirmationConfirmText", confirmationConfirmText);
            Assign(serialized, "confirmationCancelText", confirmationCancelText);
            Assign(serialized, "confirmationConfirmButton", confirmationConfirm);
            Assign(serialized, "confirmationCancelButton", confirmationCancel);
            Assign(serialized, "confirmationWarningIcon", confirmationWarning);
            serialized.ApplyModifiedPropertiesWithoutUndo();

            return root;
        }

        private static bool BindPrefabToMainScene()
        {
            if (SceneManager.GetActiveScene().path != MainScenePath)
                EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);

            Scene scene = SceneManager.GetActiveScene();
            GameObject canvasObject = FindByName(scene, "UICanvas");
            AppUiRootController[] appRoots = UnityEngine.Object.FindObjectsByType<AppUiRootController>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);
            AppUiRootController appRoot = appRoots.Length > 0 ? appRoots[0] : null;
            if (canvasObject == null || appRoot == null)
            {
                Debug.LogError("Could not find UICanvas or AppUiRootController in Main scene.");
                return false;
            }

            Transform canvas = canvasObject.transform;
            for (int i = canvas.childCount - 1; i >= 0; i--)
                if (canvas.GetChild(i).name == "SettingsPanel_Root")
                    Undo.DestroyObjectImmediate(canvas.GetChild(i).gameObject);

            GameObject prefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefabAsset, scene);
            instance.name = "SettingsPanel_Root";
            instance.transform.SetParent(canvas, false);
            Stretch(instance.GetComponent<RectTransform>());
            instance.SetActive(false);

            GameObject settingsButtonObject = FindByName(scene, "SettingButton");
            Button settingsButton = settingsButtonObject != null
                ? settingsButtonObject.GetComponent<Button>()
                : null;
            if (settingsButton == null)
            {
                Debug.LogError("Could not find the SettingButton button in Main scene.");
                return false;
            }

            SerializedObject buttonSerialized = new SerializedObject(settingsButton);
            SerializedProperty buttonCalls = buttonSerialized.FindProperty("m_OnClick.m_PersistentCalls.m_Calls");
            buttonCalls.arraySize = 1;
            SerializedProperty openSettingsCall = buttonCalls.GetArrayElementAtIndex(0);
            openSettingsCall.FindPropertyRelative("m_Target").objectReferenceValue = instance;
            openSettingsCall.FindPropertyRelative("m_TargetAssemblyTypeName").stringValue = "UnityEngine.GameObject, UnityEngine";
            openSettingsCall.FindPropertyRelative("m_MethodName").stringValue = "SetActive";
            openSettingsCall.FindPropertyRelative("m_Mode").enumValueIndex = 6;
            openSettingsCall.FindPropertyRelative("m_Arguments.m_BoolArgument").boolValue = true;
            openSettingsCall.FindPropertyRelative("m_Arguments.m_ObjectArgumentAssemblyTypeName").stringValue = "UnityEngine.Object, UnityEngine";
            openSettingsCall.FindPropertyRelative("m_CallState").enumValueIndex = 2;
            buttonSerialized.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject rootSerialized = new SerializedObject(appRoot);
            SerializedProperty bindings = rootSerialized.FindProperty("screenBindings");
            bool found = false;
            for (int i = 0; i < bindings.arraySize; i++)
            {
                SerializedProperty binding = bindings.GetArrayElementAtIndex(i);
                if (binding.FindPropertyRelative("screenId").enumValueIndex != (int)UiScreenId.Settings) continue;
                binding.FindPropertyRelative("root").objectReferenceValue = instance;
                binding.FindPropertyRelative("additionalRoots").arraySize = 0;
                found = true;
                break;
            }
            if (!found)
            {
                int index = bindings.arraySize++;
                SerializedProperty binding = bindings.GetArrayElementAtIndex(index);
                binding.FindPropertyRelative("screenId").enumValueIndex = (int)UiScreenId.Settings;
                binding.FindPropertyRelative("root").objectReferenceValue = instance;
                binding.FindPropertyRelative("additionalRoots").arraySize = 0;
            }
            rootSerialized.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Selection.activeGameObject = instance;
            return true;
        }

        private static void AddCloseButton(Transform parent, Sprite darkSprite, Sprite circleSprite,
            Sprite closeIcon, out Button button)
        {
            GameObject close = CreateNode("CloseButton", parent,
                new Vector2(496f, 370f), new Vector2(60f, 60f));
            Image image = close.AddComponent<Image>();
            image.sprite = circleSprite != null ? circleSprite : darkSprite;
            image.type = image.sprite != null && image.sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            image.color = Color.white;
            button = close.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.ColorTint;
            SetButtonColors(button, Color.white);
            CreateIcon("CloseIcon", close.transform, closeIcon, Vector2.zero, new Vector2(40f, 40f));
        }

        private static TMP_Dropdown CreateValueDropdown(string name, Transform parent, Sprite frame,
            Sprite arrowSprite, Sprite checkSprite, string initialValue, Vector2 position, Vector2 size,
            float menuHeight)
        {
            var resources = new TMP_DefaultControls.Resources
            {
                standard = frame,
                background = frame,
                inputField = frame,
                knob = frame,
                checkmark = checkSprite,
                dropdown = arrowSprite
            };
            GameObject root = TMP_DefaultControls.CreateDropdown(resources);
            root.name = name;
            root.transform.SetParent(parent, false);
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = 5;
            RectTransform rootRect = root.GetComponent<RectTransform>();
            rootRect.anchorMin = rootRect.anchorMax = new Vector2(0.5f, 0.5f);
            rootRect.pivot = new Vector2(0.5f, 0.5f);
            rootRect.anchoredPosition = position;
            rootRect.sizeDelta = size;

            TMP_Dropdown dropdown = root.GetComponent<TMP_Dropdown>();
            Image background = root.GetComponent<Image>();
            background.sprite = frame;
            background.type = frame != null && frame.border != Vector4.zero
                ? Image.Type.Sliced : Image.Type.Simple;
            background.color = Color.white;
            dropdown.targetGraphic = background;
            dropdown.transition = Selectable.Transition.ColorTint;
            SetButtonColors(dropdown, Color.white);

            TMP_Text caption = root.transform.Find("Label").GetComponent<TMP_Text>();
            caption.text = initialValue;
            caption.font = _settingsFont;
            caption.fontWeight = FontWeight.Bold;
            caption.fontSize = 19f;
            caption.color = White;
            caption.alignment = TextAlignmentOptions.MidlineLeft;
            caption.textWrappingMode = TextWrappingModes.NoWrap;
            caption.overflowMode = TextOverflowModes.Ellipsis;
            caption.rectTransform.offsetMin = new Vector2(18f, 4f);
            caption.rectTransform.offsetMax = new Vector2(-54f, -4f);
            caption.fontSizeMin = 16f;
            caption.fontSizeMax = 19f;
            dropdown.captionText = caption;
            RectTransform arrowRect = root.transform.Find("Arrow").GetComponent<RectTransform>();
            Image arrowImage = root.transform.Find("Arrow").GetComponent<Image>();
            arrowImage.sprite = arrowSprite;
            arrowImage.preserveAspect = true;
            arrowRect.anchorMin = arrowRect.anchorMax = new Vector2(1f, 0.5f);
            arrowRect.sizeDelta = new Vector2(24f, 24f);
            arrowRect.anchoredPosition = new Vector2(-28f, 0f);

            Transform templateTransform = root.transform.Find("Template");
            GameObject template = templateTransform.gameObject;
            RectTransform templateRect = template.GetComponent<RectTransform>();
            templateRect.anchorMin = new Vector2(0f, 0f);
            templateRect.anchorMax = new Vector2(1f, 0f);
            templateRect.pivot = new Vector2(0.5f, 1f);
            templateRect.anchoredPosition = new Vector2(0f, 2f);
            templateRect.sizeDelta = new Vector2(0f, menuHeight);
            Image templateImage = template.GetComponent<Image>();
            templateImage.sprite = frame;
            templateImage.type = frame != null && frame.border != Vector4.zero
                ? Image.Type.Sliced : Image.Type.Simple;
            templateImage.color = Color.white;
            Outline outline = template.AddComponent<Outline>();
            outline.effectColor = new Color32(9, 17, 30, 235);
            outline.effectDistance = new Vector2(2f, -2f);

            Transform viewport = template.transform.Find("Viewport");
            RectTransform viewportRect = viewport.GetComponent<RectTransform>();
            viewportRect.sizeDelta = new Vector2(-20f, 0f);
            Image viewportImage = viewport.GetComponent<Image>();
            viewportImage.color = new Color32(27, 43, 64, 255);
            viewportImage.type = Image.Type.Simple;
            Transform contentTransform = viewport.Find("Content");
            RectTransform content = contentTransform.GetComponent<RectTransform>();
            content.sizeDelta = new Vector2(0f, 46f);
            Transform itemTransform = contentTransform.Find("Item");
            GameObject item = itemTransform.gameObject;
            RectTransform itemRect = item.GetComponent<RectTransform>();
            itemRect.anchorMin = new Vector2(0f, 0.5f);
            itemRect.anchorMax = new Vector2(1f, 0.5f);
            itemRect.pivot = new Vector2(0.5f, 0.5f);
            itemRect.sizeDelta = new Vector2(0f, 46f);
            Image itemBackground = item.transform.Find("Item Background").GetComponent<Image>();
            itemBackground.color = new Color32(30, 48, 70, 255);
            Toggle toggle = item.GetComponent<Toggle>();
            toggle.targetGraphic = itemBackground;
            toggle.transition = Selectable.Transition.ColorTint;
            SetToggleColors(toggle);

            Transform checkTransform = item.transform.Find("Item Checkmark");
            RectTransform checkRect = checkTransform.GetComponent<RectTransform>();
            checkRect.anchorMin = checkRect.anchorMax = new Vector2(1f, 0.5f);
            checkRect.sizeDelta = new Vector2(22f, 22f);
            checkRect.anchoredPosition = new Vector2(-24f, 0f);
            Image checkmark = checkTransform.GetComponent<Image>();
            checkmark.sprite = checkSprite;
            checkmark.preserveAspect = true;
            toggle.graphic = checkmark;

            TMP_Text itemLabel = item.transform.Find("Item Label").GetComponent<TMP_Text>();
            itemLabel.font = _settingsFont;
            itemLabel.fontWeight = FontWeight.Bold;
            itemLabel.fontSize = 18f;
            itemLabel.color = White;
            itemLabel.alignment = TextAlignmentOptions.MidlineLeft;
            itemLabel.textWrappingMode = TextWrappingModes.NoWrap;
            itemLabel.overflowMode = TextOverflowModes.Ellipsis;
            itemLabel.rectTransform.offsetMin = new Vector2(16f, 1f);
            itemLabel.rectTransform.offsetMax = new Vector2(-44f, -2f);
            itemLabel.raycastTarget = false;
            dropdown.itemText = itemLabel;
            dropdown.template = templateRect;
            dropdown.ClearOptions();
            caption.text = initialValue;
            template.SetActive(false);
            return dropdown;
        }

        private static void SetToggleColors(Toggle toggle)
        {
            ColorBlock colors = toggle.colors;
            colors.normalColor = new Color32(30, 48, 70, 255);
            colors.highlightedColor = new Color32(55, 77, 105, 255);
            colors.pressedColor = new Color32(73, 105, 161, 255);
            colors.selectedColor = new Color32(55, 77, 105, 255);
            colors.colorMultiplier = 1f;
            toggle.colors = colors;
        }

        private static Slider CreateSlider(string name, Transform parent, Sprite frame, Sprite handleSprite,
            Vector2 position, float width)
        {
            GameObject root = CreateImageNode(name, parent, frame, Color.white,
                position, new Vector2(width, 26f), true, out Image background);
            background.raycastTarget = true;
            Slider slider = root.AddComponent<Slider>();
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = 1f;
            slider.wholeNumbers = false;

            GameObject fillArea = CreateNode("FillArea", root.transform, Vector2.zero, Vector2.zero);
            Stretch(fillArea.GetComponent<RectTransform>(), new Vector2(12f, 7f), new Vector2(-12f, -7f));
            GameObject fill = CreateImageNode("Fill", fillArea.transform, null, AccentBlue,
                Vector2.zero, Vector2.zero, false, out Image fillImage);
            RectTransform fillRect = fill.GetComponent<RectTransform>();
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = Vector2.one;
            fillRect.offsetMin = Vector2.zero;
            fillRect.offsetMax = Vector2.zero;
            fillImage.raycastTarget = false;

            GameObject handleArea = CreateNode("HandleSlideArea", root.transform, Vector2.zero, Vector2.zero);
            Stretch(handleArea.GetComponent<RectTransform>(), new Vector2(12f, 0f), new Vector2(-12f, 0f));
            GameObject handle = CreateImageNode("Handle", handleArea.transform, handleSprite,
                new Color32(232, 241, 255, 255), Vector2.zero, new Vector2(28f, 28f), false,
                out Image handleImage);
            handleImage.raycastTarget = true;
            RectTransform handleRect = handle.GetComponent<RectTransform>();
            handleRect.anchorMin = new Vector2(0f, 0.5f);
            handleRect.anchorMax = new Vector2(1f, 0.5f);
            handleRect.pivot = new Vector2(0.5f, 0.5f);
            handleRect.sizeDelta = new Vector2(28f, 28f);
            handleRect.anchoredPosition = Vector2.zero;
            slider.fillRect = fillRect;
            slider.handleRect = handleRect;
            slider.targetGraphic = handleImage;
            return slider;
        }

        private static void BuildConfirmation(Transform parent, Sprite panelSprite,
            Sprite blueButtonSprite, Sprite darkButtonSprite, Sprite warningIcon,
            out GameObject confirmationRoot, out TMP_Text title, out TMP_Text body,
            out TMP_Text confirmText, out TMP_Text cancelText, out Button confirmButton,
            out Button cancelButton, out GameObject warningObject)
        {
            confirmationRoot = CreateNode("ConfirmationRoot", parent, Vector2.zero, Vector2.zero);
            Stretch(confirmationRoot.GetComponent<RectTransform>());
            Image dim = confirmationRoot.AddComponent<Image>();
            dim.color = new Color32(4, 9, 16, 158);
            dim.raycastTarget = true;

            GameObject card = CreateImageNode("ConfirmationCard", confirmationRoot.transform,
                panelSprite, Color.white, Vector2.zero, new Vector2(610f, 360f), true, out _);
            warningObject = CreateIcon("WarningIcon", card.transform, warningIcon,
                new Vector2(0f, 108f), new Vector2(68f, 68f));
            title = CreateText("ConfirmationTitle", card.transform, "확인", 31f, White,
                new Vector2(0f, 46f), new Vector2(520f, 54f), TextAlignmentOptions.Center, true);
            body = CreateText("ConfirmationBody", card.transform, "계속할까요?", 22f, Muted,
                new Vector2(0f, -28f), new Vector2(510f, 84f), TextAlignmentOptions.Center, true);
            CreateButton("ConfirmButton", card.transform, blueButtonSprite, "확인", 22f,
                new Vector2(142f, -129f), new Vector2(186f, 58f), out confirmButton,
                out confirmText, White);
            CreateButton("CancelButton", card.transform, darkButtonSprite, "취소", 22f,
                new Vector2(-142f, -129f), new Vector2(186f, 58f), out cancelButton,
                out cancelText, White);
            confirmationRoot.SetActive(false);
        }

        private static Button CreateValueButton(string name, Transform parent, Sprite sprite, string label,
            Vector2 position, Vector2 size, out TMP_Text value)
        {
            GameObject root = CreateNode(name, parent, position, size);
            Image image = root.AddComponent<Image>();
            image.sprite = sprite;
            image.type = sprite != null && sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            image.color = Color.white;
            Button button = root.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.ColorTint;
            SetButtonColors(button, Color.white);
            value = CreateText("Value", root.transform, label, 18f, White,
                new Vector2(-25f, 0f), new Vector2(size.x - 72f, size.y - 8f),
                TextAlignmentOptions.MidlineLeft, true);
            return button;
        }

        private static void CreateButton(string name, Transform parent, Sprite sprite, string label,
            float fontSize, Vector2 position, Vector2 size, out Button button, out TMP_Text text, Color textColor)
        {
            GameObject root = CreateNode(name, parent, position, size);
            Image image = root.AddComponent<Image>();
            image.sprite = sprite;
            image.type = sprite != null && sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            image.color = Color.white;
            button = root.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.ColorTint;
            SetButtonColors(button, Color.white);
            text = CreateText("Label", root.transform, label, fontSize, textColor,
                Vector2.zero, size, TextAlignmentOptions.Center, false);
        }

        private static void SetButtonColors(Selectable button, Color normal)
        {
            ColorBlock colors = button.colors;
            colors.normalColor = normal;
            colors.highlightedColor = Color.Lerp(normal, Color.white, 0.13f);
            colors.pressedColor = Color.Lerp(normal, new Color(0.72f, 0.84f, 1f, 1f), 0.28f);
            colors.selectedColor = normal;
            colors.disabledColor = new Color(0.65f, 0.69f, 0.75f, 0.7f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.08f;
            button.colors = colors;
        }

        private static GameObject CreateIcon(string name, Transform parent, Sprite sprite,
            Vector2 position, Vector2 size)
        {
            GameObject icon = CreateImageNode(name, parent, sprite, Color.white, position, size,
                false, out Image image);
            image.preserveAspect = true;
            image.raycastTarget = false;
            return icon;
        }

        private static GameObject CreateImageNode(string name, Transform parent, Sprite sprite,
            Color color, Vector2 position, Vector2 size, bool sliced, out Image image)
        {
            GameObject node = CreateNode(name, parent, position, size);
            image = node.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.type = sliced && sprite != null && sprite.border != Vector4.zero
                ? Image.Type.Sliced : Image.Type.Simple;
            return node;
        }

        private static TMP_Text CreateText(string name, Transform parent, string value, float size,
            Color color, Vector2 position, Vector2 dimensions, TextAlignmentOptions alignment, bool autoSize)
        {
            GameObject node = CreateNode(name, parent, position, dimensions);
            TextMeshProUGUI text = node.AddComponent<TextMeshProUGUI>();
            text.text = value;
            text.font = _settingsFont != null ? _settingsFont : TMP_Settings.defaultFontAsset;
            text.fontWeight = FontWeight.Bold;
            text.fontSize = size;
            text.color = color;
            text.alignment = alignment;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.raycastTarget = false;
            text.enableAutoSizing = autoSize;
            if (autoSize)
            {
                text.fontSizeMin = Mathf.Max(14f, size - 4f);
                text.fontSizeMax = size;
            }
            return text;
        }

        private static GameObject CreateNode(string name, Transform parent, Vector2 position, Vector2 size)
        {
            GameObject node = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer));
            node.layer = 5;
            if (parent != null) node.transform.SetParent(parent, false);
            RectTransform rect = node.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return node;
        }

        private static void Stretch(RectTransform rect, Vector2? offsetMin = null, Vector2? offsetMax = null)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.offsetMin = offsetMin ?? Vector2.zero;
            rect.offsetMax = offsetMax ?? Vector2.zero;
        }

        private static void Assign(SerializedObject target, string propertyName, UnityEngine.Object value)
        {
            SerializedProperty property = target.FindProperty(propertyName);
            if (property == null)
            {
                Debug.LogError("SettingsPanelController is missing serialized field '" + propertyName + "'.");
                return;
            }
            property.objectReferenceValue = value;
        }

        private static Sprite LoadIcon(string name) => LoadSprite(IconRoot + name);

        private static Sprite LoadSprite(string path) => AssetDatabase.LoadAssetAtPath<Sprite>(path);

        private static GameObject FindByName(Scene scene, string name)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
                    if (child.name == name) return child.gameObject;
            }
            return null;
        }
    }
}
