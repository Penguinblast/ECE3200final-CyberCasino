using System;
using System.Linq;
using System.Collections.Generic;
namespace DealerPrototype {
public struct Card {
 public readonly int Id;
 public int Rank { get { return Id % 13 + 2; } }
 public int Suit { get { return Id / 13; } }
 public Card(int id) { if(id<0||id>=52) throw new ArgumentOutOfRangeException("id"); Id=id; }
 public override string ToString(){return "23456789TJQKA"[Rank-2].ToString()+"CDHS"[Suit];}
}
public sealed class HandValue : IComparable<HandValue> {
 public readonly int Category; public readonly int[] Kickers; public readonly Card[] BestFive;
 public HandValue(int category,int[] kickers,Card[] cards){Category=category;Kickers=kickers;BestFive=cards;}
 public int CompareTo(HandValue other){int c=Category.CompareTo(other.Category);if(c!=0)return c;for(int i=0;i<Kickers.Length;i++){c=Kickers[i].CompareTo(other.Kickers[i]);if(c!=0)return c;}return 0;}
 public override string ToString(){return new[]{"High card","Pair","Two pair","Trips","Straight","Flush","Full house","Quads","Straight flush"}[Category]+" "+string.Join(",",Kickers.Select(x=>x.ToString()).ToArray());}
}
public static class Poker {
 public static HandValue Evaluate(IEnumerable<Card> source){var a=source.ToArray();if(a.Length<5||a.Length>7||a.Select(x=>x.Id).Distinct().Count()!=a.Length)throw new ArgumentException("Require 5-7 distinct cards");HandValue best=null;
 for(int i=0;i<a.Length-4;i++)for(int j=i+1;j<a.Length-3;j++)for(int k=j+1;k<a.Length-2;k++)for(int l=k+1;l<a.Length-1;l++)for(int m=l+1;m<a.Length;m++){var v=Five(new[]{a[i],a[j],a[k],a[l],a[m]});if(best==null||v.CompareTo(best)>0)best=v;}return best;}
 static HandValue Five(Card[] a){var ranks=a.Select(x=>x.Rank).OrderByDescending(x=>x).ToArray();var groups=ranks.GroupBy(x=>x).OrderByDescending(g=>g.Count()).ThenByDescending(g=>g.Key).ToArray();bool flush=a.All(x=>x.Suit==a[0].Suit);int straight=0;
 if(ranks.Distinct().Count()==5){if(ranks[0]-ranks[4]==4)straight=ranks[0];else if(ranks.SequenceEqual(new[]{14,5,4,3,2}))straight=5;}
 int category;int[] key;
 if(flush&&straight>0){category=8;key=new[]{straight};}
 else if(groups[0].Count()==4){category=7;key=groups.Select(g=>g.Key).ToArray();}
 else if(groups[0].Count()==3&&groups[1].Count()==2){category=6;key=groups.Select(g=>g.Key).ToArray();}
 else if(flush){category=5;key=ranks;}
 else if(straight>0){category=4;key=new[]{straight};}
 else {category=groups[0].Count()==3?3:groups[0].Count()==2?(groups[1].Count()==2?2:1):0;key=groups.Select(g=>g.Key).ToArray();}
 return new HandValue(category,key,a);}
}
}
