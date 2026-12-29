using CursorHunter.Progression;
using CursorHunter.Data;
using TMPro;
using UnityEngine;
using UnityEngine.Localization.Components;
using UnityEngine.UI;

namespace CursorHunter.App
{
    /// <summary>Connects the authored top menu to the research map and existing collections.</summary>
    public sealed class ProgressionTopMenu : MonoBehaviour
    {
        [SerializeField] private AppUiRootController app;
        [SerializeField] private TraitScreenController progression;
        [SerializeField] private GameObject topMenu, bottomMenu;
        [SerializeField] private GameObject researchMap;
        [SerializeField] private GameObject artifactCanvas;
        [SerializeField] private GameObject traitCardCanvas;
        [SerializeField] private GameObject worldCanvas;
        [SerializeField] private Button researchButton, relicButton, talentButton, fieldButton, petButton, worldButton;
        [SerializeField] private PetCollectionScreen petCanvas;
        [SerializeField] private Button stageActionButton, battleActionButton;
        [SerializeField] private Button bossButton, huntButton, bottomStageButton, bottomBattleButton;
        [SerializeField] private LocalizeStringEvent raidStageLabel, battleWorldLabel;
        [SerializeField] private HuntManager huntManager;
        [SerializeField] private Sprite selectedSprite, normalSprite;
        [SerializeField] private Sprite hintBulb;
        private readonly GameObject[] hints = new GameObject[5];
        private int hintRevision = -1;
        private ProgressionTab selected = ProgressionTab.Research;
        private ProgressionTab beforeWorld = ProgressionTab.Research;
        private Button contentsInfoButton;
        private ContentTutorialPopup contentsPopup;

