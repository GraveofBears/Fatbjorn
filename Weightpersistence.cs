namespace Fatbjorn
{
    /// <summary>
    /// Weight is persisted by patching Player.Save/Load (ZPackage) so it
    /// goes directly into the .fch character save file alongside food,
    /// skills, and inventory. This is identical to how Valheim itself
    /// persists food timers - confirmed from the call chain:
    ///   Skills.Save(ZPackage) -> Player.Save(ZPackage)
    ///   -> PlayerProfile.SavePlayerData(Player)
    ///   -> PlayerProfile.SavePlayerToDisk() -> .fch file
    ///
    /// Patches are in ModCore.cs (PlayerSavePatch / PlayerLoadPatch).
    ///
    /// This class just holds the in-memory weight value for the local
    /// player so Save/Load patches can access it without needing a
    /// WeightManager reference, and so the character select preview can
    /// read it before WeightManager is attached.
    /// </summary>
    public static class WeightPersistence
    {
        // Written by PlayerLoadPatch, read by WeightManager.TryInitialize
        // and the character select preview patch.
        public static float LoadedWeight = 0.35f;
    }
}