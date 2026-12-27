using System; using Snowstar.Core;
var g=new Game(new GameState()); var b=new Bot(g,args.Length>1?float.Parse(args[1]):0.8f,args.Length>2?int.Parse(args[2]):0, args.Length>3); int dep=0; double run=0; float big=0;
var sw=System.Diagnostics.Stopwatch.StartNew();
Console.WriteLine($"props {g.Props.Length}");
g.Deposited+=v=>{dep++;};
g.MilestoneReached+=i=>Console.WriteLine($"  {g.S.PlaySeconds/60,6:F1}m run{g.S.Replants} ms{i} h{Tuning.MilestoneHeights[i]} deposits {dep} best {g.S.BestDeposit:F0} seeds {g.S.Seeds} up {string.Join(",",g.S.Upgrades)}");
int rp=0; double last=0; double limit=args.Length>0?double.Parse(args[0]):6;
while(!g.S.Won && g.S.PlaySeconds<limit*3600){ double h=g.Height; b.Tick(); if(g.S.Replants!=rp){rp=g.S.Replants;Console.WriteLine($"REPLANT {rp} at {g.S.PlaySeconds/60:F1}m (run {(g.S.PlaySeconds-last)/60:F1}m) from {h:F0}m seeds {g.S.Seeds} mult {g.SeedMultiplier:F1}");last=g.S.PlaySeconds;} }
Console.WriteLine($"won {g.S.Won} at {g.S.PlaySeconds/3600:F2}h h={g.Height:F0} deposits {dep} longest wait {b.LongestWait:F0}s @h{b.LongestWaitHeight} biggest {g.S.BiggestBall:F1} shuttles {b.Shuttles} cpu {sw.ElapsedMilliseconds}ms");
