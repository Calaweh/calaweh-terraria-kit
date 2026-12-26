using System;using System.Diagnostics;using System.Diagnostics.Tracing;using System.IO;using System.Runtime.InteropServices;using Terraria.ModLoader;
namespace SrvProbe;
// Lists every method compiled on the main thread while players are online.
public class JitLog : ModSystem { static L l; static long os=-1; static readonly string P=Environment.GetEnvironmentVariable("PROBE")??"/tmp/none"; [DllImport("libc")] static extern int gettid();
  class L:EventListener{ long t; string cur;
    protected override void OnEventSourceCreated(EventSource s){ if(s.Name=="Microsoft-Windows-DotNETRuntime")EnableEvents(s,EventLevel.Verbose,(EventKeywords)0x10); }
    protected override void OnEventWritten(EventWrittenEventArgs e){ if(e.OSThreadId!=os||e.EventName==null)return;
      if(e.EventName.StartsWith("MethodJittingStarted")){t=e.TimeStamp.Ticks;return;}
      if(e.EventName.StartsWith("MethodLoadVerbose")){ double ms=(e.TimeStamp.Ticks-t)/1e4; if(ms>=1.5)File.AppendAllText(P+".jit",$"{ms:F1} ms tier {(Convert.ToUInt32(e.Payload[5])>>7)&7} size {e.Payload[3]} {e.Payload[6]}.{e.Payload[7]}\n"); } } }
  public override void PreUpdateEntities(){ if(os<0){os=gettid();l=new L();} } }
