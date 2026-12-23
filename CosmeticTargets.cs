using InControl;

namespace StickFight.WoofCosmetics
{
    internal static class CosmeticTargets
    {
        internal static bool IsLocal(Controller player,bool networkMatch)
        {
            if(player==null || player.inactive || player.isAI || player.PlayerActions==null) return false;
            if(!networkMatch) return player.HasControl;
            NetworkPlayer network=player.GetComponent<NetworkPlayer>();
            return network!=null && network.HasLocalControl;
        }
        internal static Controller FindPrimary(Controller[] players,bool networkMatch)
        {
            Controller best=null;
            foreach(Controller player in players)
            {
                if(!IsLocal(player,networkMatch)) continue;
                bool keyboard=player.PlayerActions.InputType==InputType.Keyboard;
                bool bestKeyboard=best!=null && best.PlayerActions.InputType==InputType.Keyboard;
                if(best==null || (keyboard && !bestKeyboard) ||
                    (keyboard==bestKeyboard && player.playerID<best.playerID)) best=player;
            }
            return best;
        }
    }
}
