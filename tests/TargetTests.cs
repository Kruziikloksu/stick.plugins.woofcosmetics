using System;
using StickFight.WoofCosmetics;
namespace InControl { public enum InputType { Keyboard, Controller } }
public sealed class Actions { public InControl.InputType InputType; }
public sealed class NetworkPlayer { public bool HasLocalControl; }
public sealed class Controller
{
    public bool inactive,isAI,HasControl;
    public int playerID;
    public Actions PlayerActions;
    public NetworkPlayer Network;
    public T GetComponent<T>() where T:class { return Network as T; }
}
internal static class TargetTests
{
    private static void Check(bool value,string label) { if(!value) throw new Exception(label); }
    private static Controller Player(int id,bool keyboard,bool local)
    { return new Controller { playerID=id,HasControl=true,PlayerActions=new Actions { InputType=keyboard ? InControl.InputType.Keyboard : InControl.InputType.Controller },Network=new NetworkPlayer { HasLocalControl=local } }; }
    public static int Main()
    {
        try
        {
            Controller remote=Player(0,true,false),pad=Player(2,false,true),keyboard=Player(3,true,true);
            Check(CosmeticTargets.FindPrimary(new Controller[0],true)==null,"No player before joining");
            Check(CosmeticTargets.FindPrimary(new Controller[]{remote,pad,keyboard},true)==keyboard,"Remote keyboard never wins over local player");
            Check(CosmeticTargets.FindPrimary(new Controller[]{remote,pad},true)==pad,"Local gamepad fallback");
            Check(CosmeticTargets.FindPrimary(new Controller[]{keyboard,pad},false)==keyboard,"Local keyboard has priority in couch play");
            Controller pad2=Player(5,false,true);
            Check(CosmeticTargets.FindPrimary(new Controller[]{pad2,pad},false)==pad,"Stable gamepad selection independent of array order");
            keyboard.Network.HasLocalControl=false;
            Check(CosmeticTargets.FindPrimary(new Controller[]{keyboard,pad},true)==pad,"Ownership loss reselects a local player");
            pad.Network=null;
            Check(CosmeticTargets.FindPrimary(new Controller[]{remote,keyboard,pad},true)==null,"Unknown network ownership never guesses a target");
            pad.Network=new NetworkPlayer { HasLocalControl=true };pad.isAI=true;
            Check(CosmeticTargets.FindPrimary(new Controller[]{pad},true)==null,"AI is not current player");
            pad.isAI=false;pad.inactive=true;
            Check(CosmeticTargets.FindPrimary(new Controller[]{pad},true)==null,"Inactive players excluded");
            pad.inactive=false;pad.PlayerActions=null;
            Check(CosmeticTargets.FindPrimary(new Controller[]{pad},true)==null,"Wait for input initialization");
            Controller joined=Player(1,true,true);
            Check(CosmeticTargets.FindPrimary(new Controller[]{null,remote,joined},true)==joined,"Newly joined local player selected");
            joined.HasControl=false;
            Check(CosmeticTargets.FindPrimary(new Controller[]{joined},false)==null,"Offline player must have control");
            Console.WriteLine("PASS: local target selection, network ownership, late joins, missing inputs and couch multiplayer (controller doubles).");
            return 0;
        }
        catch(Exception ex) { Console.Error.WriteLine(ex);return 1; }
    }
}
