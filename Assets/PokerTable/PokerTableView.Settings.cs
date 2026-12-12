using UnityEngine;
using UnityEngine.UI;
namespace CyberCasino.Poker {
public sealed partial class PokerTableView {
    public bool IsPaused { get; private set; }
    internal System.Action SettingsRequested;
    GameObject settingsOverlay,inspectionControls;
    Button settingsButton;Text settingsBody;
    string settingsPage="TECHNIQUES_HELP";float priorTimeScale=1;
    void BuildSettings(){
        settingsButton=MakeButton(layout,"",1178,18,44,44,()=>{ if(SettingsRequested==null) ToggleSettings(); else SettingsRequested(); },true);
        var icon=Block((RectTransform)settingsButton.transform,"Gear icon",7,7,30,30,Color.white);icon.sprite=CasinoGear.Icon;
        var shade=Block(layout,"Pause overlay",0,0,1280,720,new Color(0,0,0,.82f));
        shade.raycastTarget=true;settingsOverlay=shade.gameObject;
        var box=Panel(shade.rectTransform,"Settings menu",120,85,1040,550,Gold,PanelFill);
        Label(box,"Paused heading","PAUSED",26,15,500,40,27,Gold,TextAnchor.MiddleLeft,true);
        MakeButton(box,"Resume",818,20,190,36,()=>SetPaused(false),true);
        languageButton.transform.SetParent(box,false);
        ((RectTransform)languageButton.transform).anchoredPosition=new Vector2(26,-73);
        lobbyButton.transform.SetParent(box,false);
        ((RectTransform)lobbyButton.transform).anchoredPosition=new Vector2(817,-73);
        lobbyButton.onClick.RemoveAllListeners();
        lobbyButton.onClick.AddListener(()=>{SetPaused(false);lobbyAction?.Invoke();});
        MakeButton(box,"Techniques",26,129,250,37,()=>ShowSettingsPage("TECHNIQUES_HELP"));
        MakeButton(box,"Hand rankings",291,129,250,37,()=>ShowSettingsPage("HAND_RANKS_HELP"));
        settingsBody=Label(box,"Help content","",27,182,980,348,19,Ink,TextAnchor.UpperLeft);
        settingsOverlay.SetActive(false);
    }
    public void ToggleSettings(){EnsureLayout();SetPaused(!IsPaused);}
    void ShowSettingsPage(string page){settingsPage=page;settingsBody.text=SettingsText(page);}
    internal static string SettingsText(string page)
    {
        if (page == "HAND_RANKS_HELP" && !CasinoLanguage.Chinese)
            return "Use the best five of seven cards. Strongest to weakest:\n\nStraight flush · Four of a kind · Full house · Flush · Straight\nThree of a kind · Two pair · One pair · High card\n\nAn ace can be high or low in a straight. Compare the ranked groups first, then the remaining cards. Identical best hands split the pot.";
        if (page != "TECHNIQUES_HELP" || CasinoLanguage.Chinese) return CasinoLanguage.T(page);
        return "The orange star marks the dealer. The glowing oval marks the next guest to receive a card.\nPress R to shuffle during prep. Drag a card to that guest or the next board slot. Betting starts automatically.\nPeeking: A then D reveals the top seven; D then A reveals the bottom seven. Click a hidden hole or sleeve card to peek.\nSleeve: hold Q to extend your wrist. Shake a dragged card sideways twice to try storing it, or drag a sleeve card to swap or deal it.\nDeck: select a card and use A / D to reorder it. Drag a highlighted second or bottom card to attempt a controlled deal.\nTechniques: press the highlighted J, K or L before its ring drains. Hold when prompted. For precision, wait for green.\nOnly success applies the trick. Mistakes and timeouts raise suspicion. The hand clock runs during a technique.";
    }
    void SetPaused(bool paused){
        if(IsPaused==paused)return;
        if(paused){priorTimeScale=Time.timeScale;IsPaused=true;Time.timeScale=0;ProcessDealerKeys(false,false,false);}
        else{IsPaused=false;Time.timeScale=priorTimeScale;}
        settingsOverlay.SetActive(paused);
        if(paused){ShowSettingsPage(settingsPage);settingsOverlay.transform.SetAsLastSibling();}
    }
    GameObject inspectionDialog;
    void RenderInspection(bool active){
        if(inspectionDialog==null){
            var shade=Block(layout,"Inspection overlay",0,0,1280,720,new Color(0,0,0,.8f));shade.raycastTarget=true;
            inspectionDialog=shade.gameObject;
            var box=Panel(shade.rectTransform,"Inspection dialog",290,220,700,255,Gold,PanelFill);
            Label(box,"Heading","INSPECTION REQUESTED",24,20,650,35,24,Gold,TextAnchor.MiddleLeft,true);
            Label(box,"Explanation","The guest asks to see your sleeve. An empty sleeve clears the inspection. A hidden card ends the hand.",24,65,650,85,18,Ink,TextAnchor.UpperLeft);
            MakeButton(box,"Show sleeve",24,175,310,43,()=>SkillRequested?.Invoke("inspectContinue"),true);
            MakeButton(box,"Abort hand",355,175,310,43,()=>SkillRequested?.Invoke("abort"),true);
        }
        inspectionDialog.SetActive(active);
        if(active){ProcessDealerKeys(false,false,false);inspectionDialog.transform.SetAsLastSibling();settingsButton.transform.SetAsLastSibling();}
    }
    void OnDisable(){if(IsPaused){IsPaused=false;Time.timeScale=priorTimeScale;}if(settingsOverlay)settingsOverlay.SetActive(false);}
}
}
