using System;using System.IO;using System.Linq;using System.Reflection;using UnityEngine;
public static class EconomyReceptionVerification {
 static readonly BindingFlags F=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
 static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
 static CasinoSession Session(string path){return new CasinoSession(path);}
 static bool Offer(CasinoSession s){var run=typeof(CasinoSession).GetProperty("Run",F).GetValue(s);return (bool)run.GetType().GetProperty("HasOffer",F).GetValue(run);}
 static void VerifyChipSprites()
 {
  var stackType = typeof(CasinoSession).Assembly.GetType("CasinoChipStack");
  var root = new GameObject("Chip verification", typeof(RectTransform));
  try
  {
   var stack = root.AddComponent(stackType);
   var setAmount = stackType.GetMethod("SetAmount", F);
   setAmount.Invoke(stack, new object[] { 10 });
   int small = root.GetComponentsInChildren<UnityEngine.UI.Image>().Length;
   setAmount.Invoke(stack, new object[] { 125 });
   var large = root.GetComponentsInChildren<UnityEngine.UI.Image>();
   Check(large.Length > small, "Actual chip pile increases with stake");
   foreach (string color in new[] { "RedChip", "GoldChip", "JadeChip" })
   {
    var texture = Resources.Load<Texture2D>("PixelCasino/" + color);
    Check(texture && large.Any(chip => chip.sprite && chip.sprite.texture == texture),
     "Chip stacks render the poker sprite for " + color);
   }
  }
  finally { UnityEngine.Object.DestroyImmediate(root); }
 }

 public static void Run(){
  DicePresentationVerification.Run();
  string path=Path.Combine(Path.GetTempPath(),"reception-ledger-"+Guid.NewGuid()+".json");var s=Session(path);
  Check(s.RecordPokerHand("a","table.poker",40,false,false,false)&&!Offer(s),"One hand must not end a reception");Check(s.RecordPokerHand("b","table.poker",60,false,false,false)&&!Offer(s),"Keep playing under profit target");
  var loaded=Session(path);Check(loaded.HouseProfit==100&&!Offer(loaded),"Pending reception persists");Check(loaded.RecordPokerHand("c","table.poker",100,false,false,false)&&Offer(loaded),"Reward exactly at cumulative goal");Check(loaded.Credits>=32,"Reception salary paid once");Check(loaded.HouseProfit==200&&!loaded.RecordPokerHand("c","table.poker",100,false,false,false),"Ledger idempotence");
  var departure=Session(Path.Combine(Path.GetTempPath(),"departure-"+Guid.NewGuid()+".json"));Check(departure.RecordPokerHand("leave","table.poker",5,false,false,false,true)&&Offer(departure),"Departure ends reception below goal");
  var roulette = Session(Path.Combine(Path.GetTempPath(), "roulette-reception-" + Guid.NewGuid() + ".json"));
  for (int i = 0; i < RouletteGame.SpinsPerRound; i++)
   Check(roulette.RecordRouletteSpin("spin-" + i, 10, false, 0) &&
    Offer(roulette) == (i == RouletteGame.SpinsPerRound - 1), "Roulette pays out after a complete series");
  var loss = Session(Path.Combine(Path.GetTempPath(), "losing-reception-" + Guid.NewGuid() + ".json"));
  int openingCredits = loss.Credits;
  Check(loss.RecordPokerHand("loss", "table.poker", -20, true, false, false, true)
   && Offer(loss) && loss.Credits == openingCredits + 50, "A completed losing poker reception pays its base wage");
  VerifyChipSprites();

  Debug.Log("ECONOMY_RECEPTION_PASS: multi-round rewards, persisted profit, departure, roulette, idempotence, proportional chip stacks");
 }
}
