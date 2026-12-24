namespace RadioArchipelago
{
    // Equipment changes are the only point that needs to update this blend shape.
    public static class CourierHatCrest
    {
        public const string Shape = "TuckedCrest";

        public static void Set(CourierRigBinding rig, string hat)
        {
            var skin = rig?.blinkRenderer;
            if (skin == null || skin.sharedMesh == null) return;
            int index = skin.sharedMesh.GetBlendShapeIndex(Shape);
            if (index < 0) return;

            // Open headsets and circlets leave antennae and bangs visible.
            bool closed = hat == "hat_AmberBeret" || hat == "hat_AviatorCap" || hat == "hat_ExplorerHat" ||
                          hat == "hat_NavigatorCap" || hat == "hat_ObservatoryCap" ||
                          hat == "hat_SailorBeret" || hat == "hat_SignalBeanie" ||
                          hat == "hat_CloudSanta" || hat == "hat_CloudFrog" || hat == "hat_CloudKitten" ||
                          hat == "hat_CloudBerry" || hat == "hat_CloudBear";
            skin.SetBlendShapeWeight(index, closed ? 100f : 0f);
        }
    }
}
