using System;using System.Collections.Generic;using System.Diagnostics;using System.IO;using System.Linq;using Terraria;using Terraria.ModLoader;
namespace SrvProbe;
public class SrvProbe : Mod {}
public class Probe : ModSystem {
  // While the file $PROBE.on exists samples are kept; when it disappears a summary line is written.
  static readonly string P=Environment.GetEnvironmentVariable("PROBE")??"/tmp/none";
  static readonly SortedDictionary<string,List<double>> D=new(); static long t0,start,last; static bool on; static int n; static bool hordeDone; static long alloc; static int gc0;
  static void Add(string k,double v){ if(!on)return; if(!D.TryGetValue(k,out var l))D[k]=l=new(); l.Add(v); }
  static void B()=>t0=Stopwatch.GetTimestamp(); static void E(string k)=>Add(k,Stopwatch.GetElapsedTime(t0).TotalMilliseconds);
  public override void PreUpdateEntities(){ start=Stopwatch.GetTimestamp(); if(last!=0)Add("interval",Stopwatch.GetElapsedTime(last,start).TotalMilliseconds); last=start; }
  public override void PreUpdatePlayers()=>B(); public override void PostUpdatePlayers()=>E("players");
  public override void PreUpdateNPCs()=>B(); public override void PostUpdateNPCs()=>E("npcs");
  public override void PreUpdateProjectiles()=>B(); public override void PostUpdateProjectiles()=>E("projectiles");
  public override void PreUpdateItems()=>B(); public override void PostUpdateItems()=>E("items");
  public override void PreUpdateWorld()=>B(); public override void PostUpdateWorld()=>E("world");
  public override void PostUpdateEverything(){ Add("TICK",Stopwatch.GetElapsedTime(start).TotalMilliseconds); Add("#npc",Main.npc.Count(x=>x.active));
    if(n%4==0&&File.Exists(P+".horde")){int have=Main.npc.Count(x=>x.active); var pl=Main.player.Where(x=>x.active).ToArray(); for(int i=have;i<Math.Min(165,have+2)&&pl.Length>0;i++){var p=pl[i%pl.Length]; NPC.NewNPC(null,(int)p.position.X+Main.rand.Next(-600,600),(int)p.position.Y-100,Terraria.ID.NPCID.BlueSlime);}}
    if(++n%15!=0)return; bool want=File.Exists(P+".on");
    if(want&&!on){D.Clear();on=true;alloc=GC.GetTotalAllocatedBytes();gc0=GC.CollectionCount(0);}
    else if(!want&&on){on=false; var s=string.Join("\n",D.Select(k=>{var a=k.Value.ToArray();Array.Sort(a);double q(double p)=>a[(int)((a.Length-1)*p)];return $"   {k.Key,-12} mean {a.Average(),7:F3}  p50 {q(.5),7:F3}  p99 {q(.99),7:F3}  max {a[^1],7:F3}";}));
      File.AppendAllText(P,$"{s}\n   ticks {D["TICK"].Count} alloc/tick {(GC.GetTotalAllocatedBytes()-alloc)/1024.0/D["TICK"].Count:F1}KB gen0 {GC.CollectionCount(0)-gc0}\n"); File.Create(P+".done").Dispose(); } }
}
