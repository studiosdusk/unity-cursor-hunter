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
        private int selected, beforeWorld;
        private Button contentsInfoButton;
        private ContentTutorialPopup contentsPopup;

        private void Awake()
        {
            LocalizedUiFont.BindScreen(topMenu);
            LocalizedUiFont.BindScreen(bottomMenu);
            var info = topMenu != null ? topMenu.transform.Find("Menus/Contents_Info") : null;
            var popup = transform.Find("Popup_Tutorial");
            contentsInfoButton = info != null ? info.GetComponent<Button>() : null;
            if (contentsInfoButton != null && popup != null)
            {
                if (contentsInfoButton.GetComponent<MenuButtonHoverScale>() == null)
                    contentsInfoButton.gameObject.AddComponent<MenuButtonHoverScale>();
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
            if (app != null) app.ScreenChanged += OnScreenChanged;
            if (progression != null)
            {
                progression.TraitCardStateChanged += RefreshBattleDestinations;
                progression.BossProgressChanged += RefreshBattleDestinations;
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
        public void ShowResearch() => Select(0);
        public void ShowRelics() => Select(1);
        public void ShowTalents() => Select(2);
        public void ShowPets() => Select(3);
        private void ShowEggResearch()
        {
            ShowResearch();
            researchMap.GetComponent<CursorHunter.Progression.ResearchPrototype.ResearchTestMap>().FocusDragonEgg();
        }
        public void ShowFields() => ShowWorld();
        public void LeaveWorld() => Select(beforeWorld);
        public void ShowWorld() => Select(4);
        public void StartBattle() { if (huntManager != null) huntManager.BeginPrototypeRun(); }
        public void StartBoss() { if (huntManager != null) huntManager.BeginBossRun(); }

        private void ShowContentsInfo()
        {
            if (contentsPopup == null || (app != null && app.CurrentScreen != UiScreenId.Trait)) return;
            string content = selected switch
            {
                0 => "research",
                1 => "relic",
                2 => "trait",
                4 => "stage",
                _ => null
            };
            if (content != null)
                contentsPopup.Show(Resources.Load<TutorialContentDefinition>(TutorialContentDefinition.ResourceFolder + "/tutorial." + content));
        }

        // The scene's LocalizeStringEvent supplies the name again when the language changes.
        public void ShowBattleWorldName(string localizedName) =>
            battleWorldLabel.GetComponent<TMP_Text>().text = $"[{localizedName}]";

        private void RefreshBattleDestinations()
        {
            if (bottomMenu == null || !bottomMenu.activeInHierarchy) return;
            if (raidStageLabel != null && huntManager != null)
            {
                raidStageLabel.StringReference.Arguments = new object[] { huntManager.NextBossStage };
                raidStageLabel.RefreshString();
            }
            if (battleWorldLabel != null && progression != null)
                battleWorldLabel.SetEntry(progression.SelectedWorldStage.textKey + ".name");
        }
        private void Select(int section)
        {
            if (contentsPopup != null) contentsPopup.Hide();
            if (section == 4 && selected != 4) beforeWorld = selected;
            selected = section;
            ApplyScreen(app == null || app.CurrentScreen == UiScreenId.Trait);
        }
        private void OnScreenChanged(UiScreenId previous, UiScreenId current)
        {
            if (previous == UiScreenId.Title && current == UiScreenId.Trait)
                selected = 0;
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
            if (visible) RefreshBattleDestinations();
            if (researchMap != null) researchMap.SetActive(visible && selected == 0);
            if (artifactCanvas != null) artifactCanvas.SetActive(visible && selected == 1);
            if (traitCardCanvas != null) traitCardCanvas.SetActive(visible && selected == 2);
            if (worldCanvas != null) worldCanvas.SetActive(visible && selected == 4);
            if (petCanvas != null) petCanvas.gameObject.SetActive(visible && selected == 3);
            if (contentsInfoButton != null) contentsInfoButton.gameObject.SetActive(selected != 3);
            if (visible && progression != null)
                progression.SetExternalMenuSection(selected == 1 || (selected == 2 && traitCardCanvas != null) || selected == 3 || selected == 4 ? 0 : selected);
            SetSelected(researchButton, selected == 0);
            SetSelected(relicButton, selected == 1);
            SetSelected(talentButton, selected == 2);
            SetSelected(petButton, selected == 3);
            SetSelected(worldButton, selected == 4);
        }
        private void SetSelected(Button button, bool isSelected)
        {
            if (button == null || button.image == null) return;
            Sprite sprite = isSelected ? selectedSprite : normalSprite;
            if (sprite != null) button.image.sprite = sprite;
        }
    }
}
