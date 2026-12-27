using System; using System.Linq; using Snowstar.Core;
foreach (float size in new[]{0.6f,2f,6f}) {
 var s=new GameState{HasBall=true,BallDiameter=size,BallX=0,BallZ=-12,PlayerX=0,PlayerZ=-12-size*.5f-.6f};
 s.Water=Tuning.WaterFor(100); s.Milestones=Tuning.MilestoneHeights.Count(h=>h<=100);
 var g=new Game(s); var random=new Random(7); float side=0; int bad=0; g.Deposited+=_=>Console.WriteLine("  sold");
 for(int i=0;i<6000&&bad<12;i++){ if(i%60==0) side=(float)random.NextDouble()*2-1; s.BallDiameter=size; s.HasBall=true;
  float dx=s.BallX-s.PlayerX,dz=s.BallZ-s.PlayerZ,d=(float)Math.Sqrt(dx*dx+dz*dz);
  g.Drive(0.02f,1,side,dx/d,dz/d,i%200<180,false);
  double r=Math.Sqrt(s.PlayerX*s.PlayerX+s.PlayerZ*s.PlayerZ), gap=Math.Sqrt(Math.Pow(s.BallX-s.PlayerX,2)+Math.Pow(s.BallZ-s.PlayerZ,2))-size/2;
  string why=r>Tuning.RingOuter[g.OpenRing]+0.01?"wall ":""; if(r<Tuning.BasinRadius) why+="basin "; if(gap<0) why+="ball ";
  for(int k=0;k<g.Props.Length;k++){var p=g.Props[k]; if(p.Present&&p.Size>Tuning.StepOver&&Math.Pow(p.X-s.PlayerX,2)+Math.Pow(p.Z-s.PlayerZ,2)<p.Size*p.Size*.24f) why+=$"prop{p.Tier} v{p.SpeedX:F1},{p.SpeedZ:F1} ";}
  if(why!=""){bad++;Console.WriteLine($"{size} step {i} {why} push {g.Pushing} ball {s.BallX:F2},{s.BallZ:F2} player {s.PlayerX:F2},{s.PlayerZ:F2} gap {gap:F2}");} } }
