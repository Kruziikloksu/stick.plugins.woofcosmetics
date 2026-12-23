namespace StickFight.WoofCosmetics
{
    internal enum SkinMode { LocalPrimary, LocalAll, Multiplayer }
    internal enum TailStyle { None, Woof, Cat, Rabbit }
    internal enum HeadStyle { Original, Ears, Canine, Rabbit, Tiger }
    internal static class SkinModes
    {
        internal static bool Network(SkinMode mode){return mode==SkinMode.Multiplayer;}
        internal static bool Shares(SkinMode mode){return mode==SkinMode.Multiplayer;}
        internal static bool PrimaryOnly(SkinMode mode){return mode==SkinMode.LocalPrimary;}
    }
}
