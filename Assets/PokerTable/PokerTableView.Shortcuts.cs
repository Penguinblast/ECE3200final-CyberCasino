using System;
using UnityEngine;
using UnityEngine.UI;
namespace CyberCasino.Poker {
public sealed partial class PokerTableView {
    public Func<string,bool> ShortcutRequested;
    int selectedDeck=-1;bool lastA,lastD;float keyStart=-10;int firstKey;
    bool previousA,previousD;
    string keyboardHand;
    public bool WristVisible { get; private set; }
    RectTransform leftArm;CanvasGroup armGroup;CardDisplay wristCard;
    GameObject fan;readonly CardDisplay[] fanCards=new CardDisplay[7];
    void BuildShortcutVisuals(){
        leftArm=Place(layout,"Left wrist",-310,427,300,96);
        armGroup=leftArm.gameObject.AddComponent<CanvasGroup>();
        Block(leftArm,"Sleeve cloth",0,17,204,69,Rgb(0x253A4B));
        Block(leftArm,"Cuff",184,17,20,69,Gold);
        var palm=Block(leftArm,"Left hand",204,24,88,55,Rgb(0xD9AD8E));
        palm.raycastTarget=false;BindPointer(palm.gameObject,"stash",false); // Drop target only: never intercept card clicks.
        Block(leftArm,"Thumb",211,66,35,19,Rgb(0xD9AD8E));
        for(int i=0;i<4;i++)Block(leftArm,"Finger "+i,272,25+i*14,25-i*2,11,Rgb(0xE7BE9E));
        wristCard=BuildCard(leftArm,"Card from sleeve",219,-7,52,73,true);
        wristCard.Face.raycastTarget=true;
        BindPointer(wristCard.Root,"stash",true);
        var fanRoot=Panel(layout,"Seven card glance",420,418,497,112,Gold,PanelFill);fan=fanRoot.parent.gameObject;
        Label(fanRoot,"Glance hint","A + D: glance / release to close",7,0,480,20,14,Gold,TextAnchor.MiddleLeft,true);
        for(int i=0;i<7;i++){fanCards[i]=BuildCard(fanRoot,"Glance card "+i,10+i*68,23,55,76,true);fanCards[i].Face.raycastTarget=true;BindPointer(fanCards[i].Root,"top:"+i,true).CanBeDropTarget=false;}
        fan.SetActive(false);armGroup.alpha=0;armGroup.blocksRaycasts=false;
    }
    // Public seam allows editor tests to inject key states without moving the user's keyboard.
    public void ProcessDealerKeys(bool q,bool a,bool d){
        if(liveState==null||layout==null)return;
        if(IsPaused){q=a=d=false;}
        if(leftArm==null)BuildShortcutVisuals();
        settingsButton.transform.SetAsLastSibling();
        if(IsPaused)settingsOverlay.transform.SetAsLastSibling();
        if(keyboardHand!=liveState.HandId){selectedDeck=-1;previousA=previousD=false;firstKey=0;keyboardHand=liveState.HandId;}
        bool pressA=a&&!previousA,pressD=d&&!previousD;
        if(pressA&&pressD){if(liveState.CanOperate&&!TechniqueInProgress)ShortcutRequested?.Invoke("peek7");firstKey=0;}
        else if(pressA&&firstKey==2&&Time.unscaledTime-keyStart<.6f){if(liveState.CanOperate&&!TechniqueInProgress)ShortcutRequested?.Invoke("bottom7");firstKey=0;}
        else if(pressD&&firstKey==1&&Time.unscaledTime-keyStart<.6f){if(liveState.CanOperate&&!TechniqueInProgress)ShortcutRequested?.Invoke("peek7");firstKey=0;}
        else if(pressA||pressD){firstKey=pressA?1:2;keyStart=Time.unscaledTime;}
        previousA=a;previousD=d;
        bool showWrist=q&&!IsPaused&&liveState.CanOperate;
        WristVisible=showWrist;
        float blend=1-Mathf.Exp(-18*Time.unscaledDeltaTime);
        leftArm.anchoredPosition=Vector2.Lerp(leftArm.anchoredPosition,new Vector2(showWrist?-5:-310,-427),blend);
        armGroup.alpha=showWrist?1:Mathf.Lerp(armGroup.alpha,0,blend);armGroup.blocksRaycasts=showWrist;
        RenderCard(wristCard,showWrist?liveState.StashCard:default(PokerCard));
        wristCard.Root.SetActive(showWrist&&liveState.StashPresent);
        bool showFan=false;
        fan.SetActive(showFan);
        if(showFan)for(int i=0;i<7;i++)RenderCard(fanCards[i],At(liveState.TopDeck,i));
    }
    void UpdateDealerKeys(){
        if (liveState != null && liveState.Preparing && liveState.CanOperate && !TechniqueInProgress && Input.GetKeyDown(KeyCode.R))
            SkillRequested?.Invoke("shuffle");
        bool a=Input.GetKey(KeyCode.A),d=Input.GetKey(KeyCode.D);
        if (selectedDeck >= 0 && firstKey != 0 && Time.unscaledTime - keyStart > .6f && !a && !d)
        {
            int target = selectedDeck + (firstKey == 1 ? -1 : 1);
            if (!TechniqueInProgress && target >= 0 && target < 7 &&
                GestureRequested != null && GestureRequested("top:" + selectedDeck, "top:" + target, false))
            {
                if (TechniqueQte == null) selectedDeck = target;
                else TechniqueQte.AfterSuccess(() => selectedDeck = target);
            }
            firstKey = 0;
        }
        lastA=a;lastD=d;ProcessDealerKeys(Input.GetKey(KeyCode.Q),a,d);
    }
}
}
