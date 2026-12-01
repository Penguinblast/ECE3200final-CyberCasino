#if UNITY_5_3_OR_NEWER
using UnityEngine;
namespace DealerPrototype {
// Attach to an empty GameObject. No assets, fonts or prefabs required.
public sealed class UnityDealerDriver:MonoBehaviour {
 public int Seed=42; public DealerGame Game{get;private set;} TableSession session; string message=""; CallingStrategy strategy=new CallingStrategy();
 void Start(){Restart();} void Restart(){session=new TableSession(Seed);Game=session.StartNext();message="";}
 void Update(){session.Tick(Time.unscaledDeltaTime);}
 void Run(Skill skill,int index=0){if(session.Complete)return;string error;if(!Game.TryStartAction(new Command{Skill=skill,Index=index,Seat=0},out error))message=error;}
 void OnGUI(){if(Game==null)return;var s=Game.GetSnapshot();GUILayout.BeginArea(new Rect(10,10,900,650));GUILayout.Label(s.Phase+" | "+s.Remaining.ToString("F1")+"s | "+s.Operation+" "+s.ActionRemaining.ToString("F1"));GUILayout.Label(message);GUILayout.Label("Task: "+session.Outcome+" | Wins "+session.Wins+"/2 | Hands "+session.Played+"/3"); if(session.History.Length>0)GUILayout.Label("Last hand: "+session.History[session.History.Length-1].Outcome); if((s.Phase==Phase.Finished||s.Phase==Phase.Failed)&&!session.Complete&&GUILayout.Button("Next hand")){session.Record();Game=session.StartNext();} if(session.Complete&&GUILayout.Button("Claim reward"))message="Reward: "+session.ClaimReward(); if(GUILayout.Button("Abandon task"))session.Abandon();
 for(int i=0;i<3;i++)GUILayout.Label("Seat "+i+": "+string.Join(" ",System.Array.ConvertAll(s.Holes[i],x=>x.ToString()))+" stack="+s.Stacks[i]);GUILayout.Label("Board: "+string.Join(" ",System.Array.ConvertAll(s.Board,x=>x.ToString())));
 GUILayout.BeginHorizontal();foreach(var slot in s.Top){int p=slot.Position;if(GUILayout.Button((p+1)+":"+(slot.CardId.HasValue?new Card(slot.CardId.Value).ToString():"??")))Run(Skill.PeekOne,p);}GUILayout.EndHorizontal();
 GUILayout.Label("Bottom: "+string.Join(" ",System.Array.ConvertAll(s.Bottom,x=>x.CardId.HasValue?new Card(x.CardId.Value).ToString():"??")));
 foreach(Skill skill in new[]{Skill.Deal,Skill.SecondDeal,Skill.BottomDeal,Skill.PeekThree,Skill.PeekBottom,Skill.SwapHole,Skill.SwapBoard,Skill.Advance})if(GUILayout.Button(skill.ToString()))Run(skill);
 if(!session.Complete&&GUILayout.Button("Reverse top five")){string e;Game.TryStartAction(new Command{Skill=Skill.SortTop,Order=new[]{4,3,2,1,0}},out e);message=e;}
 if(GUILayout.Button("Cut at 7"))Run(Skill.Cut,7);
 if(!session.Complete&&s.Phase==Phase.Betting&&!Game.Bets.Complete&&GUILayout.Button("AI: one betting decision")){try{Game.SubmitBet(strategy.Decide(Game.GetBetContext()));}catch(System.Exception e){message=e.Message;}}
 if(s.Inspecting&&GUILayout.Button("Inspection: clear"))Game.ResolveInspection(false);
 if(s.Inspecting&&GUILayout.Button("Inspection: caught"))Game.ResolveInspection(true); if(GUILayout.Button("Restart"))Restart();GUILayout.EndArea();}
}
}
#endif


