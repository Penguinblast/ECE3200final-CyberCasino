using System;
using UnityEngine;
using UnityEngine.UI;
namespace CyberCasino.Poker {
public sealed partial class PokerTableView {
    readonly Button[] topSlots = new Button[7];
    readonly Text[] bottomSlots = new Text[7];
    Text operationText;
    void RenderDeckWindow(PokerTableState state) {
        if (operationText == null) BuildDeckWindow();
        for (int i=0;i<7;i++) {
            var card=At(state.TopDeck,i);
            topSlots[i].GetComponentInChildren<Text>().text=(i+1)+"\n"+DeckLabel(card);
            topSlots[i].interactable=i<(state.TopDeck == null?0:state.TopDeck.Length);
            bottomSlots[i].text=(i+1)+"\n"+DeckLabel(At(state.BottomDeck,i));
        }
        operationText.text=state.Operation ?? "";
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
        var panel=Panel(layout,"Live deck window",930,250,296,286,Gold,PanelFill);
        Label(panel,"Top heading","TOP 7: next card is left",6,0,282,20,13,Gold,TextAnchor.MiddleLeft);
        for(int i=0;i<7;i++) {
            int index=i;
            topSlots[i]=MakeButton(panel,"?",5+i*41,23,38,45,()=>SkillRequested?.Invoke("top:"+index));
            bottomSlots[i]=Label(panel,"Bottom "+i,"?",5+i*41,94,38,40,13,Ink,TextAnchor.MiddleCenter);
        }
        Label(panel,"Bottom heading","BOTTOM 7: bottom card is left",6,71,282,20,13,Gold,TextAnchor.MiddleLeft);
        string[] ids={"peek3","peekBottom","second","bottom","cut"};
        string[] names={"Peek top 3","Peek bottom","Deal second","Deal bottom","Cut at 7"};
        for(int i=0;i<ids.Length;i++){string id=ids[i];MakeButton(panel,names[i],5+(i%2)*143,138+(i/2)*29,138,26,()=>SkillRequested?.Invoke(id));}
        operationText=Label(panel,"Operation","",5,226,282,55,13,Ink,TextAnchor.UpperLeft);
        for(int seat=0;seat<3;seat++)for(int c=0;c<2;c++)BindCard(seats[seat].HoleCards[c],"hole:"+seat+":"+c);
        for(int i=0;i<cards.Length;i++)BindCard(cards[i],"board:"+i);
    }
}
}
