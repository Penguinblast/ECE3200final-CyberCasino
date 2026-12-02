using System;
using UnityEngine;
using UnityEngine.UI;
using static CasinoLanguage;
namespace CyberCasino.Poker {
public sealed partial class PokerTableView {
    readonly Button[] topSlots = new Button[7];
    readonly Text[] bottomSlots = new Text[7];
    readonly System.Collections.Generic.Dictionary<string,Button> deckActions = new System.Collections.Generic.Dictionary<string,Button>();
    Text operationText, progressText;
    RectTransform operationFill;
    GameObject deckWindow;
    void RenderDeckWindow(PokerTableState state) {
        bool hasDeck = (state.TopDeck?.Length ?? 0) != 0 || (state.BottomDeck?.Length ?? 0) != 0;
        if (deckWindow) deckWindow.SetActive(hasDeck);
        if (!hasDeck) return;
        if (!deckWindow) BuildDeckWindow();
        for (int i=0;i<7;i++) {
            var card=At(state.TopDeck,i);
            topSlots[i].GetComponentInChildren<Text>().text=(i+1)+"\n"+DeckLabel(card);
            bool revealing=state.ActiveOperation=="PeekSeven" || (state.ActiveOperation=="PeekThree"&&i<3) || (state.ActiveOperation=="PeekOne"&&i==state.ActiveIndex);
            topSlots[i].GetComponentInChildren<Text>().color=revealing?Gold:card.Visibility==PokerCardVisibility.FaceUp?Ink:Muted;
            bottomSlots[i].color=state.ActiveOperation=="PeekBottom"&&i==0?Gold:Muted;
            topSlots[i].interactable=state.CanOperate && i<(state.TopDeck == null?0:state.TopDeck.Length);
            bottomSlots[i].text=(i+1)+"\n"+DeckLabel(At(state.BottomDeck,i));
        }
        foreach(var pair in deckActions) pair.Value.interactable=state.CanOperate && (pair.Key!="distract" || state.DistractionsLeft>0);
        operationText.text=state.Operation ?? "";
        bool active=!string.IsNullOrEmpty(state.ActiveOperation)&&state.ActiveOperation!="Idle";
        progressText.text = active
            ? T(state.ActiveOperation).ToUpperInvariant() + "  " + Mathf.RoundToInt(state.ActionProgress * 100) + "%"
            : F("READY | distractions: {0}", state.DistractionsLeft);
        operationFill.sizeDelta=new Vector2(282*Mathf.Clamp01(active?state.ActionProgress:0),6);
    }
    static string DeckLabel(PokerCard card) {
        return card.Visibility==PokerCardVisibility.FaceDown?"??":string.IsNullOrEmpty(card.Rank)?"-":card.Rank+SuitSymbols[(int)card.Suit];
    }
    void BindCard(CardDisplay display,string command) {
        var button=display.Root.AddComponent<Button>();
        button.targetGraphic=display.Face; display.Face.raycastTarget=true;
        button.onClick.AddListener(()=>SkillRequested?.Invoke(command));
    }
    void BuildDeckWindow() {
        var panel=Panel(layout,"Live deck window",930,220,296,316,Gold,PanelFill);
        deckWindow = panel.parent.gameObject;
        Label(panel,"Top heading","TOP 7: click 2 to reorder first 5",6,0,282,20,13,Gold,TextAnchor.MiddleLeft);
        for(int i=0;i<7;i++) {
            int index=i;
            topSlots[i]=MakeButton(panel,"?",5+i*41,23,38,45,()=>SkillRequested?.Invoke("top:"+index));
            bottomSlots[i]=Label(panel,"Bottom "+i,"?",5+i*41,94,38,40,13,Ink,TextAnchor.MiddleCenter);
        }
        Label(panel,"Bottom heading","BOTTOM 7: bottom card is left",6,71,282,20,13,Gold,TextAnchor.MiddleLeft);
        string[] ids={"peek3","peekBottom","second","bottom","cut","peek7","bury","exchange","peekHole","distract"};
        string[] names={"Peek top 3","Peek bottom","Deal second","Deal bottom","Cut at 7","Peek top 7","Bury top","Swap top/bottom","Peek hole card","Distract (-8)"};
        for(int i=0;i<ids.Length;i++){string id=ids[i];deckActions[id]=MakeButton(panel,names[i],5+(i%2)*143,138+(i/2)*24,138,22,()=>SkillRequested?.Invoke(id));}
        progressText=Label(panel,"Action progress","",5,259,282,22,14,Gold,TextAnchor.MiddleLeft,true);
        var track=Block(panel,"Progress track",5,283,282,6,Edge);
        operationFill=Block(track.rectTransform,"Progress",0,0,0,6,Gold).rectTransform;
        operationText=Label(panel,"Operation","",5,291,282,23,11,Ink,TextAnchor.UpperLeft);
        for(int seat=0;seat<3;seat++)for(int c=0;c<2;c++)BindCard(seats[seat].HoleCards[c],"hole:"+seat+":"+c);
        for(int i=0;i<cards.Length;i++)BindCard(cards[i],"board:"+i);
    }
}
}
