using System;
using System.Reflection;
using StickFight.WoofTail;

internal static class CatTimingTests
{
    private static int checks;
    private static void Check(bool ok,string message){checks++;if(!ok)throw new Exception(message);}
    private static float State(CatTailMotion cat,string name)
    { return (float)typeof(CatTailMotion).GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(cat); }
    private static void Timing()
    {
        CatTailMotion cat=new CatTailMotion(0,73);
        cat.GesturePauseMin=.1f;cat.GesturePauseMax=.1f;
        cat.PosturePauseMin=.1f;cat.PosturePauseMax=.1f;cat.PostureTransition=.8f;
        float oldGesture=-100,oldPosture=0,gestureEnd=0,postureEnd=0;
        int gestures=0,postures=0;
        for(int frame=0;frame<60*30;frame++)
        {
            cat.Step(new TailPoint(),new TailPoint(0,1),1,1.35f,0,1f/60);
            float gesture=State(cat,"gestureStart"),posture=State(cat,"postureStart");
            if(gesture!=oldGesture)
            {
                Check(Math.Abs(gesture-gestureEnd-.1f)<.02f,"Gesture waits for current action plus configured pause");
                gestureEnd=gesture+State(cat,"gestureDuration");oldGesture=gesture;gestures++;
            }
            if(posture!=oldPosture)
            {
                Check(Math.Abs(posture-postureEnd-.1f)<.02f,"Posture completes transition before short pause");
                postureEnd=posture+State(cat,"postureDuration");oldPosture=posture;postures++;
            }
        }
        Check(gestures>8 && postures>20,"Minimum interval allows frequent expressions");
        float now=State(cat,"clock");
        cat.GesturePauseMin=4;cat.GesturePauseMax=2;
        cat.PosturePauseMin=6;cat.PosturePauseMax=3;
        cat.Step(new TailPoint(),new TailPoint(0,1),1,1.35f,0,0);
        float wait=State(cat,"nextGesture")-Math.Max(now,State(cat,"gestureStart")+State(cat,"gestureDuration"));
        Check(wait>=2 && wait<=4,"Reversed gesture bounds are sorted");
        wait=State(cat,"nextPosture")-Math.Max(now,State(cat,"postureStart")+State(cat,"postureDuration"));
        Check(wait>=3 && wait<=6,"Reversed posture bounds are sorted");
    }
    private static void SmoothSelection()
    {
        foreach(int fps in new int[]{30,60,144})
        {
            CatTailMotion cat=new CatTailMotion(0,23);cat.Pose=1;cat.Gestures=false;
            TailPoint oldTip=new TailPoint();float maxSpeed=0,firstMovement=0;
            for(int frame=0;frame<fps*18;frame++)
            {
                if(frame==fps*2)cat.Pose=5;
                if(frame==fps*5)cat.Pose=3;
                if(frame==fps*6)cat.Pose=6;
                if(frame==fps*9)cat.Pose=0;
                cat.Step(new TailPoint(),new TailPoint(0,1),1,1.35f,0,1f/fps);
                float movement=TailPoint.Distance(cat.Points[47],oldTip);
                if(frame>0)maxSpeed=Math.Max(maxSpeed,movement*fps);
                if(frame==fps*2)firstMovement=movement;
                oldTip=cat.Points[47];
            }
            Console.WriteLine("Posture fps="+fps+" maximum tip speed="+maxSpeed+" first changed frame="+firstMovement);
            Check(maxSpeed<2,"Posture changes do not snap the tail around");
            Check(firstMovement<.002f,"Manual selection starts from the current pose");
        }
    }
    private static void HighAmplitude()
    {
        foreach(float strength in new float[]{2,4})
        {
            CatTailMotion cat=new CatTailMotion(0,811);cat.GestureStrength=strength;
            cat.GesturePauseMin=.1f;cat.GesturePauseMax=.3f;
            cat.PosturePauseMin=.1f;cat.PosturePauseMax=.4f;
            TailRibbon ribbon=new TailRibbon();ribbon.Feline=true;
            TailPoint previous=new TailPoint();float minWidth=1;
            for(int frame=0;frame<60*40;frame++)
            {
                cat.Step(new TailPoint(),new TailPoint(0,1),1,1.35f,.7f,1f/60);
                ribbon.Build(cat.Points,1.35f,.105f,new TailPoint(0,0,1),1f/60);
                if(frame>0)Check(TailPoint.Distance(previous,cat.Points[47])*60<8,"Frequent strong gestures remain continuous");
                previous=cat.Points[47];
                for(int i=6;i<48;i++)
                {
                    float ratio=ribbon.Radii[i]/Math.Max(.00001f,ribbon.ContactRadii[i]);
                    minWidth=Math.Min(minWidth,ratio);
                    Check(ratio>.6f,"Strong gestures do not collapse visible width: strength="+strength+" frame="+frame+" node="+i+" ratio="+ratio);
                }
            }
            Console.WriteLine("Strength="+strength+" minimum visible width ratio="+minWidth);
        }
    }
    public static int Main()
    {try{Timing();SmoothSelection();HighAmplitude();Console.WriteLine("PASS: cat timing, transitions and high amplitude: "+checks);return 0;}
     catch(Exception ex){Console.Error.WriteLine(ex);return 1;}}
}
