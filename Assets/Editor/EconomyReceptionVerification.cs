using System;using System.IO;using System.Linq;using System.Reflection;using UnityEngine;
public static class EconomyReceptionVerification {
 static readonly BindingFlags F=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
 static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
 static CasinoSession Session(string path){return new CasinoSession(path);}
 static bool Offer(CasinoSession s){var run=typeof(CasinoSession).GetProperty("Run",F).GetValue(s);return (bool)run.GetType().GetProperty("HasOffer",F).GetValue(run);}
 public static void Run(){
  DicePresentationVerification.Run();
  string path=Path.Combine(Path.GetTempPath(),"reception-ledger-"+Guid.NewGuid()+".json");var s=Session(path);
  Check(s.RecordPokerHand("a","table.poker",40,false,false,false)&&!Offer(s),"One hand must not end a reception");Check(s.RecordPokerHand("b","table.poker",60,false,false,false)&&!Offer(s),"Keep playing under profit target");
  var loaded=Session(path);Check(loaded.HouseProfit==100&&!Offer(loaded),"Pending reception persists");Check(loaded.RecordPokerHand("c","table.poker",100,false,false,false)&&Offer(loaded),"Reward exactly at cumulative goal");Check(loaded.Credits>=32,"Reception salary paid once");Check(loaded.HouseProfit==200&&!loaded.RecordPokerHand("c","table.poker",100,false,false,false),"Ledger idempotence");
  var departure=Session(Path.Combine(Path.GetTempPath(),"departure-"+Guid.NewGuid()+".json"));Check(departure.RecordPokerHand("leave","table.poker",5,false,false,false,true)&&Offer(departure),"Departure ends reception below goal");
  var roulette=Session(Path.Combine(Path.GetTempPath(),"roulette-reception-"+Guid.NewGuid()+".json"));for(int i=0;i<3;i++)Check(roulette.RecordRouletteSpin("spin-"+i,10,false,0)&&!Offer(roulette),"Three spins do not automatically end reception");
  var loss=Session(Path.Combine(Path.GetTempPath(),"losing-reception-"+Guid.NewGuid()+".json"));loss.RecordPokerHand("loss","table.poker",-20,true,false,false,true);Check(!Offer(loss),"Losing departures cannot farm upgrades");
  var chip=typeof(CasinoSession).Assembly.GetType("CasinoChipStack");var root=new GameObject("Chip verification",typeof(RectTransform));var component=root.AddComponent(chip);var set=chip.GetMethod("SetAmount",F);set.Invoke(component,new object[]{10});int small=root.GetComponentsInChildren<UnityEngine.UI.Image>().Length;set.Invoke(component,new object[]{125});int large=root.GetComponentsInChildren<UnityEngine.UI.Image>().Length;Check(large>small,"Actual chip pile increases with stake");UnityEngine.Object.DestroyImmediate(root);
  Debug.Log("ECONOMY_RECEPTION_PASS: multi-round rewards, persisted profit, departure, roulette, idempotence, proportional chip stacks");
 }
}
