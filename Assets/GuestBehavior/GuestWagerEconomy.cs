using System;
namespace CyberCasino.GuestBehavior {
 [Flags] public enum WagerTraits { None=0,Gambler=1,Cautious=2,Miser=4,Bold=8,Greedy=16,Content=32,Suspicious=64,Trusting=128,Follower=256,Superstitious=512 }
 // Pure common policy: all amounts are affordable, confidence is based on actual net profit.
 public static class GuestWagerEconomy {
  static bool Has(WagerTraits all,WagerTraits value){return (all&value)!=0;}
  static double Clamp(double n,double low,double high){return Math.Max(low,Math.Min(high,n));}
  public static int Recommend(int initial,int cash,int net,int losses,int wins,int willingness,WagerTraits traits,int minimum,int encouragement=0){
   if(cash<minimum||cash<=0)return 0;
   double rate=Has(traits,WagerTraits.Bold)?.16:Has(traits,WagerTraits.Gambler)?.12:Has(traits,WagerTraits.Cautious)?.045:.08;
   if(Has(traits,WagerTraits.Miser))rate*=wins>=5?1.4:.45;
   double confidence=1+Clamp(net/(double)Math.Max(1,initial),-.75,1.5)*.65+Math.Min(wins,5)*.06;
   if(Has(traits,WagerTraits.Greedy)&&net>0)confidence*=1.25;
   confidence*=Math.Max(.35,1-losses*(Has(traits,WagerTraits.Gambler)?.035:.12));
   double amount=initial*rate*1.35*confidence*(.35+.65*Clamp(willingness/80.0,0,1.25))*(1+Math.Min(2,Math.Max(0,encouragement))*.18);
   int cap=(int)Math.Max(minimum,cash*(Has(traits,WagerTraits.Miser)&&wins<5?.08:Has(traits,WagerTraits.Cautious)?.2:.5));
   int rounded=(int)Math.Min(int.MaxValue,Math.Floor(amount/5)*5);
   return Math.Min(cash,Math.Min(cap,Math.Max(minimum,rounded)));
  }
  public static int AfterWin(int willingness,WagerTraits traits){return Math.Min(100,willingness+(Has(traits,WagerTraits.Gambler)?12:8));}
  public static bool ShouldLeave(int initial,int cash,int losses,int wins,WagerTraits traits){
   if(cash<=0)return true;
   if(Has(traits,WagerTraits.Cautious)&&losses>=3)return true;
   if(Has(traits,WagerTraits.Content)&&wins>=3&&cash>initial)return true;
   if(!Has(traits,WagerTraits.Gambler)&&cash<=initial*.25)return true;
   double takeProfit=Has(traits,WagerTraits.Content)?.3:Has(traits,WagerTraits.Cautious)?.5:Has(traits,WagerTraits.Greedy)?2:1;
   return cash-initial>=initial*takeProfit;
  }
 }
}