        private void Awake()
        {
            var tabs = new[] { researchButton, relicButton, talentButton, petButton, worldButton };
            for (int i = 0; i < tabs.Length; i++)
            {
                if (tabs[i] == null) continue;
                if (i != 0) tabs[i].gameObject.SetActive(false);
                if (hintBulb == null) continue;
                var icon = new GameObject("Available", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
                icon.transform.SetParent(tabs[i].transform, false);
                icon.GetComponent<LayoutElement>().ignoreLayout = true;
                var image = icon.GetComponent<Image>();
                image.sprite = hintBulb;
                var edge = icon.AddComponent<Outline>();
                edge.effectColor = new Color32(29, 22, 38, 255);
                edge.effectDistance = new Vector2(1.8f, -1.8f);
                image.color = new Color32(255, 231, 85, 255);
                image.preserveAspect = true;
                image.raycastTarget = false;
                var rect = image.rectTransform;
                // Mirror the authored tab icon, including its scale, at the opposite corner.
                var tabIcon = tabs[i].transform.Find("Icon") as RectTransform;
                rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
                rect.sizeDelta = tabIcon != null ? tabIcon.rect.size : new Vector2(64f, 64f);
                rect.localScale = (tabIcon != null ? tabIcon.localScale : Vector3.one) * .5f;
                rect.anchoredPosition = tabIcon != null
                    ? new Vector2(-tabIcon.anchoredPosition.x, tabIcon.anchoredPosition.y)
                    : new Vector2(-8f, -3f);
                icon.SetActive(false);
                hints[i] = icon;
            }
            if (topMenu != null)
                foreach (var button in topMenu.GetComponentsInChildren<Button>(true))
                    if (!button.TryGetComponent<MenuButtonHoverScale>(out _))
                        button.gameObject.AddComponent<MenuButtonHoverScale>();
            LocalizedUiFont.BindScreen(topMenu);
            LocalizedUiFont.BindScreen(bottomMenu);
            var info = topMenu != null ? topMenu.transform.Find("Menus/Contents_Info") : null;
            var popup = transform.Find("Popup_Tutorial");
            contentsInfoButton = info != null ? info.GetComponent<Button>() : null;
            if (contentsInfoButton != null && popup != null)
            {
                contentsPopup = gameObject.AddComponent<ContentTutorialPopup>();
                contentsPopup.Configure(popup.gameObject);
                contentsInfoButton.onClick.AddListener(ShowContentsInfo);
            }
            worldCanvas?.GetComponentInChildren<WorldStageScreen>(true)?.Connect(progression, this);
            if (researchButton != null) researchButton.onClick.AddListener(ShowResearch);
            if (relicButton != null) relicButton.onClick.AddListener(ShowRelics);
            if (talentButton != null) talentButton.onClick.AddListener(ShowTalents);
            if (fieldButton != null) fieldButton.onClick.AddListener(ShowFields);
            if (petButton != null) petButton.onClick.AddListener(ShowPets);
            if (petCanvas != null) petCanvas.EggResearchRequested += ShowEggResearch;
            BindTab(researchButton, "ui.menu.research", "연구");
            BindTab(relicButton, "ui.menu.relic", "유물");
            BindTab(talentButton, "ui.menu.trait", "특성");
            BindTab(worldButton, "ui.menu.world", "월드");
            BindTab(petButton, "ui.pets.tab", "펫");
            if (worldButton != null) worldButton.onClick.AddListener(ShowWorld);
            if (stageActionButton != null) stageActionButton.onClick.AddListener(ShowFields);
            if (battleActionButton != null) battleActionButton.onClick.AddListener(StartBattle);
            if (bossButton != null) bossButton.onClick.AddListener(StartBoss);
            if (huntButton != null) huntButton.onClick.AddListener(StartBattle);
            if (bottomStageButton != null) bottomStageButton.onClick.AddListener(ShowFields);
            if (bottomBattleButton != null) bottomBattleButton.onClick.AddListener(StartBattle);
        }
        private static void BindTab(Button button, string key, string fallback)
        {
            if (button == null) return;
            var label = button.GetComponentInChildren<TextMeshProUGUI>(true);
            if (label == null) return;
            if (!label.enableAutoSizing)
            {
                label.fontSizeMax = label.fontSize;
                label.fontSizeMin = label.fontSize * 0.65f;
                label.enableAutoSizing = true;
            }
            LocalizedTmpLabel.Attach(label, key, fallback);
        }

        private void OnEnable()
        {
            hintRevision = -1;
            if (app != null) app.ScreenChanged += OnScreenChanged;
            if (progression != null)
            {
                progression.TraitCardStateChanged += RefreshBattleDestinations;
                progression.BossProgressChanged += RefreshBattleDestinations;
                progression.PetStateChanged += RefreshBattleDestinations;
            }
        }
        private void Start() => ApplyScreen(app == null || app.CurrentScreen == UiScreenId.Trait);
        private void OnDisable()
        {
            if (contentsPopup != null) contentsPopup.Hide();
            if (app != null) app.ScreenChanged -= OnScreenChanged;
            if (progression != null)
            {
                progression.TraitCardStateChanged -= RefreshBattleDestinations;
                progression.BossProgressChanged -= RefreshBattleDestinations;
                progression.PetStateChanged -= RefreshBattleDestinations;
            }
        }
        private void OnDestroy()
        {
            if (contentsInfoButton != null) contentsInfoButton.onClick.RemoveListener(ShowContentsInfo);
            if (researchButton != null) researchButton.onClick.RemoveListener(ShowResearch);
            if (relicButton != null) relicButton.onClick.RemoveListener(ShowRelics);
            if (talentButton != null) talentButton.onClick.RemoveListener(ShowTalents);
            if (fieldButton != null) fieldButton.onClick.RemoveListener(ShowFields);
            if (petButton != null) petButton.onClick.RemoveListener(ShowPets);
            if (petCanvas != null) petCanvas.EggResearchRequested -= ShowEggResearch;
            if (worldButton != null) worldButton.onClick.RemoveListener(ShowWorld);
            if (stageActionButton != null) stageActionButton.onClick.RemoveListener(ShowFields);
            if (battleActionButton != null) battleActionButton.onClick.RemoveListener(StartBattle);
            if (bossButton != null) bossButton.onClick.RemoveListener(StartBoss);
            if (huntButton != null) huntButton.onClick.RemoveListener(StartBattle);
            if (bottomStageButton != null) bottomStageButton.onClick.RemoveListener(ShowFields);
            if (bottomBattleButton != null) bottomBattleButton.onClick.RemoveListener(StartBattle);
        }
        public void ShowResearch() => Select(ProgressionTab.Research);
        public void ShowRelics() => Select(ProgressionTab.Relics);
        public void ShowTalents() => Select(ProgressionTab.Traits);
        public void ShowPets() => Select(ProgressionTab.Pets);
        private void ShowEggResearch() => Select(ProgressionTab.Research, true);
        public void ShowFields() => ShowWorld();
        public void LeaveWorld() => Select(beforeWorld);
        public void ShowWorld() => Select(ProgressionTab.World);
        public void StartBattle()
        {
            if (huntManager != null) app.Navigate(huntManager.BeginPrototypeRun);
        }
        public void StartBoss()
        {
            if (huntManager == null || huntManager.AllBossesCleared || huntManager.RequiresFieldBeforeBoss) return;
            app.Navigate(huntManager.BeginBossRun);
        }

        internal void ShowContentsInfo()
        {
            if (contentsPopup == null || (app != null && app.CurrentScreen != UiScreenId.Trait)) return;
            string content = selected switch
            {
                ProgressionTab.Research => "research",
                ProgressionTab.Relics => "relic",
                ProgressionTab.Traits => "trait",
                ProgressionTab.Pets => "pet",
                ProgressionTab.World => "stage",
                _ => null
            };
            if (content == null) return;
            var definition = Resources.Load<TutorialContentDefinition>(TutorialContentDefinition.ResourceFolder + "/tutorial." + content);
            if (contentsPopup.TryShow(definition) && progression != null)
                progression.MarkTabGuideShown(selected);
        }

        // The scene's LocalizeStringEvent supplies the name again when the language changes.
        public void ShowBattleWorldName(string localizedName) =>
            battleWorldLabel.GetComponent<TMP_Text>().text = $"[{localizedName}]";

        private void RefreshBattleDestinations()
        {
            if (bottomMenu == null || !bottomMenu.activeInHierarchy) return;
            bool requiresField = huntManager != null && huntManager.RequiresFieldBeforeBoss;
            if (bossButton != null && huntManager != null)
            {
                bossButton.interactable = !requiresField;
                bossButton.gameObject.SetActive(!huntManager.AllBossesCleared);
            }
            if (raidStageLabel != null && huntManager != null && !huntManager.AllBossesCleared)
            {
                var text = raidStageLabel.GetComponent<TMP_Text>();
                if (text != null)
                {
                    if (!text.enableAutoSizing) text.fontSizeMax = text.fontSize;
                    text.fontSizeMin = 16f;
                    text.enableAutoSizing = true;
                    text.textWrappingMode = TextWrappingModes.NoWrap;
                }
                raidStageLabel.StringReference.Arguments = new object[] { huntManager.NextBossStage };
                raidStageLabel.SetEntry("stage.ui.raid_stage");
                raidStageLabel.RefreshString();
            }
            if (battleWorldLabel != null && progression != null)
                battleWorldLabel.SetEntry(progression.SelectedWorldStage.textKey + ".name");
        }
        private void Select(ProgressionTab section, bool focusEgg = false)
        {
            if (progression != null && !progression.IsTabUnlocked(section)) return;
            if (app != null && app.CurrentScreen == UiScreenId.Trait && section != selected)
                app.Navigate(() => ApplySelection(section, focusEgg));
            else ApplySelection(section, focusEgg);
        }

        private void ApplySelection(ProgressionTab section, bool focusEgg)
        {
            if (contentsPopup != null) contentsPopup.Hide();
            bool changed = selected != section;
            if (section == ProgressionTab.World && selected != ProgressionTab.World) beforeWorld = selected;
            selected = section;
            ApplyScreen(app == null || app.CurrentScreen == UiScreenId.Trait);
            if (focusEgg)
                researchMap.GetComponent<CursorHunter.Progression.ResearchPrototype.ResearchTestMap>().FocusDragonEgg();
            if (changed && app != null && app.CurrentScreen == UiScreenId.Trait) app.PlayScreenWipe();
        }
        private void OnScreenChanged(UiScreenId previous, UiScreenId current)
        {
            if (previous == UiScreenId.Title && current == UiScreenId.Trait)
                selected = ProgressionTab.Research;
            if ((previous == UiScreenId.Settings || current == UiScreenId.Settings) &&
                traitCardCanvas != null && traitCardCanvas.activeInHierarchy)
                traitCardCanvas.GetComponentInChildren<TraitCardCanvas>()?.SetPresentationPaused(current == UiScreenId.Settings);
            if (current == UiScreenId.Settings)
            {
                // Dismiss transient button hover state, keeping the active page and any modal alive.
                if (topMenu != null) topMenu.SetActive(false);
                if (bottomMenu != null) bottomMenu.SetActive(false);
                return;
            }
            ApplyScreen(current == UiScreenId.Trait);
        }
        private void ApplyScreen(bool visible)
        {
            if (!visible && contentsPopup != null) contentsPopup.Hide();
            if (topMenu != null) topMenu.SetActive(visible);
            if (bottomMenu != null) bottomMenu.SetActive(visible);
            hintRevision = -1;
            if (visible)
            {
                RefreshTabVisibility();
                RefreshBattleDestinations();
            }
            if (researchMap != null) researchMap.SetActive(visible && selected == ProgressionTab.Research);
            if (artifactCanvas != null) artifactCanvas.SetActive(visible && selected == ProgressionTab.Relics);
            if (traitCardCanvas != null) traitCardCanvas.SetActive(visible && selected == ProgressionTab.Traits);
            if (worldCanvas != null) worldCanvas.SetActive(visible && selected == ProgressionTab.World);
            if (petCanvas != null) petCanvas.gameObject.SetActive(visible && selected == ProgressionTab.Pets);
            if (visible && progression != null)
                progression.SetExternalMenuSection(selected == ProgressionTab.Traits && traitCardCanvas == null ? 2 : 0);
            if (visible) UiButtonAudioFeedback.Install(gameObject);
            SetSelected(researchButton, selected == ProgressionTab.Research);
            SetSelected(relicButton, selected == ProgressionTab.Relics);
            SetSelected(talentButton, selected == ProgressionTab.Traits);
            SetSelected(petButton, selected == ProgressionTab.Pets);
            SetSelected(worldButton, selected == ProgressionTab.World);
            if (visible && progression != null && progression.NeedsTabGuide(selected))
                ShowContentsInfo();
        }

        private void RefreshTabVisibility()
        {
            if (progression == null) return;
            relicButton?.gameObject.SetActive(progression.IsTabUnlocked(ProgressionTab.Relics));
            talentButton?.gameObject.SetActive(progression.IsTabUnlocked(ProgressionTab.Traits));
            petButton?.gameObject.SetActive(progression.IsTabUnlocked(ProgressionTab.Pets));
            worldButton?.gameObject.SetActive(progression.IsTabUnlocked(ProgressionTab.World));
        }

        // Read once after purchases/rollbacks, including bulk research. Hidden tabs do not prepare a draft.
        private void LateUpdate()
        {
            if (topMenu == null || !topMenu.activeInHierarchy || progression == null ||
                hintRevision == progression.MenuStateRevision) return;
            hintRevision = progression.MenuStateRevision;
            RefreshTabVisibility();
            bool available = !progression.IsProfileLoadBlocked;
            bool pet = false;
            if (available && progression.IsTabUnlocked(ProgressionTab.Pets))
            {
                foreach (var entry in PetDefinition.Catalog)
                    if (progression.CanPurchasePet(entry)) { pet = true; break; }
            }
            hints[0]?.SetActive(available && progression.CanBuyAnyResearch());
            hints[1]?.SetActive(available && progression.HasNewRelics);
            hints[2]?.SetActive(available && progression.IsTabUnlocked(ProgressionTab.Traits) &&
                (progression.TraitCards.CanAffordReveal || progression.TraitCards.Revealed));
            hints[3]?.SetActive(pet);
            hints[4]?.SetActive(available && progression.IsTabUnlocked(ProgressionTab.World) && progression.CanUnlockAnyStage());
        }

        private void SetSelected(Button button, bool isSelected)
        {
            if (button == null || button.image == null) return;
            Sprite sprite = isSelected ? selectedSprite : normalSprite;
            if (sprite != null) button.image.sprite = sprite;
        }
    }
}
