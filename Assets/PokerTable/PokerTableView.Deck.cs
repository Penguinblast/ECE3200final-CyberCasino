using System;
using UnityEngine;
using UnityEngine.UI;
namespace CyberCasino.Poker {
public sealed partial class PokerTableView {
    public Func<string,string,bool,bool> GestureRequested;
    PokerTableState liveState;

    Text firstDealHint;
    Text trackingText,allyText;
    readonly Button[] allyButtons=new Button[6];
    readonly Button[] topSlots = new Button[7];
    readonly CardDisplay[] deckTop=new CardDisplay[7],deckBottom=new CardDisplay[7];
    readonly GameObject[] topFrames = new GameObject[PokerTableState.DealDepth];
    readonly GameObject[] bottomFrames = new GameObject[PokerTableState.DealDepth];
    const int TopX = 12, BottomX = 533, CardPitch = 71, CardY = 36;

    static GameObject DealFrame(CardDisplay display)
    {
        var border = Place(display.Root.transform as RectTransform, "Available to deal", 0, 0, 66, 90);
        Color yellow = new Color32(255, 224, 66, 255);
        Block(border, "Top", -2, -2, 70, 5, yellow);
        Block(border, "Base", -2, 87, 70, 5, yellow);
        Block(border, "Left", -2, 3, 5, 84, yellow);
        Block(border, "Right", 63, 3, 5, 84, yellow);
        return border.gameObject;
    }

