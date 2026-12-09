using System;
using UnityEngine;
using UnityEngine.UI;
using static CasinoLanguage;
namespace CyberCasino.Poker {
public sealed partial class PokerTableView {
    public Func<string,string,bool,bool> GestureRequested;
    PokerTableState liveState;
    int pendingSequence;bool pendingExchange;string previousOperation,pendingHand;RectTransform pendingFrom,pendingTo;
    CardDisplay sleeveCard;Text trackingText,allyText;
    readonly Button[] allyButtons=new Button[6];
    readonly Button[] topSlots = new Button[7];
    readonly CardDisplay[] deckTop=new CardDisplay[7],deckBottom=new CardDisplay[7];
    readonly Text[] topNumbers=new Text[7];
    readonly System.Collections.Generic.Dictionary<string,Button> deckActions = new System.Collections.Generic.Dictionary<string,Button>();
    const string GestureInstructions = "Click a card: timed peek\nRight-click a known card: mark\nDrag to next guest: deal\nDrag onto a card: swap\nDrag to sleeve: store / exchange\nDrag first five cards: rearrange";
    bool showTools;
    Text gestureHelp, deckHeading, bottomHeading, sleeveHeading;
    Text operationText, progressText;
    RectTransform operationFill;
    void RenderDeckWindow(PokerTableState state) {
        if (state.TopDeck == null || state.TopDeck.Length == 0) return;
        if(previousOperation!="Idle" && state.ActiveOperation=="Idle" && state.CompletedActions>pendingSequence && state.CanOperate && pendingHand==state.HandId && pendingFrom!=null && pendingTo!=null){
            Vector3 a=pendingFrom.position,b=pendingTo.position;
            var motion=pendingTo.GetComponent<DealerCardReveal>();if(motion==null)motion=pendingTo.gameObject.AddComponent<DealerCardReveal>();motion.SlideFrom(a);
            if(pendingExchange){var back=pendingFrom.GetComponent<DealerCardReveal>();if(back==null)back=pendingFrom.gameObject.AddComponent<DealerCardReveal>();back.SlideFrom(b);}
            pendingFrom=pendingTo=null;
        }
        if((previousOperation!="Idle"&&state.ActiveOperation=="Idle"&&state.CompletedActions==pendingSequence)||state.HandId!=pendingHand || (!state.CanOperate && state.ActiveOperation=="Idle"))pendingFrom=pendingTo=null;
        previousOperation=state.ActiveOperation;
        liveState=state;
        if (operationText == null) BuildDeckWindow();
        RenderCard(sleeveCard,state.StashPresent?state.StashCard:default(PokerCard));
        deckHeading.text = T("DECK: click / drag / right-click");
        bottomHeading.text = T("BOTTOM 7: bottom card is left");
        sleeveHeading.text = T("SLEEVE");
        gestureHelp.text = string.IsNullOrEmpty(state.TableTip) ? T(GestureInstructions) : state.TableTip + "\n" + T(GestureInstructions);
        trackingText.text = T("Right-click a known deck card: mark it") + "\n" + (state.Tracking ?? "");
        allyText.text = state.PartnerAvailable ? F("ALLY: {0} | cover {1}s", T(state.PartnerIntent), state.CoverSeconds.ToString("F1")) : T("No ally assigned");
        foreach(var b in allyButtons)b.interactable=state.CanOperate&&state.PartnerAvailable;
        for (int i=0;i<7;i++) {
            var card=At(state.TopDeck,i);
            RenderCard(deckTop[i],card);
            RenderCard(deckBottom[i],At(state.BottomDeck,i));
            bool revealing=state.ActiveOperation=="PeekSeven" || (state.ActiveOperation=="PeekThree"&&i<3) || (state.ActiveOperation=="PeekOne"&&i==state.ActiveIndex);
            topNumbers[i].color=revealing?Gold:Muted;
            deckTop[i].Root.GetComponent<Image>().color=revealing?Gold:Edge;
            deckBottom[i].Root.GetComponent<Image>().color=state.ActiveOperation=="PeekBottom"&&i==0?Gold:Edge;
            topSlots[i].interactable=state.CanOperate && i<(state.TopDeck == null?0:state.TopDeck.Length);

        }
        foreach(var pair in deckActions){pair.Value.gameObject.SetActive(showTools && ToolVisible(pair.Key, state));pair.Value.interactable=state.CanOperate && (pair.Key!="distract" || (state.DistractionsLeft>0 && state.DistractionRemaining<=0));}
        gestureHelp.gameObject.SetActive(!showTools);
        operationText.text=state.Operation ?? "";
        bool active=!string.IsNullOrEmpty(state.ActiveOperation)&&state.ActiveOperation!="Idle";
        progressText.text = active
            ? T(state.ActiveOperation).ToUpperInvariant() + "  " + Mathf.RoundToInt(state.ActionProgress * 100) + "%"
            : state.DistractionsLeft > 0 && state.DistractionRemaining > 0
                ? F("DISTRACTION RECHARGES IN {0}s", Mathf.CeilToInt(state.DistractionRemaining))
                : F("READY | distractions: {0}", state.DistractionsLeft);
        operationFill.sizeDelta=new Vector2(282*Mathf.Clamp01(active?state.ActionProgress:0),6);
    }
    static bool ToolVisible(string key, PokerTableState state)
    {
        if (!state.Guided) return true;
        if (state.Preparing) return key == "peek3" || key == "cut";
        if (state.NextDealSeat >= 0) return key == "peek3" || key == "second" || key == "bottom";
        if (state.CommunityCards.Length == 0) return key == "peekHole" || key == "distract";
        return true;
    }

