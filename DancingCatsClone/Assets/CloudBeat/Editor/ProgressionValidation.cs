using System;
using System.Linq;
using CloudBeat.Game;
using RadioArchipelago;
using RhythmGame.Services;
using UnityEditor;
using UnityEngine;

namespace CloudBeat.Game.Editor
{
    // All checks use isolated in-memory stores and the shipped courier catalog.
    public static class ProgressionValidation
    {
        private sealed class Memory : IProfileStore, IProfileMirror
        {
            public string Primary, Mirror;
            public string Read() => Primary;
            public string ReadMirror() => Mirror;
            public void Write(string json) => Primary=Mirror=json;
        }

        private sealed class Fixture
        {
            public readonly Memory Store = new Memory();
            private readonly JourneyRules config=JourneyRules.Load();
            private readonly ISongCatalog songs=new ResourceSongCatalog(new UnityGameResources());
            public PlayerJourney Open() => new ProfileServiceFactory(config,songs,Store).Create();
        }

        public static void CheckStarUnlock()
        {
            var fixture=new Fixture();
            var service=fixture.Open();
            service.DepositStars(PlayerJourney.StarHeadphonesPrice-1);
            Check(!service.TryUnlockHeadphones() && !service.State.starHeadphonesOwned,"Insufficient stars");
            service.DepositStars(1);
            Check(service.TryUnlockHeadphones() && service.Gold==0,"One star purchase");
            service=fixture.Open();
            service.DepositStars(PlayerJourney.StarHeadphonesPrice);
            Check(service.State.starHeadphonesOwned && !service.TryUnlockHeadphones() &&
                service.Gold==PlayerJourney.StarHeadphonesPrice,"Owned item cannot be charged twice");
        }

        public static void Run()
        {
            CheckStarUnlock();
            var test=new Fixture();
            var player=test.Open();
            var other=new Fixture().Open();
            Check(player.Gold==0 && player.State.ownedCosmetics.Count==2,"Fresh account");
            var cast=AssetDatabase.LoadAssetAtPath<CourierCatalog>("Assets/RadioArchipelago/Content/CourierCatalog.asset");
            var ids=cast.entries.Select(h=>h.id).Concat(cast.equipment.Select(item=>item.id)).ToArray();
            Check(ids.Length==CourierPrices.Count && ids.Distinct().Count()==ids.Length,"Unpriced or duplicated content");
            Check(ids.All(id=>CourierPrices.Price(id)>=0),"Undefined star price");
            int total=ids.Sum(CourierPrices.Price);
            player.DepositStars(total);
            foreach(string id in ids.Where(id=>CourierPrices.Price(id)>0))
            {
                int before=player.Gold;
                Check(player.TryUnlockItem(id) && player.Gold==before-CourierPrices.Price(id),"Wrong price for "+id);
                player=test.Open();
                Check(player.HasItem(id) && !player.TryUnlockItem(id) &&
                    player.Gold==before-CourierPrices.Price(id),"Ownership or duplicate charge after reload: "+id);
            }
            Check(player.Gold==0 && ids.All(player.HasItem),"All starter packs and paid unlocks");
            Check(other.Gold==0 && other.State.ownedCosmetics.Count==2,"Profiles shared wallet or inventory");
            player.SetSettings(false,false,true,0,.03f);
            player.SetMix(.24f,.76f);
            player=test.Open();
            var options=player.State.settings;
            Check(!options.sound && !options.vibration && options.postProcessing &&
                Mathf.Abs(options.musicVolume-.24f)<.00001f && Mathf.Abs(options.effectsVolume-.76f)<.00001f,
                "The saved sound and gameplay preferences changed");
            test.Store.Primary="{\"schemaVersion\":3,\"gold\":1000,\"ownedCosmetics\":[],\"settlements\":[]}";
            player=test.Open();
            Check(player.Gold==0 && ids.All(player.HasItem) && test.Store.Primary==test.Store.Mirror,
                "A truncated primary replaced the last good mirror on application startup");
            test.Store.Primary="";
            player=test.Open();
            Check(ids.All(player.HasItem) && !string.IsNullOrEmpty(test.Store.Primary) &&
                test.Store.Primary==test.Store.Mirror,"A profile missing its primary was not restored from the mirror");
            player.State.shopGiftDay="2026-12-30";
            var holiday=new DateTime(2026,12,30,23,59,59);
            Check(!player.CanClaimShopGift(holiday) && player.CanClaimShopGift(holiday.AddSeconds(1)) &&
                !player.CanClaimShopGift(holiday.AddDays(-1)),"Daily reward boundary or clock rollback");
            Debug.Log($"PROFILE PASS: {ids.Length} catalog entries, {total} stars and local recovery.");
        }

        private static void Check(bool condition,string message)
        {
            if(!condition) throw new InvalidOperationException("PROFILE FAIL: "+message);
        }
    }
}
