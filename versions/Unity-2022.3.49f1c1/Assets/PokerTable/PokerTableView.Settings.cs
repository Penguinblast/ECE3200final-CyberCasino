using UnityEngine;
using UnityEngine.UI;
namespace CyberCasino.Poker {
public sealed partial class PokerTableView {
    readonly CasinoPauseMenu pauseMenu = new CasinoPauseMenu();
    public bool IsPaused => pauseMenu.IsOpen;
    Button settingsButton;

    void BuildSettings()
    {
        settingsButton = MakeButton(layout, "", 1178, 18, 44, 44, ToggleSettings, true);
        var icon = Block((RectTransform)settingsButton.transform, "Gear icon", 7, 7, 30, 30, Color.white);
        icon.sprite = CasinoGear.Icon;
    }

    public void ToggleSettings()
    {
        EnsureLayout();
        if (IsPaused) pauseMenu.Back();
        else
        {
            ProcessDealerKeys(false, false, false);
            pauseMenu.Open("table.poker", CasinoLanguage.T("TECHNIQUES_HELP") + "\n\n" +
                CasinoLanguage.T("HAND_RANKS_HELP"));
        }
        UpdatePauseInput();
    }

    void OnGUI()
    {
        if (!IsPaused) return;
        pauseMenu.Draw();
        if (!IsPaused) UpdatePauseInput();
    }

    void UpdatePauseInput()
    {
        if (layout == null) return;
        var group = layout.parent.GetComponent<CanvasGroup>();
        group.interactable = !IsPaused;
        group.blocksRaycasts = !IsPaused;
        if (IsPaused && UnityEngine.EventSystems.EventSystem.current)
            UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
    }

    GameObject inspectionDialog, inspectionControls;
    void RenderInspection(bool active){
        if(inspectionDialog==null){
            var shade=Block(layout,"Inspection overlay",0,0,1280,720,new Color(0,0,0,.8f));shade.raycastTarget=true;
            inspectionDialog=shade.gameObject;
            var box=Panel(shade.rectTransform,"Inspection dialog",290,220,700,255,Gold,PanelFill);
            Label(box,"Heading","INSPECTION REQUESTED",24,20,650,35,24,Gold,TextAnchor.MiddleLeft,true);
            Label(box,"Explanation","INSPECTION_PROTOTYPE_HELP",24,65,650,85,18,Ink,TextAnchor.UpperLeft);
            MakeButton(box,"Resume after inspection",24,175,310,43,()=>SkillRequested?.Invoke("inspectContinue"),true);
            MakeButton(box,"Abort hand",355,175,310,43,()=>SkillRequested?.Invoke("abort"),true);
        }
        inspectionDialog.SetActive(active);
        if(active){ProcessDealerKeys(false,false,false);inspectionDialog.transform.SetAsLastSibling();settingsButton.transform.SetAsLastSibling();}
    }
    void OnDisable()
    {
        pauseMenu.Close();
        UpdatePauseInput();
    }
}
}