    static string DeckLabel(PokerCard card) {
        return card.Visibility==PokerCardVisibility.FaceDown?"??":string.IsNullOrEmpty(card.Rank)?"-":card.Rank+SuitSymbols[(int)card.Suit];
    }
    void BindCard(CardDisplay display,string command) {
        display.Face.raycastTarget=true;
        BindPointer(display.Root,command,true);
    }
    void BindPointer(GameObject root,string id,bool draggable){
        var pointer=root.AddComponent<DealerCardPointer>();pointer.Id=id;pointer.Draggable=draggable;pointer.RegisterDropTarget();
        pointer.Context=()=>liveState?.HandId;
        pointer.Allowed=()=>!pauseInput&&liveState!=null&&liveState.CanOperate;
        pointer.Click=(key,right)=>{
            if(key.StartsWith("top:"))SkillRequested?.Invoke((right?"markAt:":"peekAt:")+key.Substring(4));
            else if(key.StartsWith("hole:"))SkillRequested?.Invoke("peekHoleAt:"+key.Substring(5));
            else if(key=="stash")SkillRequested?.Invoke("peekStash");
            else if(key=="bottom:0")SkillRequested?.Invoke("peekBottom");
        };
        pointer.Drop=(source,target,shake)=>{
            string animationTarget=target;
            pendingExchange=target.StartsWith("top:")||target=="stash";
            if(target.StartsWith("seat:")){int seat=int.Parse(target.Substring(5));animationTarget="hole:"+seat+":"+liveState.Seats[seat].HoleCards.Length;}
            if(target.StartsWith("hole:")){var parts=target.Split(':');pendingExchange=liveState.Seats[int.Parse(parts[1])].HoleCards.Length>int.Parse(parts[2]);}
            if(target.StartsWith("board:"))pendingExchange=liveState.CommunityCards.Length>int.Parse(target.Substring(6));
            bool ok=GestureRequested!=null&&GestureRequested(source,target,shake);
            if(ok){var list=layout.GetComponentsInChildren<DealerCardPointer>();foreach(var item in list){if(item.Id==source)pendingFrom=(RectTransform)item.transform;if(item.Id==animationTarget)pendingTo=(RectTransform)item.transform;}pendingHand=liveState.HandId;pendingSequence=liveState.CompletedActions;}
            return ok;
        };
    }
    void BuildDeckWindow() {
        var panel=Panel(layout,"Live deck window",930,220,296,316,Gold,PanelFill);
        deckHeading = Label(panel,"Top heading","DECK: click / drag / right-click",6,0,216,20,13,Gold,TextAnchor.MiddleLeft);
        for(int i=0;i<7;i++) {
            int index=i;
            topNumbers[i]=Label(panel,"Top index "+i,(i+1).ToString(),5+i*41,17,35,12,10,Muted,TextAnchor.MiddleCenter);
            deckTop[i]=BuildCard(panel,"Top card "+i,5+i*41,30,35,44,true);
            topSlots[i]=deckTop[i].Root.AddComponent<Button>();topSlots[i].targetGraphic=deckTop[i].Face;
            deckTop[i].Face.raycastTarget=true;BindPointer(deckTop[i].Root,"top:"+index,true);
            deckBottom[i]=BuildCard(panel,"Bottom card "+i,5+i*41,95,35,39,true);
            deckBottom[i].Face.raycastTarget=true;BindPointer(deckBottom[i].Root,"bottom:"+index,true);

        }
        bottomHeading = Label(panel,"Bottom heading","BOTTOM 7: bottom card is left",6,71,282,20,13,Gold,TextAnchor.MiddleLeft);
        MakeButton(panel,"Tools",228,0,60,18,()=>{showTools=!showTools;foreach(var tool in deckActions)tool.Value.gameObject.SetActive(showTools && (liveState == null || ToolVisible(tool.Key, liveState)));gestureHelp.gameObject.SetActive(!showTools);});
        gestureHelp=Label(panel,"Mouse controls",GestureInstructions,6,138,282,116,14,Muted,TextAnchor.UpperLeft);
        string[] ids={"peek3","peekBottom","second","bottom","cut","peek7","bury","exchange","peekHole","distract"};
        string[] names={"Peek top 3","Peek bottom","Deal second","Deal bottom","Cut at 7","Peek top 7","Bury top","Swap top/bottom","Peek hole card","Distract (-8)"};
        for(int i=0;i<ids.Length;i++){string id=ids[i];deckActions[id]=MakeButton(panel,names[i],5+(i%2)*143,138+(i/2)*24,138,22,()=>SkillRequested?.Invoke(id));}
        progressText=Label(panel,"Action progress","",5,259,282,22,14,Gold,TextAnchor.MiddleLeft,true);
        var track=Block(panel,"Progress track",5,283,282,6,Edge);
        operationFill=Block(track.rectTransform,"Progress",0,0,0,6,Gold).rectTransform;
        operationText=Label(panel,"Operation","",5,291,282,23,11,Ink,TextAnchor.UpperLeft);
        var tray=Panel(layout,"Dealer sleeve and ally",58,357,340,175,Edge,PanelFill);
        sleeveHeading = Label(tray,"Sleeve heading","SLEEVE",8,2,65,20,13,Gold,TextAnchor.MiddleLeft,true);
        sleeveCard=BuildCard(tray,"Sleeve slot",8,25,52,73,true);BindCard(sleeveCard,"stash");
        trackingText=Label(tray,"Tracking","",70,24,260,49,12,Ink,TextAnchor.UpperLeft);
        allyText=Label(tray,"Ally status","",70,76,260,25,12,Gold,TextAnchor.MiddleLeft);
        string[] allyIds={"report","cover","signal:0","signal:1","signal:2","signal:3"};
        string[] allyNames={"Report","Cover","Hold","Call","Raise","Fold"};
        for(int i=0;i<6;i++){string id=allyIds[i];allyButtons[i]=MakeButton(tray,allyNames[i],8+(i%3)*108,109+(i/3)*29,102,25,()=>SkillRequested?.Invoke(id));}
        for(int seat=0;seat<3;seat++){
            var hit=Block(seats[seat].Root,"Deal target",0,0,240,130,new Color(0,0,0,0));hit.raycastTarget=true;BindPointer(hit.gameObject,"seat:"+seat,false);
            for(int c=0;c<2;c++)BindCard(seats[seat].HoleCards[c],"hole:"+seat+":"+c);
        }
        for(int i=0;i<cards.Length;i++)BindCard(cards[i],"board:"+i);
    }
}
}
