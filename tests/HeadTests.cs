using System;
using System.IO;
using System.Globalization;
using StickFight.WoofCosmetics;

// Renderer/camera doubles test event ownership without pretending to render Unity.
namespace UnityEngine
{
    internal sealed class Camera { }
    internal sealed class SpriteRenderer { internal bool enabled = true; }
}
internal static class HeadTests
{
    private static int checks;
    private static void Check(bool ok,string message)
    { checks++; if(!ok) throw new Exception(message); }
    public static int Main(string[] args)
    {
        try
        {
            if(args.Length>1 && args[1]=="--preview") { Preview(args[0]); return 0; }
            Shape(); Ears(); Motion(); Aim(); VerticalAim(); WalkingPose(); FrontTurn(); PitchContinuity(); ProjectionLimits(); EarPitch(); UnifiedFrame(); RestrainedLookUp(); ProfileCheekTips(); Scopes(); Preview(args[0]);
            Console.WriteLine("PASS: canine silhouette, turning, rolls, pause and render-mask ownership ("+checks+" assertions).");
            return 0;
        }
        catch(Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
    private static void Shape()
    {
        foreach(float thickness in new float[]{.5f,1.25f,1.8f})
        {
            float baseline=-.27f-.07f*thickness;
            for(int i=56;i<=64;i++)
                Check(Math.Abs(CanineShape.Profile(i,.36f,thickness).Y-baseline)<.000001f,"Lower jaw retains a straight baseline before the nose bevel");
            Check(CanineShape.Profile(64,.36f,thickness).X<CanineShape.Profile(80,.36f,thickness).X-.15f,"Lower jaw is shorter than upper muzzle");
        }
        foreach(float muzzle in new float[]{.1f,.36f,.65f})
        foreach(float thickness in new float[]{.5f,1.25f,1.8f})
        for(int step=-10;step<=10;step++)
        {
            float facing=step/10f; double area=0;
            for(int i=0;i<CanineShape.Samples;i++)
            {
                HeadPoint a=CanineShape.Outline(i,facing,muzzle,thickness);
                HeadPoint b=CanineShape.Outline((i+1)%CanineShape.Samples,facing,muzzle,thickness);
                float triangle=a.X*b.Y-a.Y*b.X;
                Check(triangle>0,"No inverted/degenerate triangles during turns");
                Check(Math.Abs(a.X)<1.2 && Math.Abs(a.Y)<.6,"Bounded outline");
                area+=triangle*.5;
                HeadPoint mirror=CanineShape.Outline((CanineShape.Samples-i)%CanineShape.Samples,-facing,muzzle,thickness);
                Check(Math.Abs(a.X+mirror.X)<.0001 && Math.Abs(a.Y-mirror.Y)<.0001,"Mirror symmetry");
            }
            Check(area>.5,"Head never disappears edge-on");
        }
    }
    private static float Delta(float x)
    { x%=360; if(x>180)x-=360; if(x< -180)x+=360;return x; }
    private static void Ears()
    {
        HeadPoint[] head=new HeadPoint[CanineShape.Samples],ears=new HeadPoint[14];
        for(int step=-10;step<=10;step++)
        {
            float facing=step/10f;
            for(int i=0;i<head.Length;i++) head[i]=CanineShape.Outline(i,facing,.36f,1.25f);
            foreach(float height in new float[]{.15f,.75f,1.2f})
            foreach(float width in new float[]{.25f,.48f,.7f})
            {
                CanineShape.CreateEars(head,facing,height,width,ears);
                foreach(int index in new int[]{0,1,7,8}) Check(Inside(ears[index],head),"Ear bases stay inside skull across turns and config extremes");
                for(int i=0;i<head.Length;i++)
                {
                    HeadPoint a=CanineShape.WithEars(head[i],ears),b=CanineShape.WithEars(head[(i+1)%head.Length],ears);
                    Check(a.X*b.Y-a.Y*b.X>0,"Merged head/ears have no inverted or degenerate triangles");
                    Check(a.X*a.X+a.Y*a.Y>=head[i].X*head[i].X+head[i].Y*head[i].Y-.00001f,"Joining ears preserves skull");
                    if(head[i].Y<0) Check(Math.Abs(a.Y-head[i].Y)<.00001f,"Ears do not change jaw");
                }
            }
        }
        for(int i=0;i<head.Length;i++) head[i]=CanineShape.Outline(i,0,.36f,1.25f);
        CanineShape.CreateEars(head,0,.75f,.48f,ears);
        Check(ears[4].X<-.4f && ears[11].X>.4f,"Ear tips are spread outward from the skull");
    }
    private static bool Inside(HeadPoint p,HeadPoint[] polygon)
    {
        bool inside=false;
        for(int i=0,j=polygon.Length-1;i<polygon.Length;j=i++)
        {
            HeadPoint a=polygon[i],b=polygon[j];
            if((a.Y>p.Y)!=(b.Y>p.Y) && p.X<(b.X-a.X)*(p.Y-a.Y)/(b.Y-a.Y)+a.X) inside=!inside;
        }
        return inside;
    }
    private static void Motion()
    {
        float[] fpsValues={30,60,144};
        foreach(float fps in fpsValues)
        {
            CanineMotion m=new CanineMotion(); m.Step(0,1,0,.1f);
            for(int i=0;i<fps;i++)
            {
                float prev=m.Facing;m.Step(0,-1,1/fps,.1f);
                Check(m.Facing<=prev && m.Facing>=-1,"Facing converges without sign snapping or overshoot");
                Check(Math.Abs(m.Facing-prev)<=2*(1-Math.Exp(-1/fps/.1))+.0001,"Turn response bound");
            }
            Check(m.Facing<-.999,"Turn finishes");
            float saved=m.Facing; m.Step(90,1,0,.1f);
            Check(m.Facing==saved && m.Angle==0,"Pause preserves pose");
            foreach(float direction in new float[]{-1,1})
            {
                m=new CanineMotion();m.Step(170*direction,1,0,.1f);
                for(int i=0;i<fps*4;i++)
                {
                    float before=m.Angle;
                    float target=Delta((170+i*180/fps)*direction);
                    m.Step(target,1,1/fps,.1f);
                    Check(Math.Abs(Delta(m.Angle-before))<=180/fps+.01,"Roll crosses +/-180 continuously in both directions");
                }
            }
        }
        CanineMotion slow=new CanineMotion(),fast=new CanineMotion();
        slow.Step(0,1,0,.4f);fast.Step(0,1,0,.04f);
        slow.Step(30,-1,1/60f,.4f);fast.Step(30,-1,1/60f,.04f);
        Check(fast.Angle>slow.Angle && fast.Facing<slow.Facing,"Response config changes lag");
    }
    private static void Aim()
    {
        foreach(float fps in new float[]{30,60,144})
        {
            CanineAim responsive=new CanineAim(),previous=new CanineAim(),turn=new CanineAim();
            for(int i=0;i<(int)(fps*.15f);i++)
            {
                responsive.Step(0,1,1,1,.95f,65,.055f,1/fps);
                previous.Step(0,1,1,1,.65f,35,.14f,1/fps);
                turn.Step(-1,0,1,1,.95f,65,.055f,1/fps);
            }
            Check(responsive.Elevation>45 && responsive.Elevation>2*previous.Elevation,"Responsive aim advances promptly while retaining its pitch speed limit");
            Check(1+turn.FacingBias<-.7f,"New aim preset turns decisively toward opposite aim within 150ms");
            Check(Math.Abs(responsive.Pitch)<=61.75001f,"Responsive preset respects its effective pitch limit");
            foreach(float side in new float[]{-1,1})
            foreach(float aimY in new float[]{-.92f,.92f})
            {
                CanineAim diagonal=new CanineAim();
                for(int i=0;i<fps*.3f;i++) diagonal.Step(-side*.39f,aimY,side,side,.95f,65,.055f,1/fps);
                float result=side+diagonal.FacingBias;
                Check(result*side<-.28f && result*side>-.4f,"Rear diagonal aim produces the matching intermediate rear profile");
            }
        }
        foreach(float fps in new float[]{30,60,144})
        {
            CanineAim up=new CanineAim(),down=new CanineAim(),left=new CanineAim(),back=new CanineAim();
            for(int i=0;i<fps*2;i++)
            {
                up.Step(.7f,.7f,1,1,.65f,35,.14f,1/fps);
                down.Step(.7f,-.7f,1,1,.65f,35,.14f,1/fps);
                left.Step(-.7f,.7f,-1,-1,.65f,35,.14f,1/fps);
                back.Step(-1,0,1,1,.65f,35,.14f,1/fps);
                Check(Math.Abs(up.Pitch)<=22.75001f && Math.Abs(left.Pitch)<=22.75001f,"Aim tilt respects configured strength and angle limit");
                Check(Math.Abs(up.Pitch+down.Pitch)<.0001f && Math.Abs(up.Pitch+left.Pitch)<.0001f,"Aim pitch is symmetric for up/down and left/right facing");
            }
            Check(up.Elevation>22.74f && up.Pitch< -15 && back.FacingBias< -1.299f,"Aim produces visible elevation and horizontal turning");
            float paused=up.Pitch;up.Step(1,-1,1,1,1,70,.02f,0);
            Check(up.Pitch==paused,"Aim pauses with game time");
            for(int i=0;i<fps*2;i++) up.Step(0,0,1,1,.65f,35,.14f,1/fps);
            Check(Math.Abs(up.Pitch)<.001f && Math.Abs(up.FacingBias)<.001f,"Missing/dead aim source returns to body pose");
            for(int i=0;i<fps*2;i++) back.Step(-1,1,1,1,0,35,.14f,1/fps);
            Check(Math.Abs(back.Pitch)<.001f && Math.Abs(back.FacingBias)<.001f,"Zero aim strength disables influence");
        }
        CanineAim vertical=new CanineAim();
        for(int i=0;i<240;i++)
        {
            vertical.Step(i%2==0 ? .001f : -.001f,1,1,0,1,105,45,.08f,.18f,1/60f);
            Check(Math.Abs(vertical.Facing)<.001f,"Near-vertical aim stays frontal despite tiny horizontal changes");
        }
        vertical.Step(float.NaN,0,1,1,.65f,35,.14f,1/60f);
        Check(!float.IsNaN(vertical.Pitch) && !float.IsNaN(vertical.FacingBias),"Invalid aim source cannot poison the pose");
    }
    private static void VerticalAim()
    {
        foreach(float fps in new float[]{30,60,144})
        foreach(float rememberedSide in new float[]{-1,1})
        foreach(float direction in new float[]{-1,1})
        foreach(float bodyAngle in new float[]{-12,0,12})
        {
            CanineAim aim=new CanineAim();
            // Establish side by looking horizontally, even behind the body.
            for(int i=0;i<fps;i++) aim.Step(rememberedSide,0,1,rememberedSide,1,105,.08f,1/fps);
            double radians=bodyAngle*Math.PI/180;
            for(int i=0;i<fps*2;i++)
            {
                float horizontal=-direction*(float)Math.Sin(radians);
                float vertical=direction*(float)Math.Cos(radians);
                aim.StepWorld(horizontal,vertical,0,direction,1,aim.Facing,1,105,45,.08f,.18f,1/fps);
            }
            Check(Math.Abs(aim.Facing)<.001f,"World vertical aim becomes frontal regardless of previous side or torso lean");
            Check(Math.Abs(aim.Pitch)<.01f,"Vertical aim does not rotate a profile sideways");
            Check(Math.Abs(aim.Elevation-(direction>0 ? 90 : -45))<.01f,"Frontal up/down retains independent elevation and down limit");
        }
        CanineAim rear=new CanineAim();
        for(int i=0;i<120;i++) rear.Step(-1,0,1,-1,1,105,.08f,1/60f);
        for(int i=0;i<240;i++)
        {
            rear.Step(i%2==0 ? .001f : -.001f,1,1,-1,1,105,.08f,1/60f);
            if(i>90) Check(Math.Abs(rear.Facing)<.001f,"Rear-to-vertical turn settles to front without side jitter");
        }
    }
    private static void WalkingPose()
    {
        foreach(float fps in new float[]{30,60,144})
        foreach(float facing in new float[]{-1,1})
        {
            CaninePosture posture=new CaninePosture(); CanineMotion body=new CanineMotion(); CanineAim aim=new CanineAim();
            float peak=0;
            for(int i=0;i<fps*4;i++)
            {
                float raw=25*(float)Math.Sin(i/fps*Math.PI*3.4);
                float target=posture.Step(raw,true,1/fps);
                body.Step(target,facing,1/fps,.1f);
                double radians=body.Angle*Math.PI/180;
                // Constant horizontal world aim, expressed in the DISPLAY frame.
                aim.StepWorld(facing*(float)Math.Cos(radians),facing*(float)Math.Sin(radians),facing,0,body.Facing,
                    body.Facing+aim.FacingBias,1,105,45,.08f,.18f,1/fps);
                float angle=body.Angle+aim.Pitch;
                peak=Math.Max(peak,Math.Abs(angle));
                Check(Math.Abs(angle)<12,"Walking lean plus horizontal aim remains restrained");
            }
            Check(peak>1 && peak<9,"Walking retains modest natural motion instead of locking or strong tilt");
            Console.WriteLine("Walking head "+fps+" fps / facing "+facing+": peak tilt="+peak);
            for(int i=0;i<fps*2;i++) posture.Step(30,false,1/fps);
            Check(Math.Abs(posture.Step(30,false,1/fps)-30)<.001f,"Air/death transition restores full physical tilt");
            for(int i=0;i<fps;i++) posture.Step(20,true,1/fps);
            Check(posture.Step(100,true,1/fps)==100,"Horizontal/overturned body never forced upright");
        }
        foreach(float scale in new float[]{.6f,1,1.8f})
        foreach(float neck in new float[]{-60,0,35,130})
        for(int angle=-180;angle<=180;angle+=5)
        {
            HeadPoint center=CaninePosture.AnchoredCenter(3,8,neck,angle,.4f,scale);
            float x=center.X-(float)Math.Sin(angle*Math.PI/180)*.4f*.28f*scale;
            float y=center.Y-(float)Math.Cos(angle*Math.PI/180)*.4f*.28f*scale;
            Check(Math.Abs(x-(3-Math.Sin(neck*Math.PI/180)*.4*.28))<.00001 &&
                Math.Abs(y-(8-Math.Cos(neck*Math.PI/180)*.4*.28))<.00001,"Lower-skull anchor cannot slide away from neck during tilt or scaling");
        }
    }
    private static void FrontTurn()
    {
        foreach(float fps in new float[]{30,60,144})
        {
            CanineAim aim=new CanineAim();
            for(int i=0;i<fps;i++) aim.Step(.6f,.8f,1,1,1,105,45,.08f,.18f,1/fps);
            float frontTime=0;
            for(int i=0;i<fps;i++)
            {
                float oldFacing=aim.Facing;
                aim.Step(-.6f,.8f,1,aim.Facing,1,105,45,.08f,.18f,1/fps);
                Check(Math.Abs(aim.Facing-oldFacing)<=.8f/.18f/fps+.0001f,"Yaw transition has a bounded speed");
                Check(aim.Elevation>50 && aim.Elevation<54,"Switching sides cannot reverse the elevation target");
                if(Math.Abs(aim.Facing)<.3f) frontTime+=1/fps;
                Check(Math.Abs(aim.Pitch+aim.Elevation*aim.Facing)<.001f,"Roll fades continuously through frontal pitch");
            }
            Check(frontTime>.10f && Math.Abs(aim.Facing+.6f)<.001f,"Turn visibly passes through front and reaches diagonal target");
            for(int i=0;i<fps*2;i++) aim.Step(0,-1,1,-1,1,105,45,.08f,.18f,1/fps);
            Check(aim.Elevation>=-45.001f && aim.Elevation< -44.99f,"Downward aim stops at its independent limit");
            for(int i=0;i<fps*2;i++) aim.Step(0,1,1,-1,1,105,45,.08f,.18f,1/fps);
            Check(aim.Elevation>89.99f,"Downward restriction does not reduce look-up range");
            for(int i=0;i<fps*3;i++)
            {
                float old=aim.Facing;
                aim.Step((i/(int)(fps*.1f))%2==0 ? 1 : -1,.8f,1,aim.Facing,1,105,45,.08f,.18f,1/fps);
                Check(Math.Abs(aim.Facing-old)<=.8f/.18f/fps+.0001f,"Rapid input reversals remain speed limited");
            }
        }
        HeadPoint[] skull=new HeadPoint[CanineShape.Samples],outline=new HeadPoint[CanineShape.Samples];
        CanineProjection projection=new CanineProjection();
        for(int step=-10;step<=10;step++)
        foreach(float elevation in new float[]{-45,0,45,90,105})
        {
            float facing=step/10f;
            for(int i=0;i<skull.Length;i++) skull[i]=CanineShape.Outline(i,facing,.36f,1.25f);
            projection.Build(facing,elevation,.36f,1.25f,.75f,.48f,outline);
            HeadPoint center=new HeadPoint(0,CanineProjection.PivotY);
            Check(Inside(center,outline),"Neck pivot stays inside the projected head");
            for(int i=0;i<outline.Length;i++)
            {
                HeadPoint a=outline[i],b=outline[(i+1)%outline.Length];
                Check((a.X-center.X)*(b.Y-center.Y)-(a.Y-center.Y)*(b.X-center.X)>0,"Frontal pitch projection does not fold triangles");
            }
        }
    }
    private static void PitchContinuity()
    {
        foreach(float fps in new float[]{30,60,144})
        {
            CanineAim aim=new CanineAim();
            float previousY=CanineProjection.ProjectPoint(0,.12f,.78f,0,0).Y;
            for(int i=0;i<fps*8;i++)
            {
                float target=i<fps ? 1 : i<fps*2 ? -1 : Math.Sin(i/fps*Math.PI*5)>=0 ? 1 : -1;
                float old=aim.Elevation;
                aim.Step(0,target,1,0,1,105,45,.08f,.18f,1/fps);
                Check(Math.Abs(aim.Elevation-old)<=375/fps+.0001f,"Up/down mouse reversal cannot exceed pitch speed limit");
                Check(aim.Elevation>=-45.01f && aim.Elevation<=105.01f,"Rapid reversals respect physical pitch bounds");
                float y=CanineProjection.ProjectPoint(0,.12f,.78f,aim.Facing,aim.Elevation).Y;
                Check(Math.Abs(y-previousY)<.20f,"Frontal contour changes gradually during abrupt up/down input");
                Check(Math.Abs(aim.Facing)<.001f,"Vertical up/down motion stays frontal");
                previousY=y;
            }
        }
        foreach(float torsoAngle in new float[]{-179,179})
        {
            float[] values=new float[2];
            for(int side=0;side<2;side++)
            {
                double worldAngle=(side==0 ? -.01 : .01)*Math.PI/180;
                double localAngle=worldAngle+torsoAngle*Math.PI/180;
                CanineAim aim=new CanineAim();
                for(int i=0;i<240;i++) aim.StepWorld((float)Math.Cos(localAngle),(float)Math.Sin(localAngle),
                    (float)Math.Cos(worldAngle),(float)Math.Sin(worldAngle),1,1,1,105,45,.08f,.18f,1/60f);
                values[side]=aim.Elevation;
            }
            Check(Math.Abs(values[0]-values[1])<.1f,"Wrapped local angles cannot jump between up and down pitch limits");
        }
    }
    private static void ProjectionLimits()
    {
        CanineProjection projection=new CanineProjection();
        HeadPoint[] skull=new HeadPoint[CanineShape.Samples],outline=new HeadPoint[CanineShape.Samples];
        foreach(float muzzle in new float[]{.10f,.65f})
        foreach(float thickness in new float[]{.5f,1.8f})
        foreach(float earHeight in new float[]{.15f,1.2f})
        foreach(float earWidth in new float[]{.25f,.70f})
        foreach(float facing in new float[]{-1,-.5f,0,.5f,1})
        {
            for(int i=0;i<skull.Length;i++) skull[i]=CanineShape.Outline(i,facing,muzzle,thickness);
            foreach(float elevation in new float[]{-70,-45,0,45,90,105,120})
            {
                projection.Build(facing,elevation,muzzle,thickness,earHeight,earWidth,outline);
                float neck=0;
                for(int i=0;i<outline.Length;i++)
                {
                    HeadPoint a=outline[i],b=outline[(i+1)%outline.Length];
                    Check(!float.IsNaN(a.X) && !float.IsNaN(a.Y) && Math.Abs(a.X)<3 && Math.Abs(a.Y)<3,"Extreme configuration yields finite bounded head vertices");
                    Check(a.X*(b.Y-CanineProjection.PivotY)-(a.Y-CanineProjection.PivotY)*b.X>0,"Unified projection never folds the triangle fan");
                    neck=Math.Max(neck,CanineShape.RayHit(0,-1,a,b));
                }
                Check(Inside(new HeadPoint(0,CanineProjection.PivotY),outline),"All pitch/configuration extremes keep the neck inside the silhouette");
            }
        }
        foreach(float fps in new float[]{30,60,144})
        {
            CanineAim aim=new CanineAim();
            float previousArea=0;
            for(int frame=0;frame<fps*4;frame++)
            {
                float target=Math.Sin(frame/fps*5*Math.PI)>=0 ? 1 : -1;
                aim.Step(0,target,1,0,1,105,45,.08f,.18f,1/fps);
                for(int i=0;i<skull.Length;i++) skull[i]=CanineShape.Outline(i,0,.36f,1.25f);
                projection.Build(0,aim.Elevation,.36f,1.25f,.75f,.48f,outline);
                float area=0;
                for(int i=0;i<outline.Length;i++)
                {
                    HeadPoint a=outline[i],b=outline[(i+1)%outline.Length];
                    area+=(a.X*b.Y-a.Y*b.X)*.5f;
                }
                Check(area>.60f,"Rapid up/down motion cannot collapse frontal head volume");
                if(frame>0) Check(Math.Abs(area-previousArea)<.12f,"The rendered silhouette area remains continuous during reversals");
                previousArea=area;
            }
        }
    }
    private static void EarPitch()
    {
        foreach(float height in new float[]{.15f,.75f,1.2f})
        foreach(float sign in new float[]{-1,1})
        {
            float x=sign*(.24f+height*.309017f),y=.27f+height*.951057f,z=-.18f-.22f*height;
            float previous=y;
            for(int angle=0;angle<=105;angle++)
            {
                HeadPoint tip=CanineProjection.ProjectPoint(x,y,z,0,angle);
                Check(tip.Y<=previous+.00001f,"Rear-set ear tips progressively lower during look-up");
                Check(Math.Abs(tip.Y-previous)<.04f,"Ear trajectory is continuous");
                previous=tip.Y;
            }
        }
        // The same reference frame handles nose, ears, skull and attachment:
        // neither the front nor the side can apply a second independent tilt.
        foreach(float facing in new float[]{-1,-.75f,-.5f,-.25f,0,.25f,.5f,.75f,1})
        for(int angle=-70;angle<=120;angle++)
        {
            HeadPoint neck=CanineProjection.ProjectPoint(0,CanineProjection.PivotY,0,facing,angle);
            Check(Math.Abs(neck.X)<.000001f && Math.Abs(neck.Y-CanineProjection.PivotY)<.000001f,"Common neck pivot is invariant at every combined angle");
            HeadPoint nose=CanineProjection.ProjectPoint(.12f,.10f,.80f,facing,angle);
            HeadPoint opposite=CanineProjection.ProjectPoint(-.12f,.10f,.80f,-facing,angle);
            Check(Math.Abs(nose.X+opposite.X)<.00001f && Math.Abs(nose.Y-opposite.Y)<.00001f,"All combined angles mirror in the same frame");
        }
    }
    private static void UnifiedFrame()
    {
        CanineProjection projection=new CanineProjection();
        HeadPoint[] outline=new HeadPoint[CanineShape.Samples],previous=new HeadPoint[CanineShape.Samples];
        foreach(float elevation in new float[]{-70,-45,-30,-15,0,15,30,60,90})
        {
            for(int step=-100;step<=100;step++)
            {
                float facing=step/100f;
                projection.Build(facing,elevation,.36f,1.25f,.75f,.48f,outline);
                // A point inside the one physical muzzle must remain inside its
                // projected silhouette throughout all intermediate yaw angles.
                HeadPoint nose=CanineProjection.ProjectPoint(0,-.08f,.65f,facing,elevation);
                Check(Inside(nose,outline),"The same muzzle landmark remains inside every intermediate pose");
                HeadPoint forehead=CanineProjection.ProjectPoint(0,.32f,.13f,facing,elevation);
                Check(Inside(forehead,outline),"Cranium and muzzle follow the same pivot and projection");
                if(step>-100)
                {
                    // Hausdorff distance to edges ignores re-sampling along an
                    // unchanged edge, while detecting a real silhouette jump.
                    for(int i=0;i<outline.Length;i+=8)
                    {
                        float distance=float.MaxValue;
                        for(int j=0;j<previous.Length;j++) distance=Math.Min(distance,
                            SegmentDistance(outline[i],previous[j],previous[(j+1)%previous.Length]));
                        if(distance>=.06f) Console.WriteLine("Contour discontinuity: pitch="+elevation+" facing="+facing+" sample="+i+" distance="+distance);
                        Check(distance<.06f,"Mixed yaw/pitch silhouette changes continuously");
                    }
                }
                Array.Copy(outline,previous,outline.Length);
            }
        }
        System.Diagnostics.Stopwatch watch=System.Diagnostics.Stopwatch.StartNew();
        for(int i=0;i<2400;i++) projection.Build((float)Math.Sin(i*.01),45,.36f,1.25f,.75f,.48f,outline);
        watch.Stop();
        Console.WriteLine("Projection numerical benchmark, 4 heads/frame: "+(watch.Elapsed.TotalMilliseconds/600).ToString("F3",CultureInfo.InvariantCulture)+" ms (excludes Unity rendering)");
    }
    private static float SegmentDistance(HeadPoint p,HeadPoint a,HeadPoint b)
    {
        float x=b.X-a.X,y=b.Y-a.Y,denominator=x*x+y*y;
        float t=denominator<.0000001f ? 0 : Math.Max(0,Math.Min(1,((p.X-a.X)*x+(p.Y-a.Y)*y)/denominator));
        x=p.X-a.X-t*x; y=p.Y-a.Y-t*y;
        return (float)Math.Sqrt(x*x+y*y);
    }
    private static void RestrainedLookUp()
    {
        foreach(float fps in new float[]{30,60,144})
        {
            CanineAim aim=new CanineAim();
            for(int frame=0;frame<fps*2;frame++)
            {
                aim.Step(0,1,1,0,1,45,45,.08f,.18f,1/fps);
                Check(aim.Elevation<=45.001f,"Straight-up input respects the new 45 degree cap");
            }
            Check(Math.Abs(aim.Elevation-45)<.01f && Math.Abs(aim.Facing)<.001f,"Straight-up aim settles into the limited frontal look-up pose");
        }
    }
    private static void ProfileCheekTips()
    {
        CanineProjection projection=new CanineProjection();
        HeadPoint[] outline=new HeadPoint[CanineShape.Samples];
        foreach(float facing in new float[]{-1,1})
        foreach(float pitch in new float[]{-45,-30,0,30,45})
        {
            projection.Build(facing,pitch,.36f,1.25f,.75f,.48f,outline);
            for(int tuft=0;tuft<2;tuft++)
            {
                float y=(tuft==0 ? 0 : -.18f)-.025f,depth=-(tuft==0 ? .65f : .70f)-.015f;
                HeadPoint tip=CanineProjection.ProjectPoint(0,y,depth,facing,pitch);
                float distance=float.MaxValue;
                for(int i=0;i<outline.Length;i++) distance=Math.Min(distance,
                    SegmentDistance(tip,outline[i],outline[(i+1)%outline.Length]));
                Check(distance<.035f,"Both rear-facing cheek tips stay visible through profile look-up and look-down");
            }
        }
    }
    private static void Scopes()
    {
        HeadRenderScope s=new HeadRenderScope();
        UnityEngine.Camera a=new UnityEngine.Camera(),b=new UnityEngine.Camera();
        UnityEngine.SpriteRenderer head=new UnityEngine.SpriteRenderer();
        s.Begin(a,1);s.Hide(head);Check(!head.enabled,"Original hidden during render");
        s.Begin(b,1);s.Hide(head);s.End(b);Check(!head.enabled,"Nested render preserves outer hiding");
        s.End(a);Check(head.enabled,"Restore original on camera completion");
        head.enabled=false;s.Begin(a,2);s.Hide(head);s.End(a);Check(!head.enabled,"Preserve already-disabled original");
        s.Begin(a,3);s.Hide(head);head.enabled=true;s.End(a);Check(head.enabled,"Earlier visibility mask owns its restoration");
        s.Begin(a,4);s.Hide(head);head.enabled=true;s.Reapply(a);Check(!head.enabled,"Reapply prevents renderer re-enabled before drawing");
        s.Recover(5);Check(head.enabled,"Interrupted render recovers next frame");
        s.Begin(a,6);s.Hide(head);s.Begin(b,6);s.Hide(head);s.End(a);Check(head.enabled,"Unwind unfinished nested render");
        s.Begin(a,7);s.Hide(null);s.Hide(head);s.RestoreAll();Check(head.enabled,"Disable/unload restores owned state");
    }
    private static void Preview(string path)
    {
        using(StreamWriter w=new StreamWriter(Path.Combine(Path.GetDirectoryName(path),"head-pitch-preview.csv")))
        {
            w.WriteLine("elevation,facing,x,y");
            foreach(float elevation in new float[]{90,60,45,30,15,0,-15,-30,-45})
            foreach(float facing in new float[]{1,.75f,.5f,.25f,0,-.25f,-.5f,-.75f,-1})
            {
                HeadPoint[] skull=new HeadPoint[CanineShape.Samples],outline=new HeadPoint[CanineShape.Samples];
                for(int i=0;i<skull.Length;i++) skull[i]=CanineShape.Outline(i,facing,.36f,1.25f);
                new CanineProjection().Build(facing,elevation,.36f,1.25f,.75f,.48f,outline);
                float angle=0; // Runtime applies body roll only; pitch is already projected.
                HeadPoint center=CaninePosture.AnchoredCenter(0,0,0,angle,1,1);
                double radians=angle*Math.PI/180;
                for(int i=0;i<skull.Length;i++)
                {
                    HeadPoint p=outline[i];
                    float x=center.X+p.X*(float)Math.Cos(radians)+p.Y*(float)Math.Sin(radians);
                    float y=center.Y-p.X*(float)Math.Sin(radians)+p.Y*(float)Math.Cos(radians);
                    w.WriteLine(elevation.ToString(CultureInfo.InvariantCulture)+","+facing.ToString(CultureInfo.InvariantCulture)+","+x.ToString(CultureInfo.InvariantCulture)+","+y.ToString(CultureInfo.InvariantCulture));
                }
            }
        }
        using(StreamWriter w=new StreamWriter(path))
        {
            w.WriteLine("facing,x,y");
            foreach(float facing in new float[]{-1,-.5f,0,.5f,1})
            {
                HeadPoint[] head=new HeadPoint[CanineShape.Samples];
                new CanineProjection().Build(facing,0,.36f,1.25f,.75f,.48f,head);
                for(int i=0;i<CanineShape.Samples;i++)
                {
                    HeadPoint p=head[i];
                    w.WriteLine(facing.ToString(CultureInfo.InvariantCulture)+","+p.X.ToString(CultureInfo.InvariantCulture)+","+p.Y.ToString(CultureInfo.InvariantCulture));
                }
            }
        }
    }
}
