using System.Collections.Generic;
using UnityEngine;

namespace StickFight.WoofCosmetics
{
    // Own only true -> false transitions. A visibility mask that ran earlier
    // owns its own restoration; saving its false value would hide the head
    // permanently when that mask restores before our onPostRender callback.
    internal sealed class HeadRenderScope
    {
        private sealed class Scope
        {
            internal Camera Camera;
            internal readonly List<SpriteRenderer> Hidden = new List<SpriteRenderer>();
            internal readonly List<SpriteRenderer> Owned = new List<SpriteRenderer>();
        }
        private readonly List<Scope> active = new List<Scope>();
        private readonly Stack<Scope> pool = new Stack<Scope>();
        private int frame = -1;
        internal void Recover(int currentFrame)
        { if(frame != currentFrame) RestoreAll(); frame=currentFrame; }
        internal void Begin(Camera camera, int currentFrame)
        {
            Recover(currentFrame);
            Scope scope=pool.Count==0 ? new Scope() : pool.Pop();
            scope.Camera=camera; active.Add(scope);
        }
        internal void Hide(SpriteRenderer head)
        {
            if(head==null || active.Count==0) return;
            Scope scope=active[active.Count-1];
            if(scope.Hidden.Contains(head)) return;
            scope.Hidden.Add(head);
            if(head.enabled) scope.Owned.Add(head);
            head.enabled=false;
        }
        internal void Reapply(Camera camera)
        {
            if(active.Count==0 || active[active.Count-1].Camera!=camera) return;
            foreach(SpriteRenderer head in active[active.Count-1].Hidden)
                if(head!=null) head.enabled=false;
        }
        internal void End(Camera camera)
        {
            for(int i=active.Count-1;i>=0;i--)
                if(active[i].Camera==camera) { while(active.Count>i) RestoreLast(); return; }
        }
        private void RestoreLast()
        {
            int i=active.Count-1; Scope scope=active[i];
            foreach(SpriteRenderer head in scope.Owned) if(head!=null) head.enabled=true;
            scope.Hidden.Clear(); scope.Owned.Clear(); scope.Camera=null;
            active.RemoveAt(i); pool.Push(scope);
        }
        internal void RestoreAll() { while(active.Count>0) RestoreLast(); }
    }
}
