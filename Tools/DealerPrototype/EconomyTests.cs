using System;using System.Linq;using CyberCasino.GuestBehavior;using DealerPrototype;
class EconomyTests {
 static int checks;static void C(bool ok,string why){checks++;if(!ok)throw new Exception(why);}
 static int Bet(int cash,int net,int losses,int wins,int willing,WagerTraits traits){return GuestWagerEconomy.Recommend(500,cash,net,losses,wins,willing,traits,5);}
 static void Main(){
  int baseline=Bet(500,0,0,0,80,WagerTraits.None);
  C(Bet(600,100,0,2,96,WagerTraits.None)>baseline,"Profits increase stake");C(Bet(400,-100,2,0,40,WagerTraits.None)<baseline,"Losses reduce stake");
  C(Bet(500,0,0,0,80,WagerTraits.Bold)>Bet(500,0,0,0,80,WagerTraits.Miser),"Trait size difference");C(Bet(600,100,0,5,100,WagerTraits.Miser)>Bet(600,100,0,0,80,WagerTraits.Miser),"Miser changes after five wins");
  C(GuestWagerEconomy.ShouldLeave(500,400,3,0,WagerTraits.Cautious),"Cautious exits at three losses");C(!GuestWagerEconomy.ShouldLeave(500,400,3,0,WagerTraits.Gambler),"Gambler tolerates losses");
  for(int cash=0;cash<2000;cash+=7)C(GuestWagerEconomy.Recommend(500,cash,cash-500,2,0,60,WagerTraits.Bold,5)<=cash,"Affordability");
  var g=new DiceTableGame(5);g.GrantTestKit();for(int type=1;type<=4;type++)C(g.equipment.Count(x=>x==type)+g.sleeve.Count(x=>x==type)+g.reserveStock[type]==1,"Exactly one of each special die");C(!g.SelectReserve(1,1),"Cannot duplicate a sleeved die");C(g.SelectReserve(2,4)&&g.reserveStock[3]==1,"Inventory exchange returns old die");g.GrantTestKit();C(g.sleeve[2]==4,"Kit does not repeatedly refill");
  for(int seed=0;seed<100;seed++) {var d=new DiceTableGame(seed);int funds=d.Funds;C(d.BeginBetting(),"Start");while(d.betting)d.Tick(3);C(d.stakes[1]>d.stakes[0],"Wealthy stake greater than ally");d.Shake();d.Roll();d.Settle();C(d.Funds==funds,"Conservation");}
  var ended=new DiceTableGame(9);ended.BeginBetting();ended.ReplaceDie(0,2,.99f);C(ended.ReceptionEnded&&!ended.BeginBetting(),"Exposure ends reception");ended.NewReception();C(ended.BeginBetting(),"A new reception can start");
  int normalSix=0,weightedSix=0;
  for(int seed=0;seed<600;seed++){
   var normal=new DiceTableGame(seed);normal.BeginBetting();if(normal.dice[0]==6)normalSix++;
   var weighted=new DiceTableGame(seed);weighted.Equip(0,2);weighted.BeginBetting();if(weighted.dice[0]==6)weightedSix++;
   var repeated=new DiceTableGame(seed);repeated.Equip(0,1);repeated.BeginBetting();C(repeated.dice[0]>=3&&repeated.dice[0]<=5,"Repeated faces only yield 3/4/5");
  }
  C(weightedSix>normalSix*2,"Weighted die significantly favors six");
  var mechanical=new DiceTableGame(12);mechanical.Equip(0,3);mechanical.BeginBetting();while(mechanical.betting)mechanical.Tick(3);int sign=mechanical.dice[0]==6?-1:1;int expected=mechanical.dice[0]+sign;C(mechanical.Nudge(0,sign),"Mechanical control");mechanical.Shake();C(mechanical.dice[0]==expected,"Mechanical setting survives shake");
  var digital=new DiceTableGame(13);digital.Equip(0,4);digital.BeginBetting();while(digital.betting)digital.Tick(3);if(digital.dice[0]==6)C(digital.SetDigital(0,5),"Digital alternate target");C(digital.SetDigital(0,6),"Digital control");digital.Shake();C(digital.dice[0]==6,"Digital target survives shake");
  Console.WriteLine("PASS: "+checks+" shared economy / inventory / reception checks");
 }
}
