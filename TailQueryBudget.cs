using System.Diagnostics;

namespace StickFight.WoofTail
{
    // Counts the native calls hidden inside Move/Project, not just solver
    // iterations. Shared limits cover all tails AND both ears of all players.
    internal sealed class TailQueryBudget
    {
        internal const int LocalLimit=768, FrameLimit=3072;
        private static int sharedFrame=int.MinValue,sharedUnits;
        private static long sharedTicks;
        private int units;
        private long ticks,started;
        internal bool Exhausted {get;private set;}
        internal int Used {get{return units;}}
        internal void Reset(){units=0;ticks=0;Exhausted=false;}
        internal bool Begin(int frame,int cost,long now)
        {
            if(sharedFrame!=frame){sharedFrame=frame;sharedUnits=0;sharedTicks=0;}
            if(Exhausted||units+cost>LocalLimit||sharedUnits+cost>FrameLimit||
                ticks>=Stopwatch.Frequency/1000||sharedTicks>=Stopwatch.Frequency*3/1000)
            {Exhausted=true;return false;}
            units+=cost;sharedUnits+=cost;started=now;return true;
        }
        internal void End(long now)
        {
            long elapsed=now-started;
            if(elapsed>0){ticks+=elapsed;sharedTicks+=elapsed;}
        }
    }
}
