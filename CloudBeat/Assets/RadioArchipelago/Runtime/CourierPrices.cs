using System.Collections.Generic;

namespace RadioArchipelago
{
    // Fixed prices in winged stars. Catalog order, current outfit and asset
    // display names never affect the price or identity of an unlock.
    public static class CourierPrices
    {
        public const string Starter = "signal";
        public const string StarterPack = "backpack_Tiko";
        public const string StarHeadphones = "hat_CloudStar";
        public const int HeadphonesPrice = 880;

        // A classic pack comes with its courier. Use stable IDs even while a
        // level or the wardrobe catalog is not loaded (including save recovery).
        private static readonly Dictionary<string,string> IncludedPacks = new()
        {
            [StarterPack] = Starter,
            ["backpack_Lumen"] = "sail",
            ["backpack_Nori"] = "orbit",
            ["backpack_Fira"] = "fira",
            ["backpack_Miro"] = "miro",
            ["backpack_Rumi"] = "rumi",
            ["backpack_Boro"] = "boro",
            ["backpack_Soli"] = "soli",
            ["backpack_Vela"] = "vela",
            ["backpack_Piko"] = "piko",
        };

        private static readonly Dictionary<string,int> Prices = new()
        {
            [Starter] = 0,
            ["sail"] = 60,
            ["orbit"] = 120,
            ["fira"] = 200,
            ["miro"] = 300,
            ["rumi"] = 420,
            ["boro"] = 560,
            ["soli"] = 720,
            ["vela"] = 900,
            ["piko"] = 1100,
            ["backpack_Tiko_Resonator"] = 140,
            ["backpack_Lumen_Glider"] = 200,
            ["backpack_Nori_Nocturne"] = 260,
            ["backpack_Fira_Beacon"] = 320,
            ["backpack_Miro_Garden"] = 380,
            ["backpack_Rumi_Orbit"] = 440,
            ["backpack_Boro_Pulse"] = 520,
            ["backpack_Soli_Helio"] = 600,
            ["backpack_Vela_Cloud"] = 700,
            ["backpack_Piko_Voyager"] = 820,
            ["hat_AmberBeret"] = 60,
            ["hat_AviatorCap"] = 100,
            ["hat_ExplorerHat"] = 140,
            ["hat_NavigatorCap"] = 180,
            ["hat_ObservatoryCap"] = 220,
            ["hat_SailorBeret"] = 260,
            ["hat_SignalBeanie"] = 300,
            ["hat_Boom"] = 360,
            ["hat_CloudReindeer"] = 420,
            ["hat_CloudSanta"] = 480,
            ["hat_CloudFrog"] = 540,
            ["hat_CloudKitten"] = 620,
            ["hat_CloudBerry"] = 700,
            ["hat_CloudBear"] = 780,
            [StarHeadphones] = HeadphonesPrice,
            ["scarf_TikoCoral"] = 60,
            ["scarf_NoriBlue"] = 100,
            ["scarf_Mint"] = 160,
            ["scarf_Honey"] = 240,
            ["scarf_Lilac"] = 340,
        };

        // Unpriced future additions must not be selectable or charge a player.
        public static string PackOwner(string id) => id!=null && IncludedPacks.TryGetValue(id,out var owner) ? owner : null;
        public static int Price(string id) => id!=null && Prices.TryGetValue(id,out int cost) ? cost : PackOwner(id)!=null ? 0 : -1;
        public static int Count => Prices.Count + IncludedPacks.Count;
    }
}

