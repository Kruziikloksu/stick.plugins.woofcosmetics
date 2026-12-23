using System;
using System.Diagnostics;
using StickFight.WoofTail;
using StickFight.WoofCosmetics;
using UnityEngine;
internal static class EnvironmentBudgetTests
{
    private static int checks;
    private static void Check(bool value,string name){checks++;if(!value)throw new Exception(name);}
    private static Collider Box(float y,float z,float size,bool noExit)
    {return new BoxCollider{bounds=new Bounds(new Vector3(0,y,z),new Vector3(1,size,size)),NoExit=noExit};}
    private static void BudgetLimits()
    {
        TailQueryBudget b=new TailQueryBudget();
        for(int i=0;i<TailQueryBudget.LocalLimit;i++){Check(b.Begin(-200,1,0),"Local allowance");b.End(0);}
        Check(!b.Begin(-200,1,0)&&b.Exhausted,"Native count cap");
        b.Reset();Check(b.Begin(-199,1,0),"Time budget begins");b.End(Stopwatch.Frequency/1000);
        Check(!b.Begin(-199,1,0),"Per-context elapsed cap");
        for(int n=0;n<4;n++)
        {b=new TailQueryBudget();for(int i=0;i<TailQueryBudget.LocalLimit;i++){Check(b.Begin(-198,1,0),"Shared allowance");b.End(0);}}
        b=new TailQueryBudget();Check(!b.Begin(-198,1,0),"All tails and ears share frame cap");
        b.Reset();Check(b.Begin(-197,1,0),"Next frame resets shared cap");
        for(int n=0;n<3;n++){b=new TailQueryBudget();Check(b.Begin(-196,1,0),"Shared time allowance");b.End(Stopwatch.Frequency/1000+1);}
        b=new TailQueryBudget();Check(!b.Begin(-196,1,0),"Shared elapsed cap");
    }
    private static void CacheAndMovement()
    {
        Collider floor=Box(-.5f,0,1,false);Physics.Scene=new Collider[]{floor};TailEnvironment env=new TailEnvironment();
        // Warm the test double and CLR before checking ordinary work quality.
        for(int i=0;i<4;i++){Time.frameCount++;env.Prepare(new TailPoint(0,.2f),1,.1f);TailPoint warm=new TailPoint(0,-.1f);env.Project(ref warm,.05f);}
        Time.frameCount++;env.Prepare(new TailPoint(0,.2f),1,.1f);Physics.ResetCounts();
        TailPoint p=new TailPoint(0,-.1f,.3f);Check(env.Project(ref p,.05f),"Embedded point finds surface");
        Check(p.Y>=.05f&&p.Depth==.3f,"Projection retains cosmetic depth");int queries=Physics.NativeCalls;
        for(int i=0;i<100;i++){TailPoint same=new TailPoint(0,-.1f,.8f);env.Project(ref same,.05f);Check(same.Y==p.Y&&same.Depth==.8f,"Exact cache includes current depth");}
        Check(Physics.NativeCalls==queries,"Repeated Project makes no native queries");
        TailPoint from=new TailPoint(0,.4f),target=new TailPoint(0,-.2f);
        TailPoint stopped=env.Move(from,target,.05f,false);Check(stopped.Y>=.049f,"Sweep still stops at a wall");queries=Physics.NativeCalls;
        for(int i=0;i<50;i++)env.Move(from,target,.05f,false);
        Check(Physics.NativeCalls==queries,"Repeated Move makes no native queries");
        floor.bounds=new Bounds(new Vector3(0,-.3f,0),new Vector3(1,1,1));Time.frameCount++;env.Prepare(new TailPoint(0,.2f),1,.1f);
        p=new TailPoint(0,-.1f);env.Project(ref p,.05f);Check(p.Y>=.249f,"Moving collider invalidates contact cache every frame");
        Physics.ResetCounts();Time.frameCount++;env.Prepare(new TailPoint(0,.2f),1,.1f);Check(Physics.Classifications==0,"Hierarchy classification cached");
        floor.transform.parent=new Transform{ExcludedType=typeof(Controller)};Time.frameCount++;env.Prepare(new TailPoint(0,.2f),1,.1f);Check(!env.Nearby,"Reparented player collider is excluded immediately");
        floor.transform.parent=null;Time.frameCount++;env.Prepare(new TailPoint(0,.2f),1,.1f);Check(env.Nearby,"Reparented world collider re-enters");
        floor.enabled=false;Time.frameCount++;env.Prepare(new TailPoint(0,.2f),1,.1f);Check(!env.Nearby,"Disabled collider cannot persist in cache");
        env.Clear();Physics.ResetCounts();p=new TailPoint(0,0);env.Project(ref p,.1f);env.Move(p,p,.1f,true);Check(Physics.NativeCalls==0,"Cleared or disabled sensing makes no queries");
        MeshCollider concave=new MeshCollider{bounds=new Bounds(new Vector3(0,-.5f,0),new Vector3(1,1,1))};Physics.Scene=new Collider[]{concave};
        Time.frameCount++;env.Prepare(new TailPoint(0,.2f),1,.1f);Physics.ResetCounts();p=new TailPoint(0,-.1f);
        Check(!env.Project(ref p,.05f)&&Physics.PointQueries==0&&Physics.ExitRays==0,"Concave initial overlap avoids unsupported closest-point and AABB recovery");
        stopped=env.Move(from,target,.05f,false);Check(Physics.Sweeps>0&&stopped.Y>=.049f,"Concave collider still participates in sweeps");
    }
    private static void DenseQueries()
    {
        Physics.Scene=new Collider[256];for(int i=0;i<Physics.Scene.Length;i++)Physics.Scene[i]=Box(0,0,4,true);
        LegacyTailEnvironment old=new LegacyTailEnvironment();Time.frameCount++;old.Prepare(new TailPoint(),1,.1f);Physics.ResetCounts();
        for(int i=0;i<200;i++){TailPoint p=new TailPoint(i*.00001f,0);old.Project(ref p,.05f);}
        int before=Physics.NativeCalls;
        TailEnvironment env=new TailEnvironment();Time.frameCount++;Physics.ResetCounts();env.Prepare(new TailPoint(),1,.1f);
        for(int i=0;i<200;i++){TailPoint p=new TailPoint(i*.00001f,0);env.Project(ref p,.05f);}
        int after=Physics.NativeCalls;
        Check(before>100000,"Pathological baseline reproduces amplified queries");
        Check(env.ObstacleCount<=32&&env.QueryUnits<=TailQueryBudget.LocalLimit&&after<=TailQueryBudget.LocalLimit,"Dense native work remains bounded");
        Check(env.Exhausted,"Dense work requests stable-pose fallback");
        int stopped=Physics.NativeCalls;
        for(int i=0;i<1000;i++)env.Move(new TailPoint(),new TailPoint(1,0),.1f,true);
        Check(Physics.NativeCalls==stopped,"No native queries after exhaustion");
        Console.WriteLine("Synthetic embedded/irregular 256-collider stress: native queries "+before+" -> "+after+"; not a Unity FPS benchmark.");
    }
    private sealed class Exhausting : ITailEnvironment,ITailWorkBudget
    {
        internal bool stop,near;
        internal int calls,limit=int.MaxValue;
        public bool Nearby{get{return near;}}
        public bool Exhausted{get{return stop;}}
        public bool Project(ref TailPoint p,float radius){if(++calls>=limit)stop=true;if(stop){p.Y+=100;return true;}return false;}
        public TailPoint Move(TailPoint a,TailPoint b,float radius,bool slide){if(++calls>=limit)stop=true;return stop?new TailPoint(b.X,b.Y+100,b.Depth):b;}
    }
    private static void CandidateAndSharedLimits()
    {
        Physics.Scene=new Collider[40];
        for(int i=0;i<39;i++)Physics.Scene[i]=Box(1.5f,i*.01f,.1f,false);
        Physics.Scene[39]=Box(-.5f,0,1,false);
        TailEnvironment world=new TailEnvironment();
        for(int i=0;i<3;i++){Time.frameCount++;world.Prepare(new TailPoint(0,.2f),1,.1f);}
        Check(world.ObstacleCount==32,"Candidate list bounded after dense broad phase");
        TailPoint p=world.Move(new TailPoint(0,.3f),new TailPoint(0,-.2f),.05f,false);
        Check(p.Y>=.049f,"Nearest collider retained even when returned after the first 32");
        Physics.Scene=new Collider[256];for(int i=0;i<256;i++)Physics.Scene[i]=Box(0,0,4,true);
        Time.frameCount++;int units=0,stopped=0;
        for(int actor=0;actor<8;actor++)
        {
            TailEnvironment env=new TailEnvironment();env.Prepare(new TailPoint(),1,.1f);
            for(int i=0;i<200;i++){TailPoint q=new TailPoint(i*.00001f,0);env.Project(ref q,.05f);}
            units+=env.QueryUnits;if(env.Exhausted)stopped++;
        }
        Check(units<=TailQueryBudget.FrameLimit&&stopped==8,"Multiple tails/ear pairs share the native frame allowance");
        Physics.Scene=new Collider[0];Time.frameCount++;world.Prepare(new TailPoint(),1,.1f);
        Check(!world.Exhausted&&!world.Nearby,"Budget and obstacle set recover after leaving dense scene");
    }
    private static void OrdinaryContact()
    {
        Collider floor=Box(-5,0,10,false);Physics.Scene=new Collider[]{floor};
        TailEnvironment world=new TailEnvironment();TailAvoidance avoid=new TailAvoidance();TailRibbon ribbon=new TailRibbon();ribbon.Feline=true;
        TailPoint[] points=new TailPoint[TailMotion.Count];int exhausted=0,peak=0;
        for(int frame=0;frame<80;frame++)
        {
            Time.frameCount++;Physics.ResetCounts();
            for(int i=0;i<points.Length;i++){float t=i/(float)(points.Length-1);points[i]=new TailPoint(t,.25f-.35f*t);}
            ribbon.Build(points,1,.1f,new TailPoint(0,0,1));world.Prepare(points[0],1,.1f);
            avoid.Apply(ribbon,world,1,1/60f);
            if(frame>10){if(world.Exhausted)exhausted++;peak=Math.Max(peak,Physics.NativeCalls);}
            for(int i=1;i<points.Length;i++)Check(TailPoint.Distance(ribbon.Centers[i],ribbon.Centers[i-1])<.12f,"Budgeted contact cannot stretch the tail");
            if(frame>10&&!world.Exhausted)for(int i=1;i<points.Length;i++)Check(ribbon.Centers[i].Y>=ribbon.ContactRadii[i]-.005f,"Ordinary floor still clears tail thickness");
        }
        Console.WriteLine("Ordinary floor integration: capped "+exhausted+"/69 warmed frames, peak native queries "+peak+".");
        Check(exhausted<14,"Ordinary floor contact normally completes within budget");
    }
    private static void Poses()
    {
        TailRibbon ribbon=new TailRibbon();TailAvoidance avoidance=new TailAvoidance();Exhausting world=new Exhausting();
        TailPoint[] input=new TailPoint[TailMotion.Count],saved=new TailPoint[TailMotion.Count];
        for(int i=0;i<input.Length;i++)input[i]=new TailPoint(i/(float)(input.Length-1),.12f*(float)Math.Sin(i*.04));
        ribbon.Feline=true;ribbon.Build(input,1,.1f,new TailPoint(0,0,1));avoidance.Apply(ribbon,world,1,1/60f);Array.Copy(ribbon.Centers,saved,saved.Length);
        for(int i=0;i<input.Length;i++)input[i]=TailPoint.Add(input[i],new TailPoint(.1f,.05f));
        world.stop=world.near=true;ribbon.Build(input,1,.1f,new TailPoint(0,0,1));avoidance.Apply(ribbon,world,1,1/60f);
        TailPoint shift=TailPoint.Sub(ribbon.Centers[0],saved[0]);
        for(int i=0;i<input.Length;i++)Check(TailPoint.Distance(ribbon.Centers[i],TailPoint.Add(saved[i],shift))<.0001f,"Exhausted tail retains full relative pose");
        Array.Copy(ribbon.Centers,saved,saved.Length);world.stop=false;world.calls=0;world.limit=4;
        ribbon.Build(input,1,.1f,new TailPoint(0,0,1));avoidance.Apply(ribbon,world,1,1/60f);
        Check(world.stop,"Exhaustion occurs partway through solving");
        shift=TailPoint.Sub(ribbon.Centers[0],saved[0]);
        for(int i=0;i<input.Length;i++)Check(TailPoint.Distance(ribbon.Centers[i],TailPoint.Add(saved[i],shift))<.0001f,"Partial solve is rolled back to complete tail pose");
        world.limit=int.MaxValue;world.calls=0;
        world.stop=world.near=false;ribbon.Build(input,1,.1f,new TailPoint(0,0,1));avoidance.Apply(ribbon,world,1,1/60f);
        for(int i=1;i<input.Length;i++)Check(TailPoint.Distance(ribbon.Centers[i],ribbon.Centers[i-1])<.1f,"Recovered tail remains bounded");
        RabbitEarMotion ear=new RabbitEarMotion();TailPoint root=new TailPoint();ear.Step(root,0,.4f,.08f,30,.48f,1.8f,1/60f,false,world);
        TailPoint[] previous=(TailPoint[])ear.Points.Clone();root=new TailPoint(.03f,.02f);world.stop=world.near=true;
        ear.Step(root,.4f,.4f,.08f,30,.48f,1.8f,1/60f,false,world);
        for(int i=0;i<previous.Length;i++)Check(TailPoint.Distance(ear.Points[i],TailPoint.Add(previous[i],root))<.0001f,"Exhausted ear keeps all joints and follows root");
        previous=(TailPoint[])ear.Points.Clone();world.stop=false;world.calls=0;world.limit=3;
        ear.Step(root,.8f,.4f,.08f,30,.48f,1.8f,1/60f,false,world);
        Check(world.stop,"Ear budget runs out during angular search");
        for(int i=0;i<previous.Length;i++)Check(TailPoint.Distance(ear.Points[i],previous[i])<.0001f,"Partially solved ear preserves previous joint angles");
    }
    public static int Main()
    {try{BudgetLimits();CacheAndMovement();DenseQueries();Poses();OrdinaryContact();CandidateAndSharedLimits();Console.WriteLine("PASS environment budget/cache/fallback: "+checks+" checks.");return 0;}catch(Exception ex){Console.Error.WriteLine(ex);return 1;}}
}