    readonly System.Collections.Generic.Dictionary<string,Button> deckActions = new System.Collections.Generic.Dictionary<string,Button>();
    Text gestureHelp;RectTransform deckPanel;
    Text operationText, progressText;
    RectTransform operationFill;
    void RenderDeckWindow(PokerTableState state) {
        liveState=state;
        if (operationText == null) BuildDeckWindow();
        bool showTip = state.CanOperate && !TechniqueInProgress && !string.IsNullOrEmpty(state.TableTip)
            && (state.Guided || state.Preparing || state.NextDealSeat >= 0);
        firstDealHint.gameObject.SetActive(showTip);
        if (showTip) firstDealHint.text = state.TableTip;
        trackingText.text=CasinoLanguage.Dynamic(state.Tracking??"");
        allyText.text=state.PartnerAvailable?CasinoLanguage.F("Ally: {0} | cover {1}s",CasinoLanguage.T(state.PartnerIntent),state.CoverSeconds.ToString("F1")):CasinoLanguage.T("No ally at this table");
        foreach(var b in allyButtons)b.interactable=state.CanOperate&&state.PartnerAvailable;
        for (int i=0;i<7;i++) {
            var card=At(state.TopDeck,i);
            RenderCard(deckTop[i],card);
            RenderCard(deckBottom[i],At(state.BottomDeck,i));
            bool ready = state.CanOperate && state.CanDealFromDeck && !TechniqueInProgress;
            if (i < topFrames.Length)
            {
                topFrames[i].SetActive(ready && i < (state.TopDeck?.Length ?? 0));
                bottomFrames[i].SetActive(ready && i < (state.BottomDeck?.Length ?? 0));
            }
            ((RectTransform)deckTop[i].Root.transform).anchoredPosition =
                new Vector2(TopX + i * CardPitch, selectedDeck == i ? -23 : -CardY);
            topSlots[i].interactable=state.CanOperate && i<(state.TopDeck == null?0:state.TopDeck.Length);

        }
        foreach(var pair in deckActions){pair.Value.gameObject.SetActive(false);pair.Value.interactable=state.CanOperate && (pair.Key!="distract" || state.DistractionsLeft>0)&&((pair.Key!="shuffle"&&pair.Key!="preserve")||state.Preparing);}
        deckPanel.sizeDelta=new Vector2(1038,140);
        ((RectTransform)deckPanel.parent).sizeDelta=new Vector2(1040,142);
        foreach(var tool in deckActions.Values)tool.gameObject.SetActive(false);
        gestureHelp.gameObject.SetActive(false);
        operationText.text="";
        bool active=!string.IsNullOrEmpty(state.ActiveOperation)&&state.ActiveOperation!="Idle";
        progressText.text="";
        operationFill.gameObject.SetActive(false);
    }
    static string DeckLabel(PokerCard card) {
        return card.Visibility==PokerCardVisibility.FaceDown?"??":string.IsNullOrEmpty(card.Rank)?"-":card.Rank+SuitSymbols[(int)card.Suit];
    }
    void BindCard(CardDisplay display,string command) {
        display.Face.raycastTarget=true;
        BindPointer(display.Root,command,true);
    }
    DealerCardPointer BindPointer(GameObject root,string id,bool draggable){
        var pointer=root.AddComponent<DealerCardPointer>();pointer.Id=id;pointer.Draggable=draggable;pointer.RegisterDropTarget();
        pointer.Context=()=>liveState?.HandId;
        pointer.Allowed=()=>!IsPaused&&!pauseInput&&!TechniqueInProgress&&liveState!=null&&liveState.CanOperate&&(id!="stash"||WristVisible);
        pointer.Click=(key,right)=>{
            if (key.StartsWith("top:"))
            {
                int position = int.Parse(key.Substring(4));
                if (!right) { selectedDeck = position; return; }
                SkillRequested?.Invoke((At(liveState.TopDeck, position).Visibility == PokerCardVisibility.FaceUp ?
                    "markAt:" : "peekAt:") + position);
            }
            else if(key.StartsWith("hole:"))SkillRequested?.Invoke("peekHoleAt:"+key.Substring(5));
            else if(key=="stash")SkillRequested?.Invoke("peekStash");
            else if(key=="bottom:0")SkillRequested?.Invoke("peekBottom");
        };
        pointer.Drop=(source,target,shake)=>{
            string animationTarget=target;
            bool exchange=target.StartsWith("top:")||target=="stash";
            if(target.StartsWith("seat:")){int seat=int.Parse(target.Substring(5));animationTarget="hole:"+seat+":"+liveState.Seats[seat].HoleCards.Length;}
            if(target.StartsWith("hole:")){var parts=target.Split(':');exchange=liveState.Seats[int.Parse(parts[1])].HoleCards.Length>int.Parse(parts[2]);}
            if(target.StartsWith("board:"))exchange=liveState.CommunityCards.Length>int.Parse(target.Substring(6));
            RectTransform from=(RectTransform)root.transform,to=null;
            foreach(var item in layout.GetComponentsInChildren<DealerCardPointer>())if(item.Id==animationTarget&&item.CanBeDropTarget)to=(RectTransform)item.transform;
            Vector3 fromPosition=from.position,toPosition=to==null?fromPosition:to.position;
            bool ok=GestureRequested!=null&&GestureRequested(source,target,shake);
            if (ok && to != null)
            {
                void Animate()
                {
                    if (to && to.gameObject.activeInHierarchy) Slide(to, fromPosition);
                    if (exchange && from && from.gameObject.activeInHierarchy) Slide(from, toPosition);
                }
                if (TechniqueQte == null) Animate();
                else TechniqueQte.AfterSuccess(Animate);
            }
            return ok;
        };
        return pointer;
    }
    static void Slide(RectTransform card, Vector3 from)
    {
        var motion = card.GetComponent<DealerCardReveal>();
        if (motion == null) motion = card.gameObject.AddComponent<DealerCardReveal>();
        motion.SlideFrom(from);
    }
    void BuildDeckWindow() {
        var panel=Panel(layout,"Live deck window",120,580,1040,142,Gold,PanelFill);deckPanel=panel;
        Block(panel, "Center brass", 518, 12, 2, 116, Edge);
        Label(panel,"Top heading","DECK",14,0,216,20,13,Gold,TextAnchor.MiddleLeft);
        for(int i=0;i<7;i++) {
            int index=i;
            deckTop[i]=BuildCard(panel,"Top card "+i,TopX+i*CardPitch,CardY,66,90,true);
            topSlots[i]=deckTop[i].Root.AddComponent<Button>();topSlots[i].targetGraphic=deckTop[i].Face;
            deckTop[i].Face.raycastTarget=true;BindPointer(deckTop[i].Root,"top:"+index,true);
            deckBottom[i]=BuildCard(panel,"Bottom card "+i,BottomX+i*CardPitch,CardY,66,90,true);
            if (i < topFrames.Length)
            {
                topFrames[i] = DealFrame(deckTop[i]);
                bottomFrames[i] = DealFrame(deckBottom[i]);
            }
            deckBottom[i].Face.raycastTarget=true;BindPointer(deckBottom[i].Root,"bottom:"+index,true);

        }
        Label(panel,"Bottom heading","BOTTOM 7",BottomX,0,282,20,13,Gold,TextAnchor.MiddleLeft);
        firstDealHint = Label(panel, "First deal", "", 0, -57, 1036, 32, 18, Ink, TextAnchor.MiddleCenter, true);
        firstDealHint.raycastTarget = false;
        gestureHelp=Label(panel,"Mouse controls","A + D: reveal top 7 immediately\nHold Q: extend left wrist / card\nShake a dragged card: sleeve it\nClick a card: instant peek\nDrag to guest / card: deal / swap\nAll skills deduct time instantly",6,138,282,116,14,Muted,TextAnchor.UpperLeft);
        string[] ids={"peek3","peekBottom","cut","peek7","bury","exchange","peekHole","distract","shuffle","preserve"};
        string[] names={"Peek top 3","Peek bottom","Cut at 7","Peek top 7","Bury top","Swap top/bottom","Peek hole card","Distract (-8)","Shuffle","Keep top 5"};
        for(int i=0;i<ids.Length;i++){string id=ids[i];deckActions[id]=MakeButton(panel,names[i],5+(i%2)*143,138+(i/2)*24,138,22,()=>SkillRequested?.Invoke(id));}
        progressText=Label(panel,"Action progress","",5,259,282,22,14,Gold,TextAnchor.MiddleLeft,true);
        var track=Block(panel,"Progress track",5,283,282,6,Edge);track.gameObject.SetActive(false);
        operationFill=Block(track.rectTransform,"Progress",0,0,0,6,Gold).rectTransform;
        operationText=Label(panel,"Operation","",5,291,282,23,11,Ink,TextAnchor.UpperLeft);
        var tray=Panel(layout,"Dealer sleeve and ally",58,357,340,175,Edge,PanelFill);
        tray.parent.gameObject.SetActive(false);
        Label(tray,"Sleeve heading","ALLY & MARKS",8,2,65,20,13,Gold,TextAnchor.MiddleLeft,true);
        trackingText=Label(tray,"Tracking","",8,26,320,49,12,Ink,TextAnchor.UpperLeft);
        allyText=Label(tray,"Ally status","",8,76,320,25,12,Gold,TextAnchor.MiddleLeft);
        string[] allyIds={"report","cover","signal:0","signal:1","signal:2","signal:3"};
        string[] allyNames={"Report","Cover","Hold","Call","Raise","Fold"};
        for(int i=0;i<6;i++){string id=allyIds[i];allyButtons[i]=MakeButton(tray,allyNames[i],8+(i%3)*108,109+(i/3)*29,102,25,()=>SkillRequested?.Invoke(id));}
        for(int seat=0;seat<3;seat++){
            var hit=Block(seats[seat].Root,"Deal target",0,0,240,165,new Color(0,0,0,0));hit.raycastTarget=false;BindPointer(hit.gameObject,"seat:"+seat,false);
            var ally=hit.gameObject.AddComponent<AllyGesture>();int guestIndex=seat;ally.Trigger=()=>{if(!IsPaused&&liveState!=null&&liveState.Seats[guestIndex].IsPartner)SkillRequested?.Invoke("cover");};
            for(int c=0;c<2;c++)BindCard(seats[seat].HoleCards[c],"hole:"+seat+":"+c);
        }
        for(int i=0;i<cards.Length;i++)BindCard(cards[i],"board:"+i);
    }
}
}
