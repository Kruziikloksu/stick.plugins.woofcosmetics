namespace StickFight.WoofTail
{
    internal static class TailTransition
    {
        internal static bool IsTransporting(bool loading, bool inLobby, bool animationState1, bool animating,
            bool wasTransporting, bool mapChanged, bool hasMap)
        {
            // CodeStateAnimation defaults to state1=true, including an idle
            // lobby. That pose is not evidence of character/map transport.
            // Explicit loading still freezes the first departure from the lobby.
            return loading || (!inLobby && (animationState1 || animating))
                || (wasTransporting && mapChanged && hasMap);
        }
    }
}
