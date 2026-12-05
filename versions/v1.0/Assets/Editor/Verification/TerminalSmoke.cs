#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using CyberCasino.Poker;
using DealerPrototype;
// Copy into Assets/Editor of an isolated project containing runtime/core/guest/terminal sources.
public static class TerminalSmoke {
 public static void Run(){
  string file=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"casino-terminal-"+Guid.NewGuid().ToString("N")+".json");
  var ledger=new CasinoSession(file);var root=new GameObject("Terminal smoke");var prefab=new GameObject("View prefab").AddComponent<PokerTableView>();
  var nodes=new Dictionary<string,CasinoAnchor>();foreach(string id in new[]{"npc.guest1","npc.guest2","npc.guard1"}){var obj=new GameObject(id,typeof(SpriteRenderer));obj.transform.SetParent(root.transform);nodes[id]=obj.AddComponent<CasinoAnchor>();}
  var table=new GameObject("Poker table").AddComponent<CasinoAnchor>();table.anchorId="table.poker";table.displayName="Poker";table.transform.SetParent(root.transform);
  var type=typeof(CasinoSession).Assembly.GetType("PokerTerminal");var flags=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;int backCalls=0;
  object terminal=type.GetConstructors(flags).Single().Invoke(new object[]{prefab,root.transform,ledger,nodes,(Action)(()=>backCalls++)});
  type.GetMethod("Open",flags).Invoke(terminal,new object[]{table});var tick=type.GetMethod("Tick",flags);var handField=type.GetField("hand",flags);
  var pausedView=(PokerTableView)type.GetField("view",flags).GetValue(terminal);var seeded=(DealerGame)handField.GetValue(terminal);
  float prepBefore=seeded.GetSnapshot().PreparationRemaining;pausedView.ToggleSettings();tick.Invoke(terminal,new object[]{30f});
  if(seeded.GetSnapshot().PreparationRemaining!=prepBefore)throw new Exception("Settings did not pause terminal clock");pausedView.ToggleSettings();
  if(seeded.UseAdjustmentWindow)throw new Exception("Terminal still requires manual ready stage");
  string reason;int nextSeat=seeded.GetSnapshot().NextSeat;
  bool dealt=(bool)type.GetMethod("RequestGesture",flags).Invoke(terminal,new object[]{"top:0","seat:"+nextSeat,false});
  if(!dealt||seeded.GetSnapshot().Preparing||seeded.GetSnapshot().Holes[nextSeat].Length!=1)throw new Exception("First mouse deal did not leave preparation");
  for(int c=0;c<5;c++)if(!seeded.TryStartAction(new Command{Skill=Skill.Deal},out reason))throw new Exception(reason);
  if(seeded.Phase!=Phase.Betting||seeded.GetSnapshot().WindowOpen)throw new Exception("Completed dealing did not auto-start betting");
  for(int i=0;i<3000&&string.IsNullOrEmpty((string)type.GetField("settlement",flags).GetValue(terminal));i++){
   tick.Invoke(terminal,new object[]{.1f});var displayedView=(PokerTableView)type.GetField("view",flags).GetValue(terminal);var visible=(PokerTableState)typeof(PokerTableView).GetField("liveState",flags).GetValue(displayedView);
   if(visible.Seats.Sum(seat=>seat.Stack)+visible.Pot!=2900)throw new Exception("Displayed chips do not conserve funds during payout");
  }
  var hand=(DealerGame)handField.GetValue(terminal);if(hand.Phase!=Phase.Finished)throw new Exception("Terminal did not finish paced play");
  if(backCalls!=0||!(bool)type.GetProperty("IsOpen",flags).GetValue(terminal,null))throw new Exception("Terminal returned to lobby automatically");
  int[] balances=(int[])hand.Bets.Stacks.Clone();if(balances.Sum()!=2900)throw new Exception("Table funds not conserved");
  if(ledger.HouseProfit!=balances[2]-1500)throw new Exception("Ledger does not match actual house net");
  string recordedId=(string)type.GetField("handId",flags).GetValue(terminal);if(ledger.RecordPokerHand(recordedId,"table.poker",999,false,false,false))throw new Exception("Duplicate hand ID accepted by ledger");
  int profit=ledger.HouseProfit;for(int i=0;i<10;i++)tick.Invoke(terminal,new object[]{.1f});if(ledger.HouseProfit!=profit)throw new Exception("Duplicate settlement");
  int oldDealer=(int)type.GetField("dealerSeat",flags).GetValue(terminal);
  type.GetMethod("Prepare",flags).Invoke(terminal,null);if((int)type.GetField("dealerSeat",flags).GetValue(terminal)!=(oldDealer+1)%3)throw new Exception("Dealer button did not rotate");var next=(DealerGame)handField.GetValue(terminal);
  for(int i=0;i<3;i++)if(balances[i]>=20&&next.Bets.Stacks[i]!=balances[i])throw new Exception("Next hand lost earned balance");
  if(!next.GetSnapshot().Preparing||backCalls!=0)throw new Exception("Next hand did not remain at table");
  UnityEngine.Object.DestroyImmediate(root);UnityEngine.Object.DestroyImmediate(prefab.gameObject);Debug.Log("TERMINAL_SMOKE_PASS");
 }
}
#endif
